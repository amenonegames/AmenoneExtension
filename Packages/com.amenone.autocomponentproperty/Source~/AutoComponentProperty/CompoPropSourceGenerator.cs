using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Amenone.AutoComponentProperty
{
    [Generator(LanguageNames.CSharp)]
    public sealed class CompoPropSourceGenerator : IIncrementalGenerator
    {
        public const string FieldsStep = "Fields";
        public const string TypesStep = "Types";

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            context.RegisterPostInitializationOutput(static output =>
                output.AddSource(AttributeSource.HintName, SourceText.From(AttributeSource.Text, Encoding.UTF8)));

            // Field reads keep source locations only for diagnostics, so moving a valid field leaves every step cached.
            // Null reads are dropped inside the grouping: with Roslyn 4.3, a Where right after ForAttributeWithMetadataName
            // throws while recording steps when one file gains targets and another file has some.
            var types = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    AttributeSource.AttributeMetadataName,
                    static (node, _) => node is VariableDeclaratorSyntax,
                    static (attributeContext, cancellationToken) => FieldReader.Read(attributeContext, cancellationToken))
                .WithTrackingName(FieldsStep)
                .Collect()
                .SelectMany(static (reads, _) => TypeOutputs.Group(reads))
                .WithTrackingName(TypesStep);
            context.RegisterSourceOutput(types, static (output, type) => CompoPropEmitter.Emit(output, type));
        }
    }
}
