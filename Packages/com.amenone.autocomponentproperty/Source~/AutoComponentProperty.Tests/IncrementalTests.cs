using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    public sealed class IncrementalTests
    {
        private const string PlayerHint = "Sample.Player.CompoProp.g.cs";
        private const string EnemyHint = "Sample.Enemy.CompoProp.g.cs";

        private const string PlayerSource = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }
}";

        private const string EnemySource = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Enemy : MonoBehaviour
    {
        [CompoProp(GetFrom.Children)] private Transform[] _parts;
        [CompoProp] private Rigidbody _body;
    }
}";

        private const string UnrelatedSource = @"
namespace Sample
{
    public class Unrelated
    {
    }
}";

        private const string LastTypeSource = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Zeta : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }
}";

        [Fact]
        public void Rerun_EditingOneType_ShouldLeaveOtherTypesCached()
        {
            var (first, second) = RunTwice(
                new[] { PlayerSource, EnemySource, UnrelatedSource },
                new[] { PlayerSource.Replace("private Rigidbody _body;", "private Transform _body;"), EnemySource, UnrelatedSource });

            Assert.Equal(IncrementalStepRunReason.Modified, TypeReason(second, PlayerHint));
            AssertReused(TypeReason(second, EnemyHint));
            Assert.Equal(1, ModifiedSourceOutputs(second));
            Assert.Equal(GeneratedText(first, EnemyHint), GeneratedText(second, EnemyHint));
        }

        [Fact]
        public void Rerun_EditingUnrelatedFile_ShouldLeaveEveryStepCached()
        {
            var (_, second) = RunTwice(
                new[] { PlayerSource, EnemySource, UnrelatedSource },
                new[] { PlayerSource, EnemySource, UnrelatedSource.Replace("public class Unrelated", "public class Renamed") });

            AssertEverythingReused(second);
        }

        [Fact]
        public void Rerun_EditingOnlyWhitespaceAndComments_ShouldLeaveEveryStepCached()
        {
            var (_, second) = RunTwice(
                new[] { PlayerSource, EnemySource, UnrelatedSource },
                new[]
                {
                    "// moved down\n\n" + PlayerSource.Replace("private Rigidbody _body;", "private   Rigidbody   _body; // same"),
                    "\n\n/* two lines */\n" + EnemySource,
                    UnrelatedSource,
                });

            AssertEverythingReused(second);
        }

        [Fact]
        public void Rerun_AddingTypeOrderedLast_ShouldLeaveExistingTypesCached()
        {
            var (_, second) = RunTwice(
                new[] { PlayerSource, EnemySource, UnrelatedSource },
                new[] { PlayerSource, EnemySource, UnrelatedSource, LastTypeSource });

            AssertReused(TypeReason(second, PlayerHint));
            AssertReused(TypeReason(second, EnemyHint));
            Assert.Equal(1, ModifiedSourceOutputs(second));
        }

        [Fact]
        public void Rerun_AddingConflictingMemberInAnotherFile_ShouldReportAcp008()
        {
            var (first, second) = RunTwice(
                new[] { PlayerSource, EnemySource, UnrelatedSource },
                new[] { PlayerSource, EnemySource, UnrelatedSource + "\nnamespace Sample { public partial class Player { public int Body; } }" });

            Assert.Contains(first.GeneratedSources, source => GeneratorResult.WithoutHash(source.HintName) == PlayerHint);
            Assert.Equal(new[] { "ACP008" }, second.Diagnostics.Select(diagnostic => diagnostic.Id).ToArray());
            Assert.DoesNotContain(second.GeneratedSources, source => GeneratorResult.WithoutHash(source.HintName) == PlayerHint);
            AssertReused(TypeReason(second, EnemyHint));
        }

        [Fact]
        public void Rerun_AddingFieldToFileWhileAnotherFileHasTargets_ShouldGenerateIt()
        {
            var (_, second) = RunTwice(
                new[] { PlayerSource, EnemySource, UnrelatedSource },
                new[] { PlayerSource.Replace("private Rigidbody _body;", "private Rigidbody _body;\n        [CompoProp] private Transform _head;"), EnemySource, UnrelatedSource });

            Assert.Equal(IncrementalStepRunReason.Modified, TypeReason(second, PlayerHint));
            AssertReused(TypeReason(second, EnemyHint));
            Assert.Equal(1, ModifiedSourceOutputs(second));
            Assert.Contains("private global::UnityEngine.Transform Head", GeneratedText(second, PlayerHint));
            Assert.Contains("private global::UnityEngine.Rigidbody Body", GeneratedText(second, PlayerHint));
        }

        [Fact]
        public void Rerun_AddingAndRemovingFieldsInFilesWithTargets_ShouldFollowEachFile()
        {
            var (_, second) = RunTwice(
                new[] { PlayerSource, EnemySource, UnrelatedSource },
                new[]
                {
                    PlayerSource.Replace("private Rigidbody _body;", "private Rigidbody _body;\n        [CompoProp] private Transform _head;\n        [CompoProp] private Transform _tail;"),
                    EnemySource.Replace("[CompoProp] private Rigidbody _body;", string.Empty),
                    UnrelatedSource,
                });

            Assert.Contains("private global::UnityEngine.Transform Tail", GeneratedText(second, PlayerHint));
            Assert.DoesNotContain("Body", GeneratedText(second, EnemyHint));
            Assert.Equal(2, ModifiedSourceOutputs(second));
        }

        private static void AssertEverythingReused(GeneratorRunResult result)
        {
            Assert.All(result.TrackedSteps[CompoPropSourceGenerator.FieldsStep].SelectMany(step => step.Outputs), output => AssertReused(output.Reason));
            Assert.All(result.TrackedSteps[CompoPropSourceGenerator.TypesStep].SelectMany(step => step.Outputs), output => AssertReused(output.Reason));
            Assert.Equal(0, ModifiedSourceOutputs(result));
        }

        private static (GeneratorRunResult First, GeneratorRunResult Second) RunTwice(string[] before, string[] after)
        {
            var compilation = GeneratorRunner.CreateCompilation(
                before,
                GeneratorRunner.DefaultAssemblyName,
                new[] { LibraryStub.UnityEngine.Reference },
                GeneratorRunner.ParseOptions);
            GeneratorDriver driver = GeneratorRunner.CreateDriver(GeneratorRunner.ParseOptions);
            driver = driver.RunGenerators(compilation);
            var first = driver.GetRunResult().Results.Single();

            var trees = compilation.SyntaxTrees.ToArray();
            Compilation edited = compilation;
            for (var i = 0; i < Math.Min(before.Length, after.Length); i++)
            {
                if (before[i] != after[i])
                {
                    edited = edited.ReplaceSyntaxTree(trees[i], trees[i].WithChangedText(SourceText.From(after[i])));
                }
            }

            edited = edited
                .RemoveSyntaxTrees(trees.Skip(after.Length))
                .AddSyntaxTrees(after.Skip(before.Length).Select((text, index) =>
                    CSharpSyntaxTree.ParseText(text, GeneratorRunner.ParseOptions, $"Added{index}.cs")));
            driver = driver.RunGenerators(edited);
            return (first, driver.GetRunResult().Results.Single());
        }

        private static IncrementalStepRunReason TypeReason(GeneratorRunResult result, string hintName) =>
            result.TrackedSteps[CompoPropSourceGenerator.TypesStep]
                .SelectMany(step => step.Outputs)
                .Single(output => output.Value is TypeOutput type && GeneratorResult.WithoutHash(type.HintName) == hintName)
                .Reason;

        private static string GeneratedText(GeneratorRunResult result, string hintName) =>
            result.GeneratedSources.Single(source => GeneratorResult.WithoutHash(source.HintName) == hintName).SourceText.ToString();

        private static int ModifiedSourceOutputs(GeneratorRunResult result) =>
            result.TrackedOutputSteps["SourceOutput"]
                .SelectMany(step => step.Outputs)
                .Count(output => output.Reason is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New);

        private static void AssertReused(IncrementalStepRunReason reason) =>
            Assert.Contains(reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged });
    }
}
