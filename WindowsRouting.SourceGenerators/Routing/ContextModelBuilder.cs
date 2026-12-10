using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// Reads a class marked with <c>[WindowsRoutingContext]</c>. Runs in the pipeline transform.
/// </summary>
internal static class ContextModelBuilder
{
    public static ContextResult Build(INamedTypeSymbol symbol, TypeDeclarationSyntax syntax)
    {
        var display = symbol.ToDisplayString();
        var location = LocationInfo.From(syntax.Identifier.GetLocation());
        var diagnostics = new List<DiagnosticInfo>();

        if (symbol.TypeKind != TypeKind.Class
            || symbol.IsRecord
            || symbol.IsStatic
            || symbol.IsGenericType
            || symbol.ContainingType != null)
        {
            diagnostics.Add(DiagnosticInfo.Create(Descriptors.ContextInvalid, location, display));
        }
        else if (!syntax.IsPartial())
        {
            diagnostics.Add(DiagnosticInfo.Create(Descriptors.ContextNotPartial, location, display));
        }

        var model = diagnostics.Count == 0
            ? new ContextModel(
                symbol.ContainingNamespace.IsGlobalNamespace ? null : symbol.ContainingNamespace.ToDisplayString(),
                symbol.Name,
                display)
            : null;
        return new ContextResult(display, location, model, diagnostics.ToEquatableArray());
    }
}
