using System;
using System.Linq;
using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    public sealed class HintNameTests
    {
        [Fact]
        public void HintName_SameTypeNameInDifferentPlaces_ShouldBeDistinct()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace First
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }

    public partial class Player<T> : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }

    public partial class Outer
    {
        public partial class Player : MonoBehaviour
        {
            [CompoProp] private Rigidbody _body;
        }
    }
}

namespace Second
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }

    namespace Outer
    {
        public partial class Player : MonoBehaviour
        {
            [CompoProp] private Rigidbody _body;
        }
    }
}

public partial class Player : MonoBehaviour
{
    [CompoProp] private Rigidbody _body;
}";
            var result = GeneratorRunner.Run(source).AssertCompilesCleanly();

            Assert.Equal(
                new[]
                {
                    "AutoComponentProperty.Attributes.g.cs",
                    "First.Outer+Player.CompoProp.g.cs",
                    "First.Player.CompoProp.g.cs",
                    "First.Player`1.CompoProp.g.cs",
                    "Player.CompoProp.g.cs",
                    "Second.Outer.Player.CompoProp.g.cs",
                    "Second.Player.CompoProp.g.cs",
                },
                result.HintNames.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        }

        [Fact]
        public void HintName_KeywordAndNonAsciiNames_ShouldUseOnlyPlainCharacters()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace @namespace.@event
{
    public partial class @class<@int> : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;

        public object Use() => Body;
    }

    public partial class Pláyer : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }

    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }

    public partial class 主人公 : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }
}";
            var result = GeneratorRunner.Run(source).AssertCompilesCleanly();

            Assert.All(result.RawHintNames, name => Assert.Matches(@"^[A-Za-z0-9._+`-]+$", name));
            Assert.Contains("namespace.event.class`1.CompoProp.g.cs", result.HintNames);
            Assert.Contains("namespace.event.Pla_yer.CompoProp.g.cs", result.HintNames);
            Assert.Contains("namespace.event.Player.CompoProp.g.cs", result.HintNames);
            Assert.Contains("namespace.event.___.CompoProp.g.cs", result.HintNames);
            var generic = result.Source("namespace.event.class`1.CompoProp.g.cs");
            Assert.Contains("namespace @namespace.@event", generic);
            Assert.Contains("partial class @class<@int>", generic);
        }

        [Fact]
        public void Generate_TypesDifferingOnlyInCase_ShouldGenerateBothWithHintNamesUniqueIgnoringCase()
        {
            const string source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }

    public partial class player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }
}

namespace Game.UI
{
    public partial class View : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }
}

namespace Game.Ui
{
    public partial class View : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
    }
}";
            var result = GeneratorRunner.Run(source).AssertCompilesCleanly();

            var raw = result.RawHintNames.ToArray();
            Assert.Equal(5, raw.Length);
            Assert.Equal(raw.Length, raw.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Contains($"Sample.Player.CompoProp.{StableHash.Of("Sample.Player")}.g.cs", raw);
            Assert.Contains($"Sample.player.CompoProp.{StableHash.Of("Sample.player")}.g.cs", raw);
            Assert.Contains("Game.UI.View.CompoProp.g.cs", result.HintNames);
            Assert.Contains("Game.Ui.View.CompoProp.g.cs", result.HintNames);
        }
    }
}
