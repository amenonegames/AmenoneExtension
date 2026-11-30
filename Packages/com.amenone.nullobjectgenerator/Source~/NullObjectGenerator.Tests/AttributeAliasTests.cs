using System.Linq;
using Xunit;

namespace Amenone.NullObjectGenerator.Tests
{
    public sealed class AttributeAliasTests
    {
        // Pins a Roslyn 4.3 ForAttributeWithMetadataName bug that the README lists as a limitation; a newer Roslyn makes this fail.
        [Fact]
        public void Generate_AliasOnSeveralTypesInOneFile_ShouldSkipAllButFirstInRoslyn43()
        {
            const string source = @"
using N = NullObjectGenerator.InterfaceToNullObjAttribute;

namespace Sample
{
    [N]
    public interface IFoo { void Run(); }

    [N]
    public interface IBar { void Stop(); }
}";
            var result = GeneratorRunner.Run(source);

            Assert.Null(result.RunResult.Results.Single().Exception);
            Assert.Empty(result.GeneratorDiagnostics);
            Assert.Contains("Sample.IFoo.AsNullObj.g.cs", result.HintNames);
            Assert.DoesNotContain("Sample.IBar.AsNullObj.g.cs", result.HintNames);
        }
    }
}
