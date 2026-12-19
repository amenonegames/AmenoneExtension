using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Amenone.ArchitectureGuard.Analyzers
{
    internal sealed class EntryPointInterfaces
    {
        private readonly ImmutableArray<INamedTypeSymbol> _definitions;

        private EntryPointInterfaces(ImmutableArray<INamedTypeSymbol> definitions) => _definitions = definitions;

        public static EntryPointInterfaces? Resolve(Compilation compilation)
        {
            var definitions = MetadataNames.VContainerEntryPoints
                .Select(compilation.GetTypeByMetadataName)
                .OfType<INamedTypeSymbol>()
                .ToImmutableArray();
            return definitions.IsEmpty ? null : new EntryPointInterfaces(definitions);
        }

        public ImmutableArray<INamedTypeSymbol> InheritedBy(INamedTypeSymbol implementedInterface) =>
            _definitions
                .Where(definition => SymbolEqualityComparer.Default.Equals(definition, implementedInterface.OriginalDefinition)
                    || implementedInterface.AllInterfaces.Any(inherited => SymbolEqualityComparer.Default.Equals(definition, inherited.OriginalDefinition)))
                .ToImmutableArray();
    }
}
