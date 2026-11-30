using System;
using System.Collections.Generic;
using System.IO;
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

            public object CreatePlayer() => Activator.CreateInstance(Target.GetType("Sample.Player")!)!;

            public object CreateUnity(string typeName) => Activator.CreateInstance(Unity.GetType(typeName)!)!;

            public IList<object> Attached(object component) => (IList<object>)ComponentField("Attached").GetValue(component)!;

            public IList<string> Lookups(object component) => (IList<string>)ComponentField("Lookups").GetValue(component)!;

            public object? Invoke(object target, string method) => target.GetType().GetMethod(method)!.Invoke(target, null);

            private FieldInfo ComponentField(string name) => Unity.GetType("UnityEngine.Component")!.GetField(name)!;
        }
    }
}
