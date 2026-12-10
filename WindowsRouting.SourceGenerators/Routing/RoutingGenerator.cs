using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// Implements <c>IWindowsRoutingContext</c> on the project's <c>[WindowsRoutingContext]</c> class,
/// with every <c>[LoaderRoute]</c> in the project
/// </summary>
/// <remarks>
/// Built for IDE responsiveness:
/// <list type="bullet">
/// <item><c>ForAttributeWithMetadataName</c> finds candidates from syntax alone, without binding every type on each keystroke</item>
/// <item>Transforms read symbols once and return equatable models (no symbols, syntax or locations), so unchanged members are cached</item>
/// <item>The combine step only re-runs when a model changes, and works on models alone</item>
/// <item>Generated source comes from a location-free model, so it is only rewritten when a route itself changes</item>
/// </list>
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class RoutingGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var routes = context.SyntaxProvider.ForAttributeWithMetadataName(
                KnownNames.LoaderRouteAttribute,
                static (node, _) => node is MethodDeclarationSyntax or ConstructorDeclarationSyntax,
                static (ctx, ct) => RouteModelBuilder.Build((IMethodSymbol)ctx.TargetSymbol, ctx.Attributes, ct))
            .WithTrackingName(TrackingNames.Routes);

        var contexts = context.SyntaxProvider.ForAttributeWithMetadataName(
                KnownNames.WindowsRoutingContextAttribute,
                static (node, _) => node is TypeDeclarationSyntax,
                static (ctx, _) => ContextModelBuilder.Build((INamedTypeSymbol)ctx.TargetSymbol, (TypeDeclarationSyntax)ctx.TargetNode))
            .WithTrackingName(TrackingNames.Contexts);

        var model = routes.Collect()
            .Combine(contexts.Collect())
            .Select(static (x, _) => RoutingModelBuilder.Build(x.Left, x.Right))
            .WithTrackingName(TrackingNames.RoutingModel);

        //Source and diagnostics are separate outputs: diagnostics carry locations, which change on most edits,
        //while the source model does not, so the source is only rewritten when a route actually changes
        var source = model
            .Select(static (m, _) => m.Source)
            .WithTrackingName(TrackingNames.RoutingSource);
        var diagnostics = model
            .Select(static (m, _) => m.Diagnostics)
            .WithTrackingName(TrackingNames.RoutingDiagnostics);

        context.RegisterSourceOutput(diagnostics, static (spc, diagnostics) =>
        {
            foreach (var d in diagnostics)
                spc.ReportDiagnostic(d.ToDiagnostic());
        });

        context.RegisterSourceOutput(source, static (spc, source) =>
        {
            if (source == null)
                return;

            try
            {
                spc.AddSource(RoutingContextWriter.HintName(source.Context), RoutingContextWriter.Write(source.Context, source.Routes));
            }
            catch (Exception e)
            {
                spc.ReportDiagnostic(Diagnostic.Create(Descriptors.RoutingGenerationFailed, Location.None, $"{e.GetType()}: {e.Message}"));
            }
        });
    }
}
