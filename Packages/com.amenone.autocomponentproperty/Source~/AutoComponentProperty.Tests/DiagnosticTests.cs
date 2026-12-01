using System;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    public sealed class DiagnosticTests
    {
        [Fact]
        public void Generate_TypeNotPartial_ShouldReportAcp001OnceAndSkipTheType()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _first;
        [CompoProp] private Rigidbody _second;
    }

    public class Outer
    {
        public partial class Inner : MonoBehaviour
        {
            [CompoProp] private Rigidbody _body;
        }
    }

    public partial class Fine : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;

        public object Use() => Body;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(new[] { "ACP001", "ACP001" }, result.GeneratorDiagnosticIds);
            Assert.Contains(result.GeneratorDiagnostics, diagnostic => diagnostic.GetMessage().Contains("'Outer'"));
            Assert.DoesNotContain("Sample.Player.CompoProp.g.cs", result.HintNames);
            Assert.DoesNotContain("Sample.Outer+Inner.CompoProp.g.cs", result.HintNames);
            Assert.Contains("Sample.Fine.CompoProp.g.cs", result.HintNames);
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_TypeNotComponent_ShouldReportAcp002()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Plain
    {
        [CompoProp] private Rigidbody _body;
    }

    public partial struct Data
    {
        [CompoProp] private Rigidbody _body;
    }

    public static partial class Tools
    {
        [CompoProp] private static Rigidbody _body;
    }

    public partial record Note
    {
        [CompoProp] private Rigidbody _body;
    }

    public partial class Thing : GameObjectHolder
    {
        [CompoProp] private Rigidbody _body;
    }

    public class GameObjectHolder : UnityEngine.Object
    {
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(Enumerable.Repeat("ACP002", 5), result.GeneratorDiagnosticIds);
            Assert.Single(result.HintNames);
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_StaticReadonlyConstFields_ShouldReportAcp003AndKeepOtherFields()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private static Rigidbody _shared;
        [CompoProp] private readonly Rigidbody _fixed;
        [CompoProp] private const Rigidbody _constant = null;
        [CompoProp] private Rigidbody _good;

        public object Use() => Good;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(new[] { "ACP003", "ACP003", "ACP003" }, result.GeneratorDiagnosticIds);
            Assert.Contains(result.GeneratorDiagnostics, diagnostic => diagnostic.GetMessage().Contains("'const'"));
            var generated = result.Source("Sample.Player.CompoProp.g.cs");
            Assert.Contains("Good", generated);
            Assert.DoesNotContain("Shared", generated);
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_UnsupportedFieldTypes_ShouldReportAcp004()
        {
            const string source = @"
using System.Collections.Generic;
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private List<Rigidbody> _list;
        [CompoProp] private GameObject _owner;
        [CompoProp] private int _count;
        [CompoProp] private Rigidbody[,] _grid;
        [CompoProp] private Rigidbody[][] _jagged;
        [CompoProp] private object _anything;
    }

    public partial class Holder<T> : MonoBehaviour where T : struct
    {
        [CompoProp] private T _value;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(Enumerable.Repeat("ACP004", 7), result.GeneratorDiagnosticIds);
            Assert.Equal(new[] { "AutoComponentProperty.Attributes.g.cs" }, result.HintNames);
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_UnsupportedFieldTypeWithOtherProblems_ShouldReportOnlyAcp004()
        {
            const string source = @"
using System.Collections.Generic;
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private GameObject Owner;
        [CompoProp] private static List<Rigidbody> _;
        [CompoProp] private int _count;
        [CompoProp] private int count;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(Enumerable.Repeat("ACP004", 4), result.GeneratorDiagnosticIds);
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_ArrayWithCombinedOrEmptyGetFrom_ShouldReportAcp005()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp(GetFrom.This | GetFrom.Children)] private Rigidbody[] _bodies;
        [CompoProp((GetFrom)0)] private Transform[] _none;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(new[] { "ACP005", "ACP005" }, result.GeneratorDiagnosticIds);
            Assert.Contains(result.GeneratorDiagnostics, diagnostic => diagnostic.GetMessage().Contains("'This, Children'"));
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_FieldNameWithoutLetter_ShouldReportAcp006()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _;
        [CompoProp] private Rigidbody __1;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(new[] { "ACP006", "ACP006" }, result.GeneratorDiagnosticIds);
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_PropertyNameSameAsField_ShouldReportAcp007WithSuggestion()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody Body;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(new[] { "ACP007" }, result.GeneratorDiagnosticIds);
            Assert.Contains("'_body'", result.GeneratorDiagnostics.Single().GetMessage());
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_PropertyNameConflictingWithMembers_ShouldReportAcp008()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public class Base : MonoBehaviour
    {
        protected int Health;
        internal void Heal() { }
    }

    public partial class Player : Base
    {
        [CompoProp] private Rigidbody _speed;
        [CompoProp] private Rigidbody _jump;
        [CompoProp] private Rigidbody _part;
        [CompoProp] private Rigidbody _player;
        [CompoProp] private Rigidbody _health;
        [CompoProp] private Rigidbody _heal;

        public int Speed;

        public void Jump() { }

        public class Part { }
    }

    public partial class Holder<TBody> : MonoBehaviour
    {
        [CompoProp] private Rigidbody _tBody;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(Enumerable.Repeat("ACP008", 7), result.GeneratorDiagnosticIds);
            Assert.Contains(result.GeneratorDiagnostics, diagnostic => diagnostic.GetMessage().Contains("'Sample.Base.Health'"));
            Assert.Equal(new[] { "AutoComponentProperty.Attributes.g.cs" }, result.HintNames);
            Assert.Empty(result.CompileErrors);
        }

        [Theory]
        [InlineData("get_Body()", "'Sample.Player.get_Body()'")]
        [InlineData("get_Body<T>()", "'Sample.Player.get_Body<T>()'")]
        public void Generate_GetterNamedMethodInSameType_ShouldReportAcp008(string method, string reported)
        {
            var source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;

        private Rigidbody " + method + @" => null;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(new[] { "ACP008" }, result.GeneratorDiagnosticIds);
            Assert.Contains(reported, result.GeneratorDiagnostics.Single().GetMessage());
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_GetterNamedMethodInOtherPartialFile_ShouldReportAcp008()
        {
            const string first = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }
}";
            const string second = @"
using UnityEngine;

namespace Sample
{
    public partial class Player
    {
        private Rigidbody get_Body() => null;
    }
}";
            var result = GeneratorRunner.Run(first, second);

            Assert.Equal(new[] { "ACP008" }, result.GeneratorDiagnosticIds);
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_GetterNamedMethodWithParameters_ShouldGenerate()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;

        private Rigidbody? get_Body(int index) => null;

        public object Use() => Body;
    }
}";
            GeneratorRunner.Run(source).AssertCompilesCleanly();
        }

        [Fact]
        public void Generate_GetterNamedMethodInBaseClass_ShouldGenerateWithoutWarnings()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public class Base : MonoBehaviour
    {
        public Rigidbody? get_Body() => null;
    }

    public partial class Player : Base
    {
        [CompoProp] private Rigidbody? _body;

        public object Use() => Body;
    }
}";
            var result = GeneratorRunner.Run(source).AssertCompilesCleanly();

            Assert.Empty(result.Warnings);
        }

        [Fact]
        public void Generate_TwoFieldsWithSameProperty_ShouldReportAcp009ForBoth()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
        [CompoProp] private Rigidbody body;
        [CompoProp] private Transform _head;

        public object Use() => Head;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Equal(new[] { "ACP009", "ACP009" }, result.GeneratorDiagnosticIds);
            Assert.Contains("Head", result.Source("Sample.Player.CompoProp.g.cs"));
            Assert.Empty(result.CompileErrors);
        }

        [Fact]
        public void Generate_UnresolvedFieldType_ShouldLeaveTheErrorToTheCompiler()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Missing _missing;
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Empty(result.GeneratorDiagnostics);
            Assert.Equal(new[] { "CS0246" }, result.CompileErrors.Select(diagnostic => diagnostic.Id).Distinct().ToArray());
        }

        [Fact]
        public void Descriptors_All_ShouldBeErrorsWithSequentialIds()
        {
            var descriptors = typeof(CompoPropDiagnostics)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(field => (DiagnosticDescriptor)field.GetValue(null)!)
                .ToArray();

            Assert.All(descriptors, descriptor => Assert.Equal(DiagnosticSeverity.Error, descriptor.DefaultSeverity));
            Assert.Equal(
                Enumerable.Range(1, descriptors.Length).Select(number => $"ACP{number:000}"),
                descriptors.Select(descriptor => descriptor.Id).OrderBy(id => id, StringComparer.Ordinal));
        }
    }
}
