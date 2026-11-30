using Microsoft.CodeAnalysis;

namespace Amenone.AutoComponentProperty
{
    internal static class CompoPropDiagnostics
    {
        private const string Category = "AutoComponentProperty";

        public static readonly DiagnosticDescriptor TypeNotPartial = Error(
            "ACP001",
            "Types containing [CompoProp] fields must be partial",
            "No properties are generated for the [CompoProp] fields inside '{0}': add the 'partial' modifier to '{0}'");

        public static readonly DiagnosticDescriptor TypeNotComponent = Error(
            "ACP002",
            "[CompoProp] fields must belong to a class that derives from UnityEngine.Component",
            "No properties are generated for '{0}': it does not derive from UnityEngine.Component, so it cannot call GetComponent. Move the [CompoProp] fields to a class that derives from MonoBehaviour or another Component.");

        public static readonly DiagnosticDescriptor FieldNotAssignable = Error(
            "ACP003",
            "[CompoProp] fields must be assignable instance fields",
            "No property is generated for '{0}': the field is {1}. Remove the '{1}' modifier.");

        public static readonly DiagnosticDescriptor UnsupportedFieldType = Error(
            "ACP004",
            "[CompoProp] fields must hold a component or an interface",
            "No property is generated for '{0}': its type '{1}' is not a class deriving from UnityEngine.Component, an interface, a type parameter without a struct or unmanaged constraint, or a one-dimensional array of one of these. Change the field type.");

        public static readonly DiagnosticDescriptor ArrayNeedsSingleSource = Error(
            "ACP005",
            "Array [CompoProp] fields need exactly one GetFrom value",
            "No property is generated for '{0}': '{1}' is not exactly one of GetFrom.This, GetFrom.Children or GetFrom.Parent. Pass one of them alone.");

        public static readonly DiagnosticDescriptor NoPropertyName = Error(
            "ACP006",
            "The [CompoProp] field name gives no property name",
            "No property is generated for '{0}': removing its leading underscores does not leave a valid name. Rename the field so that a letter follows the underscores.");

        public static readonly DiagnosticDescriptor PropertyNameEqualsField = Error(
            "ACP007",
            "The generated property would have the same name as the [CompoProp] field",
            "No property is generated for '{0}': the property would have the same name as the field. Start the field name with '_' or a lowercase letter, for example '{1}'.");

        public static readonly DiagnosticDescriptor PropertyNameConflict = Error(
            "ACP008",
            "The generated property would conflict with an existing member",
            "No property is generated for '{0}': the property '{1}' would conflict with '{2}'. Rename the field or the member.");

        public static readonly DiagnosticDescriptor PropertyNameShared = Error(
            "ACP009",
            "Several [CompoProp] fields would generate the same property",
            "No property is generated for '{0}': the field '{2}' would also generate the property '{1}'. Rename one of the fields.");

        private static DiagnosticDescriptor Error(string id, string title, string message) =>
            new DiagnosticDescriptor(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
    }
}
