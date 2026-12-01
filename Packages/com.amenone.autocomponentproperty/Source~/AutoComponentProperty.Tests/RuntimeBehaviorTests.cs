using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    public sealed class RuntimeBehaviorTests
    {
        private const string Source = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public interface IMarker
    {
    }

    public class Badge : MonoBehaviour, IMarker
    {
    }

    public partial class Player : MonoBehaviour
    {
        [CompoProp] private Rigidbody _body;
        [CompoProp(GetFrom.Children)] private Rigidbody[] _childBodies;
        [CompoProp(from = GetFrom.Parent)] private IMarker _marker;

        public object ReadBody() => Body;

        public object ReadChildBodies() => ChildBodies;

        public object ReadMarker() => Marker;
    }
}";

        private const string LookupFields = @"
        [CompoProp] private Rigidbody _body;
        [CompoProp(GetFrom.Children)] private Rigidbody _childBody;
        [CompoProp(GetFrom.Parent)] private Rigidbody _parentBody;
        [CompoProp] private Rigidbody[] _bodies;
        [CompoProp(GetFrom.Children)] private Rigidbody[] _childBodies;
        [CompoProp(GetFrom.Parent)] private Rigidbody[] _parentBodies;

        public object[] ReadAll() => new object[] { Body, ChildBody, ParentBody, Bodies, ChildBodies, ParentBodies };
";

        private const string ShadowingSource = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample
{
    public class Shadowing : MonoBehaviour
    {
        public new T GetComponent<T>() => default;
        public new T[] GetComponents<T>() => null;
        public new T GetComponentInChildren<T>(bool includeInactive) => default;
        public new T[] GetComponentsInChildren<T>(bool includeInactive) => null;
        public new T GetComponentInParent<T>(bool includeInactive) => default;
        public new T[] GetComponentsInParent<T>(bool includeInactive) => null;
    }

    public partial class HidingPlayer : MonoBehaviour
    {
        public new T GetComponent<T>() => default;
        public new T[] GetComponents<T>() => null;
        public new T GetComponentInChildren<T>(bool includeInactive) => default;
        public new T[] GetComponentsInChildren<T>(bool includeInactive) => null;
        public new T GetComponentInParent<T>(bool includeInactive) => default;
        public new T[] GetComponentsInParent<T>(bool includeInactive) => null;
" + LookupFields + @"
    }

    public partial class HiddenInBasePlayer : Shadowing
    {
" + LookupFields + @"
    }

    public partial class OverloadingPlayer : MonoBehaviour
    {
        public T GetComponent<T>(string tag = null) => default;
        public T[] GetComponents<T>(string tag = null) => null;
        public T GetComponentInChildren<T>(bool includeInactive, string tag = null) => default;
        public T[] GetComponentsInChildren<T>(bool includeInactive, string tag = null) => null;
        public T GetComponentInParent<T>(bool includeInactive, string tag = null) => default;
        public T[] GetComponentsInParent<T>(bool includeInactive, string tag = null) => null;
" + LookupFields + @"
    }

    public partial class NonMethodPlayer : MonoBehaviour
    {
        public new int GetComponent;
        public new int GetComponents => 0;
        public new int GetComponentInChildren;
        public new int GetComponentsInChildren => 0;
        public new int GetComponentInParent;
        public new int GetComponentsInParent => 0;
" + LookupFields + @"
    }
}";

        [Fact]
        public void Property_ReadTwice_ShouldLookUpOnceAndKeepTheComponent()
        {
            var loaded = Loaded.From(GeneratorRunner.Run(Source).AssertCompilesCleanly());
            var player = loaded.CreatePlayer();
            var body = loaded.CreateUnity("UnityEngine.Rigidbody");
            loaded.Attached(player).Add(body);

            Assert.Same(body, loaded.Invoke(player, "ReadBody"));
            Assert.Same(body, loaded.Invoke(player, "ReadBody"));
            Assert.Equal(new[] { "GetComponent" }, loaded.Lookups(player));
        }

        [Fact]
        public void Property_ComponentMissing_ShouldLookUpAgainOnNextRead()
        {
            var loaded = Loaded.From(GeneratorRunner.Run(Source).AssertCompilesCleanly());
            var player = loaded.CreatePlayer();

            Assert.Null(loaded.Invoke(player, "ReadBody"));
            Assert.Null(loaded.Invoke(player, "ReadBody"));
            Assert.Equal(new[] { "GetComponent", "GetComponent" }, loaded.Lookups(player));
        }

        [Fact]
        public void Property_CachedComponentDestroyed_ShouldLookUpAgainThroughUnityEquality()
        {
            var loaded = Loaded.From(GeneratorRunner.Run(Source).AssertCompilesCleanly());
            var player = loaded.CreatePlayer();
            var first = loaded.CreateUnity("UnityEngine.Rigidbody");
            var second = loaded.CreateUnity("UnityEngine.Rigidbody");
            loaded.Attached(player).Add(first);
            loaded.Attached(player).Add(second);

            Assert.Same(first, loaded.Invoke(player, "ReadBody"));
            first.GetType().GetField("IsDestroyed")!.SetValue(first, true);

            Assert.Same(second, loaded.Invoke(player, "ReadBody"));
        }

        [Fact]
        public void Property_ChildrenAndParent_ShouldIncludeInactiveObjects()
        {
            var loaded = Loaded.From(GeneratorRunner.Run(Source).AssertCompilesCleanly());
            var player = loaded.CreatePlayer();
            var body = loaded.CreateUnity("UnityEngine.Rigidbody");
            var badge = Activator.CreateInstance(loaded.Target.GetType("Sample.Badge")!)!;
            loaded.Attached(player).Add(body);
            loaded.Attached(player).Add(badge);

            var children = (Array)loaded.Invoke(player, "ReadChildBodies")!;
            var marker = loaded.Invoke(player, "ReadMarker");

            Assert.Same(body, children.GetValue(0));
            Assert.Same(badge, marker);
            Assert.Equal(new[] { "GetComponentsInChildren:True", "GetComponentInParent:True" }, loaded.Lookups(player));
        }

        [Theory]
        [InlineData("Sample.HidingPlayer")]
        [InlineData("Sample.HiddenInBasePlayer")]
        [InlineData("Sample.OverloadingPlayer")]
        public void Property_LookupNameHiddenOrOverloaded_ShouldCallUnityComponent(string typeName) =>
            AssertEveryLookupCallsUnityComponent(typeName);

        [Fact]
        public void Property_LookupNameTakenByFieldOrProperty_ShouldStillCompileThroughTheCast() =>
            AssertEveryLookupCallsUnityComponent("Sample.NonMethodPlayer");

        private static void AssertEveryLookupCallsUnityComponent(string typeName)
        {
            var loaded = Loaded.From(GeneratorRunner.Run(ShadowingSource).AssertCompilesCleanly());
            var player = loaded.Create(typeName);
            var body = loaded.CreateUnity("UnityEngine.Rigidbody");
            loaded.Attached(player).Add(body);

            var read = (object[])loaded.Invoke(player, "ReadAll")!;

            Assert.All(read.Take(3), single => Assert.Same(body, single));
            Assert.All(read.Skip(3), array => Assert.Same(body, Assert.Single((Array)array)));
            Assert.Equal(
                new[]
                {
                    "GetComponent",
                    "GetComponentInChildren:True",
                    "GetComponentInParent:True",
                    "GetComponents",
                    "GetComponentsInChildren:True",
                    "GetComponentsInParent:True",
                },
                loaded.Lookups(player));
        }

        private sealed class Loaded
        {
            private Loaded(Assembly target, Assembly unity)
            {
                Target = target;
                Unity = unity;
            }

            public Assembly Target { get; }

            public Assembly Unity { get; }

            public static Loaded From(GeneratorResult result)
            {
                var context = new AssemblyLoadContext("CompoProp-" + Guid.NewGuid(), isCollectible: true);
                var unity = context.LoadFromStream(new MemoryStream(LibraryStub.UnityEngine.Image));
                context.Resolving += (_, name) => name.Name == "UnityEngine" ? unity : null;
                var target = context.LoadFromStream(new MemoryStream(GeneratorRunner.Emit(result.Output)));
                return new Loaded(target, unity);
            }

            public object CreatePlayer() => Create("Sample.Player");

            public object Create(string typeName) => Activator.CreateInstance(Target.GetType(typeName)!)!;

            public object CreateUnity(string typeName) => Activator.CreateInstance(Unity.GetType(typeName)!)!;

            public IList<object> Attached(object component) => (IList<object>)ComponentField("Attached").GetValue(component)!;

            public IList<string> Lookups(object component) => (IList<string>)ComponentField("Lookups").GetValue(component)!;

            public object? Invoke(object target, string method) => target.GetType().GetMethod(method)!.Invoke(target, null);

            private FieldInfo ComponentField(string name) => Unity.GetType("UnityEngine.Component")!.GetField(name)!;
        }
    }
}
