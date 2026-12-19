using System.Linq;
using Xunit;

namespace Amenone.ArchitectureGuard.Analyzers.Tests
{
    public sealed class EntryPointAnalyzerTests
    {
        private const string LogicAssembly = "Game.Logic";

        [Theory]
        [InlineData("IInitializable", "public void Initialize() {}")]
        [InlineData("IPostInitializable", "public void PostInitialize() {}")]
        [InlineData("IStartable", "public void Start() {}")]
        [InlineData("IPostStartable", "public void PostStart() {}")]
        [InlineData("IAsyncStartable", "public Task StartAsync(CancellationToken cancellation = default) => Task.CompletedTask;")]
        [InlineData("IFixedTickable", "public void FixedTick() {}")]
        [InlineData("IPostFixedTickable", "public void PostFixedTick() {}")]
        [InlineData("ITickable", "public void Tick() {}")]
        [InlineData("IPostTickable", "public void PostTick() {}")]
        [InlineData("ILateTickable", "public void LateTick() {}")]
        [InlineData("IPostLateTickable", "public void PostLateTick() {}")]
        public void LogicAssembly_EntryPointImplementation_ShouldReportAG0009(string entryPoint, string member)
        {
            var source = $$"""
                using System.Threading;
                using System.Threading.Tasks;
                using VContainer.Unity;

                public sealed class Loop : {{entryPoint}}
                {
                    {{member}}
                }
                """;

            Assert.Equal(new[] { "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void EntryPointOutsidePresenter_ShouldNameAssemblyTypeAndInterface()
        {
            const string source = """
                using VContainer.Unity;

                public sealed class Loop : ITickable
                {
                    public void Tick() {}
                }
                """;

            var diagnostic = Assert.Single(AnalyzerRunner.Analyze(
                source,
                assemblyName: LogicAssembly,
                libraries: new[] { LibraryStub.VContainer }));

            Assert.StartsWith(
                "アセンブリ Game.Logic の Loop が VContainer のエントリーポイント ITickable を実装しています。",
                diagnostic.GetMessage());
        }

        [Fact]
        public void SeveralEntryPoints_ShouldReportAG0009AtEachInterface()
        {
            const string source = """
                using System;
                using VContainer.Unity;

                public sealed class Loop : IDisposable, IStartable, ITickable
                {
                    public void Start() {}

                    public void Tick() {}

                    public void Dispose() {}
                }
                """;

            var diagnostics = AnalyzerRunner.Analyze(source, assemblyName: LogicAssembly, libraries: new[] { LibraryStub.VContainer });

            Assert.Equal(
                new[] { "IStartable", "ITickable" },
                diagnostics
                    .Select(diagnostic => diagnostic.Location.SourceTree!.ToString().Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length))
                    .OrderBy(text => text)
                    .ToArray());
        }

        [Fact]
        public void DisposableOnly_ShouldNotReport()
        {
            const string source = """
                using System;

                public sealed class Holder : IDisposable
                {
                    public void Dispose() {}
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void StructAndRecord_EntryPoint_ShouldReportAG0009Each()
        {
            const string source = """
                using VContainer.Unity;

                public struct LoopValue : ITickable
                {
                    public void Tick() {}
                }

                public sealed record LoopRecord(int Count) : IStartable
                {
                    public void Start() {}
                }
                """;

            Assert.Equal(new[] { "AG0009", "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void NestedType_EntryPoint_ShouldReportAG0009Once()
        {
            const string source = """
                using VContainer.Unity;

                public static class Loops
                {
                    public sealed class Loop : ITickable
                    {
                        public void Tick() {}
                    }
                }
                """;

            Assert.Equal(new[] { "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void DerivedTypeWithoutWritingInterface_ShouldNotReportAgain()
        {
            const string source = """
                using VContainer.Unity;

                public abstract class LoopBase : ITickable
                {
                    public abstract void Tick();
                }

                public sealed class Loop : LoopBase
                {
                    public override void Tick() {}
                }
                """;

            Assert.Equal(new[] { "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void DerivedTypeWritingInterfaceAgain_ShouldReportAG0009AtEachDeclaration()
        {
            const string source = """
                using VContainer.Unity;

                public abstract class LoopBase : ITickable
                {
                    public abstract void Tick();
                }

                public sealed class Loop : LoopBase, ITickable
                {
                    public override void Tick() {}
                }
                """;

            Assert.Equal(new[] { "AG0009", "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void PartialTypeWritingSameInterfaceInEachPart_ShouldReportAG0009Once()
        {
            const string source = """
                using VContainer.Unity;

                public sealed partial class Loop : ITickable
                {
                    public void Tick() {}
                }

                public sealed partial class Loop : ITickable
                {
                }
                """;

            Assert.Equal(new[] { "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void PartialTypeWritingDifferentInterfaces_ShouldReportAG0009PerInterface()
        {
            const string source = """
                using VContainer.Unity;

                public sealed partial class Loop : ITickable
                {
                    public void Tick() {}
                }

                public sealed partial class Loop : IStartable
                {
                    public void Start() {}
                }
                """;

            Assert.Equal(new[] { "AG0009", "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void OwnInterfaceInheritingEntryPoint_ShouldReportAtImplementingTypeOnly()
        {
            const string source = """
                using VContainer.Unity;

                public interface IGameLoop : IStartable, ITickable {}

                public sealed class Loop : IGameLoop
                {
                    public void Start() {}

                    public void Tick() {}
                }
                """;

            var diagnostic = Assert.Single(AnalyzerRunner.Analyze(
                source,
                assemblyName: LogicAssembly,
                libraries: new[] { LibraryStub.VContainer }));

            Assert.StartsWith(
                "アセンブリ Game.Logic の Loop が VContainer のエントリーポイント IStartable、ITickable を継ぐ IGameLoop を実装しています。",
                diagnostic.GetMessage());
        }

        [Fact]
        public void GeneratedFile_EntryPoint_ShouldNotReport()
        {
            const string source = """
                // <auto-generated/>
                using VContainer.Unity;

                public sealed class Loop : ITickable
                {
                    public void Tick() {}
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void GeneratedType_EntryPoint_ShouldNotReport()
        {
            const string source = """
                using System.CodeDom.Compiler;
                using VContainer.Unity;

                [GeneratedCode("ArchitectureGuardTests", "1.0")]
                public sealed class Loop : ITickable
                {
                    public void Tick() {}
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void PartialTypeWithEntryPointOnlyInGeneratedPart_ShouldNotReport()
        {
            var files = new[]
            {
                new SourceFile("Loop.cs", """
                    public sealed partial class Loop
                    {
                    }
                    """),
                new SourceFile("Loop.g.cs", """
                    using VContainer.Unity;

                    public sealed partial class Loop : ITickable
                    {
                        public void Tick() {}
                    }
                    """),
            };

            Assert.Empty(AnalyzerRunner.AnalyzeFiles(files, LibraryStub.VContainer));
        }

        [Fact]
        public void PartialTypeWithEntryPointInGeneratedAndHandWrittenParts_ShouldReportAtHandWrittenPartOnce()
        {
            var files = new[]
            {
                new SourceFile("Loop.g.cs", """
                    using VContainer.Unity;

                    public sealed partial class Loop : ITickable
                    {
                        public void Tick() {}
                    }
                    """),
                new SourceFile("Loop.cs", """
                    using VContainer.Unity;

                    public sealed partial class Loop : ITickable
                    {
                    }
                    """),
            };

            var diagnostic = Assert.Single(AnalyzerRunner.AnalyzeFiles(files, LibraryStub.VContainer));

            Assert.Equal("AG0009", diagnostic.Id);
            Assert.Equal("Loop.cs", diagnostic.Location.SourceTree!.FilePath);
        }

        [Theory]
        [InlineData("Game.Presenter")]
        [InlineData("game.adv.presenter")]
        [InlineData("Game.PRESENTERS")]
        [InlineData("Game-Presenter_View")]
        public void PresenterAssembly_EntryPoint_ShouldNotReport(string assemblyName)
        {
            const string source = """
                using VContainer.Unity;

                public sealed class LoopPresenter : IStartable, ITickable
                {
                    public void Start() {}

                    public void Tick() {}
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(assemblyName, source, LibraryStub.VContainer));
        }

        [Theory]
        [InlineData("Game.NonPresenter")]
        [InlineData("Game.Testing")]
        public void AssemblyWithMarkerInsideSegment_EntryPoint_ShouldReportAG0009(string assemblyName)
        {
            const string source = """
                using VContainer.Unity;

                public sealed class Loop : ITickable
                {
                    public void Tick() {}
                }
                """;

            Assert.Equal(new[] { "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(assemblyName, source, LibraryStub.VContainer));
        }

        [Theory]
        [InlineData("Game.Logic.Tests")]
        [InlineData("Game_Logic-TEST")]
        public void TestAssemblyByName_EntryPoint_ShouldNotReport(string assemblyName)
        {
            const string source = """
                using VContainer.Unity;

                public sealed class FakeLoop : ITickable
                {
                    public void Tick() {}
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(assemblyName, source, LibraryStub.VContainer));
        }

        [Fact]
        public void AssemblyReferencingTestRunner_EntryPoint_ShouldNotReport()
        {
            const string source = """
                using VContainer.Unity;

                public sealed class FakeLoop : ITickable
                {
                    [UnityEngine.TestTools.UnityTest]
                    public void Tick() {}
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn("Game.Logic.Spec", source, LibraryStub.VContainer, LibraryStub.TestRunner));
        }

        [Fact]
        public void AllowEntryPoint_OnType_ShouldNotReport()
        {
            const string source = """
                using Amenone.ArchitectureGuard;
                using VContainer.Unity;

                [AllowEntryPoint("時計を進める唯一の入口で、Presenter より先に進める必要があるため")]
                public sealed class ClockDriver : IStartable, ITickable
                {
                    public void Start() {}

                    public void Tick() {}
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void AllowEntryPoint_OnOuterType_ShouldNotCoverNestedType()
        {
            const string source = """
                using Amenone.ArchitectureGuard;
                using VContainer.Unity;

                [AllowEntryPoint("時計を進める唯一の入口で、Presenter より先に進める必要があるため")]
                public sealed class ClockDriver : ITickable
                {
                    public void Tick() {}

                    public sealed class Inner : ITickable
                    {
                        public void Tick() {}
                    }
                }
                """;

            Assert.Equal(new[] { "AG0009" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void AllowEntryPoint_ShortReason_ShouldReportAG0004Only()
        {
            const string source = """
                using Amenone.ArchitectureGuard;
                using VContainer.Unity;

                [AllowEntryPoint("必要")]
                public sealed class ClockDriver : ITickable
                {
                    public void Tick() {}
                }
                """;

            Assert.Equal(new[] { "AG0004" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void PragmaDisableAG0009_ShouldReportAG0005()
        {
            const string source = """
                using VContainer.Unity;

                #pragma warning disable AG0009
                public sealed class Loop : ITickable
                #pragma warning restore AG0009
                {
                    public void Tick() {}
                }
                """;

            Assert.Equal(new[] { "AG0005" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void SuppressMessageAG0009_ShouldReportAG0005()
        {
            const string source = """
                using System.Diagnostics.CodeAnalysis;
                using VContainer.Unity;

                [SuppressMessage("Amenone.ArchitectureGuard", "AG0009")]
                public sealed class Loop : ITickable
                {
                    public void Tick() {}
                }
                """;

            Assert.Equal(new[] { "AG0005" }, AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void LogicAssembly_OwnEntryPointLookalikeWithVContainer_ShouldNotReport()
        {
            const string source = """
                namespace Game
                {
                    public interface ITickable
                    {
                        void Tick();
                    }

                    public sealed class Loop : ITickable
                    {
                        public void Tick() {}
                    }
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source, LibraryStub.VContainer));
        }

        [Fact]
        public void Compilation_WithoutVContainer_OwnEntryPointLookalike_ShouldReportNothing()
        {
            const string source = """
                namespace Game
                {
                    public interface IStartable
                    {
                        void Start();
                    }

                    public sealed class Loop : IStartable
                    {
                        public void Start() {}
                    }
                }
                """;

            Assert.Empty(AnalyzerRunner.AnalyzeIdsIn(LogicAssembly, source));
        }
    }
}
