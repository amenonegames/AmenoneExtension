using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Amenone.AutoComponentProperty
{
    internal static class FieldReader
    {
        private const string HintSuffix = "CompoProp";
        private const string HintPunctuation = "._+`-";

        public static FieldRead? Read(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
        {
            if (context.TargetSymbol is not IFieldSymbol field
                || context.TargetNode is not VariableDeclaratorSyntax declarator
                || context.Attributes.FirstOrDefault() is not { } attribute)
            {
                return null;
            }

            var type = field.ContainingType;
            var hintName = HintName(type);
            var typeProblems = TypeProblems(declarator, type);
            if (typeProblems.Count > 0)
            {
                return new FieldRead(hintName, null, null, typeProblems.ToEquatableArray());
            }

            cancellationToken.ThrowIfCancellationRequested();
            var spot = SourceSpot.Of(declarator.Identifier);
            var shell = ShellOf(type);
            var (componentType, isArray) = LookedUpType(field.Type);
            if (componentType.TypeKind == TypeKind.Error)
            {
                return new FieldRead(hintName, shell, null, EquatableArray<DiagnosticSpec>.Empty);
            }

            if (!ComponentTypes.CanBeLookedUp(componentType))
            {
                var unsupported = spot.With(CompoPropDiagnostics.UnsupportedFieldType, field.Name, field.Type.ToDisplayString());
                return new FieldRead(hintName, shell, null, new[] { unsupported }.ToEquatableArray());
            }

            var problems = new List<DiagnosticSpec>();
            var forbiddenModifier = ForbiddenModifier(field);
            if (forbiddenModifier != null)
            {
                problems.Add(spot.With(CompoPropDiagnostics.FieldNotAssignable, field.Name, forbiddenModifier));
            }

            var lookup = ReadLookup(attribute, componentType, isArray, field.Name, spot, problems);
            var propertyName = ReadPropertyName(attribute, field, context.SemanticModel.Compilation, spot, problems);
            var property = problems.Count == 0 && lookup != null && propertyName != null
                ? new PropertySpec(propertyName, TypeNames.Of(field.Type), TypeNames.Identifier(field.Name), lookup)
                : null;
            return new FieldRead(hintName, shell, property, problems.ToEquatableArray());
        }

        private static List<DiagnosticSpec> TypeProblems(SyntaxNode target, INamedTypeSymbol type)
        {
            var declarations = target.Ancestors().OfType<TypeDeclarationSyntax>().ToList();
            var problems = declarations
                .Where(declaration => !declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
                .Select(declaration => SourceSpot.Of(declaration.Identifier).With(CompoPropDiagnostics.TypeNotPartial, declaration.Identifier.ValueText))
                .ToList();
            if (!ComponentTypes.CanHoldFields(type))
            {
                problems.Add(SourceSpot.Of(declarations[0].Identifier).With(CompoPropDiagnostics.TypeNotComponent, type.ToDisplayString()));
            }

            return problems;
        }

        private static (ITypeSymbol ComponentType, bool IsArray) LookedUpType(ITypeSymbol fieldType) =>
            fieldType is IArrayTypeSymbol { Rank: 1 } array ? (array.ElementType, true) : (fieldType, false);

        private static string? ForbiddenModifier(IFieldSymbol field) =>
            field.IsConst ? "const"
            : field.IsStatic ? "static"
            : field.IsReadOnly ? "readonly"
            : null;

        private static string? ReadLookup(AttributeData attribute, ITypeSymbol componentType, bool isArray, string fieldName, SourceSpot spot, List<DiagnosticSpec> problems)
        {
            var requested = ComponentLookup.Requested(attribute);
            if (ComponentLookup.Resolve(requested, isArray) is { } from)
            {
                return ComponentLookup.Call(from, isArray, TypeNames.Of(componentType));
            }

            problems.Add(spot.With(CompoPropDiagnostics.ArrayNeedsSingleSource, fieldName, requested.ToString()));
            return null;
        }

        private static string? ReadPropertyName(AttributeData attribute, IFieldSymbol field, Compilation compilation, SourceSpot spot, List<DiagnosticSpec> problems)
        {
            var name = PropertyNames.From(field.Name);
            if (name is null)
            {
                problems.Add(spot.With(CompoPropDiagnostics.NoPropertyName, field.Name));
                return null;
            }

            if (name == field.Name)
            {
                problems.Add(spot.With(CompoPropDiagnostics.PropertyNameEqualsField, field.Name, PropertyNames.SuggestedFieldName(name)));
                return null;
            }

            if (FieldSharingPropertyName(attribute, field, name) is { } sibling)
            {
                problems.Add(spot.With(CompoPropDiagnostics.PropertyNameShared, field.Name, name, sibling.Name));
                return null;
            }

            if (ConflictingMember(field, name, compilation) is { } member)
            {
                problems.Add(spot.With(CompoPropDiagnostics.PropertyNameConflict, field.Name, name, member));
                return null;
            }

            return name;
        }

        private static IFieldSymbol? FieldSharingPropertyName(AttributeData attribute, IFieldSymbol field, string propertyName) =>
            field.ContainingType.GetMembers()
                .OfType<IFieldSymbol>()
                .Where(other => !SymbolEqualityComparer.Default.Equals(other, field) && PropertyNames.From(other.Name) == propertyName)
                .FirstOrDefault(other => other.GetAttributes().Any(candidate => SymbolEqualityComparer.Default.Equals(candidate.AttributeClass, attribute.AttributeClass)));

        // Inherited members count only when the type can see them: hiding a private member of a base class changes nothing.
        private static string? ConflictingMember(IFieldSymbol field, string propertyName, Compilation compilation)
        {
            var type = field.ContainingType;
            if (type.Name == propertyName)
            {
                return type.ToDisplayString();
            }

            if (type.TypeParameters.FirstOrDefault(parameter => parameter.Name == propertyName) is { } typeParameter)
            {
                return typeParameter.Name;
            }

            var own = type.GetMembers(propertyName).FirstOrDefault(member => !SymbolEqualityComparer.Default.Equals(member, field));
            if (own != null)
            {
                return own.ToDisplayString();
            }

            // Only a method declared in the type itself clashes with the generated getter (CS0082), whatever its type parameters;
            // one in a base class does not.
            var getter = type.GetMembers(GetterName(propertyName)).FirstOrDefault(HasGetterSignature);
            if (getter != null)
            {
                return getter.ToDisplayString();
            }

            for (var baseType = type.BaseType; baseType != null; baseType = baseType.BaseType)
            {
                var inherited = baseType.GetMembers(propertyName).FirstOrDefault(member => compilation.IsSymbolAccessibleWithin(member, type));
                if (inherited != null)
                {
                    return inherited.ToDisplayString();
                }
            }

            return null;
        }

        private static string GetterName(string propertyName) => "get_" + propertyName;

        private static bool HasGetterSignature(ISymbol member) => member is IMethodSymbol { Parameters.Length: 0 };

        private static TypeShell ShellOf(INamedTypeSymbol type)
        {
            var declarations = new List<string>();
            for (var current = type; current != null; current = current.ContainingType)
            {
                declarations.Insert(0, TypeNames.DeclarationHead(current));
            }

            return new TypeShell(TypeNames.NamespaceOf(type), declarations.ToEquatableArray());
        }

        // Hint names must be unique ignoring case and may hold only a few characters; the hash of the real name keeps
        // 'Player' and 'player', or names that differ only in replaced characters, apart.
        private static string HintName(INamedTypeSymbol type)
        {
            var fullName = TypeNames.FullMetadataName(type);
            return $"{HintSafe(fullName)}.{HintSuffix}.{StableHash.Of(fullName)}.g.cs";
        }

        private static string HintSafe(string name) =>
            new string(name.Select(character => IsHintCharacter(character) ? character : '_').ToArray());

        private static bool IsHintCharacter(char character) =>
            character < 128 && (char.IsLetterOrDigit(character) || HintPunctuation.IndexOf(character) >= 0);
    }
}
