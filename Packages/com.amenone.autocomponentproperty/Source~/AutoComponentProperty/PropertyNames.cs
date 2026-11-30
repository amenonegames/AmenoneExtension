using Microsoft.CodeAnalysis.CSharp;

namespace Amenone.AutoComponentProperty
{
    internal static class PropertyNames
    {
        public static string? From(string fieldName)
        {
            var withoutUnderscores = fieldName.TrimStart('_');
            if (withoutUnderscores.Length == 0)
            {
                return null;
            }

            var name = char.ToUpperInvariant(withoutUnderscores[0]) + withoutUnderscores.Substring(1);
            return SyntaxFacts.IsValidIdentifier(name) ? name : null;
        }

        public static string SuggestedFieldName(string propertyName) =>
            "_" + char.ToLowerInvariant(propertyName[0]) + propertyName.Substring(1);
    }
}
