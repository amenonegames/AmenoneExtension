using Microsoft.CodeAnalysis;

namespace Amenone.AutoComponentProperty
{
    internal static class ComponentTypes
    {
        public static bool CanHoldFields(ITypeSymbol type) => type.TypeKind == TypeKind.Class && DerivesFromComponent(type);

        // A value-type constraint would make the generated 'field == null' fail to compile.
        public static bool CanBeLookedUp(ITypeSymbol type) =>
            type switch
            {
                ITypeParameterSymbol parameter => !parameter.HasValueTypeConstraint && !parameter.HasUnmanagedTypeConstraint,
                _ => type.TypeKind == TypeKind.Interface || CanHoldFields(type),
            };

        private static bool DerivesFromComponent(ITypeSymbol type)
        {
            for (ITypeSymbol? current = type; current != null; current = current.BaseType)
            {
                if (current is { Name: "Component", ContainingNamespace: { Name: "UnityEngine", ContainingNamespace.IsGlobalNamespace: true } })
                {
                    return true;
                }
            }

            return false;
        }
    }
}
