using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Amenone.AutoComponentProperty
{
    internal static class TypeNames
    {
        // Leaves out nullable reference annotations: generated files are '#nullable disable', where they would warn.
        private static readonly SymbolDisplayFormat FullyQualified = new SymbolDisplayFormat(
            globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Included,
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
            miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers | SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

        private static readonly SymbolDisplayFormat NamespaceFormat = new SymbolDisplayFormat(
            globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

        public static string Of(ITypeSymbol type) => type.ToDisplayString(FullyQualified);

        public static string? NamespaceOf(INamedTypeSymbol type) =>
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(NamespaceFormat);

        public static string Identifier(string name) =>
            SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

        public static string DeclarationHead(INamedTypeSymbol type)
        {
            var keywords = type switch
            {
                { IsRecord: true, TypeKind: TypeKind.Struct } => "partial record struct",
                { IsRecord: true } => "partial record",
                { TypeKind: TypeKind.Struct, IsRefLikeType: true } => "ref partial struct",
                { TypeKind: TypeKind.Struct } => "partial struct",
                { TypeKind: TypeKind.Interface } => "partial interface",
                _ => "partial class",
            };
            return $"{keywords} {Identifier(type.Name)}{TypeParameterList(type)}";
        }

        public static string FullMetadataName(INamedTypeSymbol type)
        {
            var typeNames = new List<string>();
            for (var current = type; current != null; current = current.ContainingType)
            {
                typeNames.Insert(0, current.MetadataName);
            }

            var namespaceNames = new List<string>();
            for (var current = type.ContainingNamespace; !current.IsGlobalNamespace; current = current.ContainingNamespace)
            {
                namespaceNames.Insert(0, current.Name);
            }

            namespaceNames.Add(string.Join("+", typeNames));
            return string.Join(".", namespaceNames);
        }

        private static string TypeParameterList(INamedTypeSymbol type) =>
            type.TypeParameters.Length == 0
                ? string.Empty
                : "<" + string.Join(", ", type.TypeParameters.Select(parameter => Identifier(parameter.Name))) + ">";
    }
}
