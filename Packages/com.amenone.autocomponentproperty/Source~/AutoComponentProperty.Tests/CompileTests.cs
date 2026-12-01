using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    public sealed class CompileTests
    {
        [Fact]
        public void Generate_EachGetFromForSingleAndArrayFields_ShouldCallMatchingLookup()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
        [CompoProp(GetFrom.This)] private Rigidbody[] _bodies;
        [CompoProp(GetFrom.Children)] private Transform _child;
        [CompoProp(GetFrom.Children)] private Transform[] _childList;
        [CompoProp(from = GetFrom.Parent)] private Transform _parent;
        [CompoProp(from = GetFrom.Parent)] private Transform[] _parentList;
        [CompoProp(GetFrom.Children, from = GetFrom.Parent)] private Rigidbody _overridden;

        public object Use() => new object[] { Body, Bodies, Child, ChildList, Parent, ParentList, Overridden };
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("return _body = ((global::UnityEngine.Component)this).GetComponent<global::UnityEngine.Rigidbody>();", generated);
            Assert.Contains("return _bodies = ((global::UnityEngine.Component)this).GetComponents<global::UnityEngine.Rigidbody>();", generated);
            Assert.Contains("return _child = ((global::UnityEngine.Component)this).GetComponentInChildren<global::UnityEngine.Transform>(true);", generated);
            Assert.Contains("return _childList = ((global::UnityEngine.Component)this).GetComponentsInChildren<global::UnityEngine.Transform>(true);", generated);
            Assert.Contains("return _parent = ((global::UnityEngine.Component)this).GetComponentInParent<global::UnityEngine.Transform>(true);", generated);
            Assert.Contains("return _parentList = ((global::UnityEngine.Component)this).GetComponentsInParent<global::UnityEngine.Transform>(true);", generated);
            Assert.Contains("return _overridden = ((global::UnityEngine.Component)this).GetComponentInParent<global::UnityEngine.Rigidbody>(true);", generated);
        }

        [Fact]
        public void Generate_InterfaceFields_ShouldLookUpTheInterface()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public interface IDamageable
    {
    }

    public partial class Player : MonoBehaviour
    {
        [CompoProp] private IDamageable _damageable;
        [CompoProp(GetFrom.Children)] private IDamageable[] _damageables;

        public object Use() => new object[] { Damageable, Damageables };
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("private global::Sample.IDamageable Damageable", generated);
            Assert.Contains("GetComponent<global::Sample.IDamageable>()", generated);
            Assert.Contains("GetComponentsInChildren<global::Sample.IDamageable>(true)", generated);
        }

        [Fact]
        public void Generate_FlagCombinationOnSingleField_ShouldFallBackToGetComponent()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp(GetFrom.This | GetFrom.Children)] private Rigidbody _body;
        [CompoProp(GetFrom.Children | GetFrom.Parent)] private Transform _anchor;

        public object Use() => new object[] { Body, Anchor };
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("return _body = ((global::UnityEngine.Component)this).GetComponent<global::UnityEngine.Rigidbody>();", generated);
            Assert.Contains("return _anchor = ((global::UnityEngine.Component)this).GetComponent<global::UnityEngine.Transform>();", generated);
        }

        [Fact]
        public void Generate_NestedTypes_ShouldWrapInPartialOuterDeclarations()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public static partial class Holder
    {
        public partial struct Box
        {
            public partial record Shelf
            {
                internal partial class Slot : MonoBehaviour
                {
                    [CompoProp] private Rigidbody _body;

                    public object Use() => Body;
                }
            }
        }
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Holder+Box+Shelf+Slot.CompoProp.g.cs");

            Assert.Contains("partial class Holder", generated);
            Assert.Contains("partial struct Box", generated);
            Assert.Contains("partial record Shelf", generated);
            Assert.Contains("partial class Slot", generated);
        }

        [Fact]
        public void Generate_GenericTypes_ShouldKeepTypeParameters()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public class Tagged<TTag> : MonoBehaviour
    {
    }

    public partial class Outer<TOuter>
    {
        public partial class Holder<T> : MonoBehaviour where T : Component
        {
            [CompoProp] private Rigidbody _body;
            [CompoProp] private Piece _mainPiece;
            [CompoProp] private Tagged<int> _tagged;
            [CompoProp(GetFrom.Children)] private Tagged<TOuter>[] _taggedChildren;

            public object Use() => new object[] { Body, MainPiece, Tagged, TaggedChildren };

            public partial class Piece : MonoBehaviour
            {
            }
        }
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Outer`1+Holder`1.CompoProp.g.cs");

            Assert.Contains("partial class Outer<TOuter>", generated);
            Assert.Contains("partial class Holder<T>", generated);
            Assert.Contains("private global::Sample.Outer<TOuter>.Holder<T>.Piece MainPiece", generated);
            Assert.Contains("private global::Sample.Tagged<int> Tagged", generated);
            Assert.Contains("GetComponentsInChildren<global::Sample.Tagged<TOuter>>(true)", generated);
        }

        [Fact]
        public void Generate_TypeParameterFields_ShouldLookUpTheTypeParameter()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Outer<TOuter> where TOuter : Component
    {
        public partial class Holder<T> : MonoBehaviour where T : Component
        {
            [CompoProp] private T _value;
            [CompoProp(GetFrom.Children)] private T[] _values;
            [CompoProp(GetFrom.Parent)] private TOuter _outerPart;

            public object Use() => new object[] { Value, Values, OuterPart };
        }
    }

    public partial class Free<TAny> : MonoBehaviour
    {
        [CompoProp] private TAny _any;
        [CompoProp(GetFrom.Children)] private TAny[] _anyChildren;

        public object Use() => new object[] { Any, AnyChildren };
    }
}";
            var result = GeneratorRunner.Run(source).AssertCompilesCleanly();
            var holder = result.Source("Sample.Outer`1+Holder`1.CompoProp.g.cs");
            var free = result.Source("Sample.Free`1.CompoProp.g.cs");

            Assert.Contains("private T Value", holder);
            Assert.Contains("return _value = ((global::UnityEngine.Component)this).GetComponent<T>();", holder);
            Assert.Contains("private T[] Values", holder);
            Assert.Contains("return _values = ((global::UnityEngine.Component)this).GetComponentsInChildren<T>(true);", holder);
            Assert.Contains("private TOuter OuterPart", holder);
            Assert.Contains("return _outerPart = ((global::UnityEngine.Component)this).GetComponentInParent<TOuter>(true);", holder);
            Assert.Contains("return _any = ((global::UnityEngine.Component)this).GetComponent<TAny>();", free);
            Assert.Contains("return _anyChildren = ((global::UnityEngine.Component)this).GetComponentsInChildren<TAny>(true);", free);
        }

        [Fact]
        public void Generate_AttributeWrittenInOtherForms_ShouldGenerate()
        {
            const string qualified = @"
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [AutoComponentProperty.CompoProp] private Rigidbody _first;
        [AutoComponentProperty.CompoPropAttribute(AutoComponentProperty.GetFrom.Children)] private Rigidbody _second;
        [global::AutoComponentProperty.CompoPropAttribute(from = global::AutoComponentProperty.GetFrom.Parent)] private Rigidbody _third;
        [SerializeField, AutoComponentProperty.CompoProp] private Rigidbody _fourth;

        public object Use() => new object[] { First, Second, Third, Fourth };
    }
}";
            const string imported = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Enemy : MonoBehaviour
    {
        [CompoPropAttribute] private Rigidbody _body;

        public object Use() => Body;
    }
}";
            var result = GeneratorRunner.Run(qualified, imported).AssertCompilesCleanly();
            var player = result.Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("return _first = ((global::UnityEngine.Component)this).GetComponent<global::UnityEngine.Rigidbody>();", player);
            Assert.Contains("return _second = ((global::UnityEngine.Component)this).GetComponentInChildren<global::UnityEngine.Rigidbody>(true);", player);
            Assert.Contains("return _third = ((global::UnityEngine.Component)this).GetComponentInParent<global::UnityEngine.Rigidbody>(true);", player);
            Assert.Contains("return _fourth = ((global::UnityEngine.Component)this).GetComponent<global::UnityEngine.Rigidbody>();", player);
            Assert.Contains("return _body = ((global::UnityEngine.Component)this).GetComponent<global::UnityEngine.Rigidbody>();", result.Source("Sample.Enemy.CompoProp.g.cs"));
        }

        [Fact]
        public void Generate_BaseMembersStartingInLowercase_ShouldNotConflict()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public class LegacyBase : MonoBehaviour
    {
        public Rigidbody rigidbody => null;

        public Component camera => null;
    }

    public partial class Player : LegacyBase
    {
        [CompoProp] private Rigidbody _rigidbody;
        [CompoProp] private Transform _camera;
        [CompoProp] private Transform _transform;

        public object Use() => new object[] { Rigidbody, Camera, Transform, rigidbody, camera, transform };
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("private global::UnityEngine.Rigidbody Rigidbody", generated);
            Assert.Contains("private global::UnityEngine.Transform Camera", generated);
            Assert.Contains("private global::UnityEngine.Transform Transform", generated);
        }

        [Fact]
        public void Generate_GlobalNamespace_ShouldWriteNoNamespace()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

public partial class GlobalPlayer : MonoBehaviour
{
    [CompoProp] private Rigidbody _body;

    public object Use() => Body;
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("GlobalPlayer.CompoProp.g.cs");

            Assert.DoesNotContain("namespace", generated);
        }

        [Fact]
        public void Generate_FileScopedNamespace_ShouldCompile()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample.Scoped;

public partial class Player : MonoBehaviour
{
    [CompoProp] private Rigidbody _body;

    public object Use() => Body;
}";
            var result = GeneratorRunner.Run(new[] { source }, GeneratorRunner.DefaultAssemblyName, new LibraryStub[0], new CSharpParseOptions(LanguageVersion.CSharp10))
                .AssertCompilesCleanly();

            Assert.Contains("namespace Sample.Scoped", result.Source("Sample.Scoped.Player.CompoProp.g.cs"));
        }

        [Fact]
        public void Generate_UserTypesShadowingUnityNames_ShouldUseFullyQualifiedNames()
        {
            const string source = @"
using AutoComponentProperty;

namespace Sample
{
    public class Rigidbody : global::UnityEngine.MonoBehaviour
    {
    }

    namespace UnityEngine
    {
        public class Transform
        {
        }
    }

    public partial class Player : global::UnityEngine.MonoBehaviour
    {
        [CompoProp] private global::UnityEngine.Rigidbody _engineBody;
        [CompoProp] private Rigidbody _sampleBody;
        [CompoProp] private global::UnityEngine.Transform _engineTransform;

        public object Use() => new object[] { EngineBody, SampleBody, EngineTransform };
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("GetComponent<global::UnityEngine.Rigidbody>()", generated);
            Assert.Contains("GetComponent<global::Sample.Rigidbody>()", generated);
            Assert.Contains("GetComponent<global::UnityEngine.Transform>()", generated);
        }

        [Fact]
        public void Generate_NullableAnnotatedFields_ShouldCompileWithoutAnyWarning()
        {
            const string source = @"
#nullable enable
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public interface IDamageable
    {
    }

    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody? _body;
        [CompoProp(GetFrom.Children)] private Transform?[]? _parts;
        [CompoProp] private IDamageable? _damageable;
        [CompoProp] private Transform _plain = null!;

        public string Describe() => Body.ToString() + Parts.Length + Damageable.ToString() + Plain.ToString();
    }
}";
            var result = GeneratorRunner.Run(source).AssertCompilesCleanly();

            Assert.Empty(result.Warnings);
            Assert.DoesNotContain("?", result.Source("Sample.Player.CompoProp.g.cs"));
        }

        [Fact]
        public void Generate_SeveralVariablesInOneDeclaration_ShouldGenerateEach()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp(GetFrom.Children)] private Rigidbody _first, _second;

        public object Use() => new object[] { First, Second };
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("return _first = ((global::UnityEngine.Component)this).GetComponentInChildren<global::UnityEngine.Rigidbody>(true);", generated);
            Assert.Contains("return _second = ((global::UnityEngine.Component)this).GetComponentInChildren<global::UnityEngine.Rigidbody>(true);", generated);
        }

        [Fact]
        public void Generate_PartialDeclarationsInSeveralFiles_ShouldGenerateOneFile()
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
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player
    {
        [CompoProp] private Transform _head;

        public object Use() => new object[] { Body, Head };
    }
}";
            var result = GeneratorRunner.Run(first, second).AssertCompilesCleanly();

            Assert.Single(result.HintNames, name => name == "Sample.Player.CompoProp.g.cs");
        }

        [Fact]
        public void Generate_KeywordFieldName_ShouldEscapeTheField()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody @class;

        public object Use() => Class;
    }
}";
            var generated = GeneratorRunner.Run(source).AssertCompilesCleanly().Source("Sample.Player.CompoProp.g.cs");

            Assert.Contains("return @class = ((global::UnityEngine.Component)this).GetComponent<global::UnityEngine.Rigidbody>();", generated);
        }

        [Fact]
        public void Generate_BasePrivateMemberWithSameName_ShouldGenerate()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Base : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;

        protected object BaseBody => Body;
    }

    public partial class Player : Base
    {
        [CompoProp] private Rigidbody _body;

        public object Use() => Body;
    }
}";
            var result = GeneratorRunner.Run(source).AssertCompilesCleanly();

            Assert.DoesNotContain(result.Warnings, warning => warning.Id == "CS0108");
        }

        [Theory]
        [InlineData("Camera", new string[0])]
        [InlineData("Transform", new[] { "CS1061" })]
        public void Generate_PropertyNamedLikeAType_ShouldReachStaticMembersOnlyWhenThePropertyHasThatType(string fieldType, string[] expectedErrors)
        {
            var source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public class Camera : MonoBehaviour
    {
        public static Camera main;
    }

    public partial class Player : MonoBehaviour
    {
        [CompoProp] private " + fieldType + @" _camera;

        public object Use() => new object[] { Camera, Camera.main };
    }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Empty(result.GeneratorDiagnostics);
            Assert.Equal(expectedErrors, result.CompileErrors.Select(diagnostic => diagnostic.Id).ToArray());
        }
    }
}
