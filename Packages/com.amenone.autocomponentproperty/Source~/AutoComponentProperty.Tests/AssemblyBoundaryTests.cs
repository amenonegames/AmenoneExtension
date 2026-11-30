using System.Linq;
using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    public sealed class AssemblyBoundaryTests
    {
        private const string LibrarySource = @"
using AutoComponentProperty;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""Friend"")]

namespace Sample.Library
{
    public class Health : MonoBehaviour
    {
    }

    public interface IDamageable
    {
    }

    public partial class BaseView : MonoBehaviour
    {
        [CompoProp(GetFrom.Children)] private Rigidbody _body;

        protected object BaseBody => Body;
    }
}";

        [Fact]
        public void Generate_FriendAssemblyUsingAttribute_ShouldWarnCs0436AtTheUseOnly()
        {
            var library = LibraryFrom(GeneratorRunner.Run(LibrarySource).AssertCompilesCleanly());
            const string friend = @"
using AutoComponentProperty;
using UnityEngine;

namespace Sample.Friend
{
    public partial class Player : Sample.Library.BaseView
    {
        [CompoProp(GetFrom.Parent)] private Sample.Library.Health _health;
        [CompoProp(from = GetFrom.Children)] private Sample.Library.IDamageable[] _damageables;

        public object Use() => new object[] { Health, Damageables };
    }
}";

            var result = GeneratorRunner.Run(new[] { friend }, "Friend", new[] { library }, GeneratorRunner.ParseOptions).AssertCompilesCleanly();

            var warnings = result.Output.GetDiagnostics().Where(diagnostic => diagnostic.Id == "CS0436").ToList();
            Assert.NotEmpty(warnings);
            Assert.All(warnings, warning => Assert.Equal("Source0.cs", warning.Location.SourceTree!.FilePath));
            Assert.Contains("GetComponentInParent<global::Sample.Library.Health>(true)", result.Source("Sample.Friend.Player.CompoProp.g.cs"));
        }

        [Fact]
        public void Generate_FriendAssemblyWithoutAttributeUse_ShouldNotWarn()
        {
            var library = LibraryFrom(GeneratorRunner.Run(LibrarySource).AssertCompilesCleanly());
            const string friend = @"
namespace Sample.Friend
{
    public class Unmarked : Sample.Library.BaseView
    {
    }
}";

            var result = GeneratorRunner.Run(new[] { friend }, "Friend", new[] { library }, GeneratorRunner.ParseOptions).AssertCompilesCleanly();

            Assert.Empty(result.Warnings);
        }

        [Fact]
        public void Generate_ReferencingAssemblyWithoutFriendship_ShouldGenerateItsOwnCopy()
        {
            var library = LibraryFrom(GeneratorRunner.Run(LibrarySource).AssertCompilesCleanly());
            const string consumer = @"
using AutoComponentProperty;

namespace Sample.Consumer
{
    public partial class Player : Sample.Library.BaseView
    {
        [CompoProp] private Sample.Library.Health _health;

        public object Use() => Health;
    }
}";

            var result = GeneratorRunner.Run(new[] { consumer }, "Consumer", new[] { library }, GeneratorRunner.ParseOptions).AssertCompilesCleanly();

            Assert.DoesNotContain(result.Warnings, warning => warning.Id == "CS0436");
            Assert.Contains("AutoComponentProperty.Attributes.g.cs", result.HintNames);
        }

        private static LibraryStub LibraryFrom(GeneratorResult result) =>
            LibraryStub.FromImage(result.Output.AssemblyName!, GeneratorRunner.Emit(result.Output));
    }
}
