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
/// <item>Generated source comes from location-free models, so it is only rewritten when a route itself changes</item>
/// <item>Each view model type's routes are a separate file, so a change to a route only rewrites that type's file</item>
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
        //while the source models do not, so source is only rewritten when a route actually changes.
        //Each view model type is its own output, compared item by item: an edit to one type's routes
        //rewrites that type's file alone, and the context's file only lists the types.
        var contextSource = model
            .Select(static (m, _) => m.Context)
            .WithTrackingName(TrackingNames.RoutingContextSource);
        var typeSource = model
            .SelectMany(static (m, _) => m.Types)
            .WithTrackingName(TrackingNames.RoutingTypeSource);
        var diagnostics = model
            .Select(static (m, _) => m.Diagnostics)
            .WithTrackingName(TrackingNames.RoutingDiagnostics);

        context.RegisterSourceOutput(diagnostics, static (spc, diagnostics) =>
        {
            foreach (var d in diagnostics)
                spc.ReportDiagnostic(d.ToDiagnostic());
        });

        context.RegisterSourceOutput(contextSource, static (spc, source) =>
        {
            if (source != null)
                AddSource(spc, RoutingContextWriter.HintName(source.Context), () => RoutingContextWriter.WriteContext(source));
        });

        context.RegisterSourceOutput(typeSource, static (spc, source) =>
            AddSource(spc, source.HintName, () => RoutingContextWriter.WriteType(source)));
    }

    private static void AddSource(SourceProductionContext context, string hintName, Func<string> write)
    {
        try
        {
            context.AddSource(hintName, write());
        }
        catch (Exception e)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.RoutingGenerationFailed, Location.None, $"{e.GetType()}: {e.Message}"));
        }
    }
}
