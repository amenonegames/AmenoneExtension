using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    internal sealed class GeneratorResult
    {
        public GeneratorResult(
            Compilation output,
            ImmutableArray<Diagnostic> generatorDiagnostics,
            GeneratorDriverRunResult runResult,
            IReadOnlyList<LibraryStub> libraries)
        {
            Output = output;
            GeneratorDiagnostics = generatorDiagnostics;
            RunResult = runResult;
            Libraries = libraries;
        }

        public Compilation Output { get; }

        public ImmutableArray<Diagnostic> GeneratorDiagnostics { get; }

        public GeneratorDriverRunResult RunResult { get; }

        public IReadOnlyList<LibraryStub> Libraries { get; }

        public IEnumerable<string> RawHintNames => RunResult.Results.Single().GeneratedSources.Select(source => source.HintName);

        // Tests name generated files without the per-type hash, which HintNameTests checks on its own.
        public IEnumerable<string> HintNames => RawHintNames.Select(WithoutHash);

        public string[] GeneratorDiagnosticIds => GeneratorDiagnostics.Select(diagnostic => diagnostic.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();

        public IEnumerable<Diagnostic> CompileErrors =>
            Output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        public IEnumerable<Diagnostic> Warnings =>
            Output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning);

        public string Source(string hintName) =>
            RunResult.Results.Single().GeneratedSources.Single(source => WithoutHash(source.HintName) == hintName).SourceText.ToString();

        public static string WithoutHash(string hintName) =>
            Regex.Replace(hintName, @"\.[0-9a-f]{8}\.g\.cs$", ".g.cs");

        public GeneratorResult AssertCompilesCleanly()
        {
            Assert.Null(RunResult.Results.Single().Exception);
            Assert.Empty(GeneratorDiagnostics);
            Assert.Empty(CompileErrors);
            var generatedTrees = RunResult.GeneratedTrees.ToHashSet();
            Assert.DoesNotContain(Warnings, diagnostic => diagnostic.Location.SourceTree is { } tree && generatedTrees.Contains(tree));
            return this;
        }
    }
}
