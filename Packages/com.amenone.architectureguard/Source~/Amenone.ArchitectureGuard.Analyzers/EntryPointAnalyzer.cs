using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Amenone.ArchitectureGuard.Analyzers
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class EntryPointAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(ArchitectureGuardDiagnostics.EntryPointOutsidePresenter);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.RegisterCompilationStartAction(OnCompilationStart);
        }

        private static void OnCompilationStart(CompilationStartAnalysisContext context)
        {
            if (TargetAssembly.IsPresenter(context.Compilation) || TargetAssembly.IsTest(context.Compilation))
            {
                return;
            }

            var entryPoints = EntryPointInterfaces.Resolve(context.Compilation);
            if (entryPoints is null)
            {
                return;
            }

            var allowAttribute = context.Compilation.GetTypeByMetadataName(MetadataNames.AllowEntryPointAttribute);
            var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
            context.RegisterSymbolStartAction(
                symbolContext => OnTypeStart(symbolContext, entryPoints, allowAttribute, assemblyName),
                SymbolKind.NamedType);
        }

        private static void OnTypeStart(
            SymbolStartAnalysisContext context,
            EntryPointInterfaces entryPoints,
            INamedTypeSymbol? allowAttribute,
            string assemblyName)
        {
            var type = (INamedTypeSymbol)context.Symbol;
            if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
                || (allowAttribute is not null && AllowAttributeScope.HasAttribute(type, allowAttribute)))
            {
                return;
            }

            var writtenEntryPoints = new ConcurrentQueue<WrittenEntryPoint>();
            context.RegisterSyntaxNodeAction(
                nodeContext => CollectWrittenEntryPoint(nodeContext, type, entryPoints, writtenEntryPoints),
                SyntaxKind.SimpleBaseType);
            context.RegisterSymbolEndAction(endContext => ReportEachInterfaceOnce(endContext, type, writtenEntryPoints, assemblyName));
        }

        private static void CollectWrittenEntryPoint(
            SyntaxNodeAnalysisContext context,
            INamedTypeSymbol type,
            EntryPointInterfaces entryPoints,
            ConcurrentQueue<WrittenEntryPoint> writtenEntryPoints)
        {
            var baseType = (SimpleBaseTypeSyntax)context.Node;
            if (!SymbolEqualityComparer.Default.Equals(context.ContainingSymbol, type)
                || context.SemanticModel.GetTypeInfo(baseType.Type, context.CancellationToken).Type is not INamedTypeSymbol { TypeKind: TypeKind.Interface } implemented)
            {
                return;
            }

            var inherited = entryPoints.InheritedBy(implemented);
            if (!inherited.IsEmpty)
            {
                writtenEntryPoints.Enqueue(new WrittenEntryPoint(implemented, inherited, baseType.GetLocation()));
            }
        }

        private static void ReportEachInterfaceOnce(
            SymbolAnalysisContext context,
            INamedTypeSymbol type,
            IEnumerable<WrittenEntryPoint> writtenEntryPoints,
            string assemblyName)
        {
            var reported = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (var written in InDeclarationOrder(type, writtenEntryPoints))
            {
                if (reported.Add(written.Implemented))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        ArchitectureGuardDiagnostics.EntryPointOutsidePresenter,
                        written.Location,
                        assemblyName,
                        type.Name,
                        written.Describe()));
                }
            }
        }

        private static IEnumerable<WrittenEntryPoint> InDeclarationOrder(INamedTypeSymbol type, IEnumerable<WrittenEntryPoint> writtenEntryPoints)
        {
            var declarationTrees = type.DeclaringSyntaxReferences.Select(reference => reference.SyntaxTree).ToList();
            return writtenEntryPoints
                .OrderBy(written => declarationTrees.IndexOf(written.Location.SourceTree!))
                .ThenBy(written => written.Location.SourceSpan.Start);
        }

        private sealed class WrittenEntryPoint
        {
            public WrittenEntryPoint(INamedTypeSymbol implemented, ImmutableArray<INamedTypeSymbol> inherited, Location location)
            {
                Implemented = implemented;
                Inherited = inherited;
                Location = location;
            }

            public INamedTypeSymbol Implemented { get; }

            public ImmutableArray<INamedTypeSymbol> Inherited { get; }

            public Location Location { get; }

            public string Describe()
            {
                var implementedName = Implemented.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                return Inherited.Length == 1 && SymbolEqualityComparer.Default.Equals(Inherited[0], Implemented.OriginalDefinition)
                    ? implementedName
                    : $"{string.Join("、", Inherited.Select(inherited => inherited.Name))} を継ぐ {implementedName}";
            }
        }
    }
}
