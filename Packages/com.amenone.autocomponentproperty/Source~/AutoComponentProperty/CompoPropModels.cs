using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Amenone.AutoComponentProperty
{
    internal sealed record FieldRead(string HintName, TypeShell? Shell, PropertySpec? Property, EquatableArray<DiagnosticSpec> Diagnostics);

    internal sealed record TypeOutput(string HintName, TypeShell? Shell, EquatableArray<PropertySpec> Properties, EquatableArray<DiagnosticSpec> Diagnostics);

    internal sealed record TypeShell(string? Namespace, EquatableArray<string> Declarations);

    internal sealed record PropertySpec(string Name, string Type, string FieldName, string Lookup);

    internal sealed record SourceSpot(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
    {
        public static SourceSpot Of(SyntaxToken token) =>
            new SourceSpot(token.SyntaxTree!.FilePath, token.Span, token.SyntaxTree.GetLineSpan(token.Span).Span);

        public DiagnosticSpec With(DiagnosticDescriptor descriptor, params string[] arguments) =>
            new DiagnosticSpec(descriptor, this, arguments.ToEquatableArray());
    }

    internal sealed record DiagnosticSpec(DiagnosticDescriptor Descriptor, SourceSpot Spot, EquatableArray<string> Arguments)
    {
        public Diagnostic ToDiagnostic() =>
            Diagnostic.Create(
                Descriptor,
                Location.Create(Spot.FilePath, Spot.Span, Spot.LineSpan),
                Arguments.Cast<object>().ToArray());
    }
}
