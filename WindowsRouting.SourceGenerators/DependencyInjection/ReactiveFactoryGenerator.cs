using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using WindowsRouting.SourceGenerators.DependencyInjection.Models;
using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;
using WindowsRouting.SourceGenerators.Symbols;

namespace WindowsRouting.SourceGenerators.DependencyInjection;

/// <summary>
/// Generates view model factory methods on classes marked with <c>[ReactiveFactory]</c>
/// </summary>
/// <remarks>
/// Each factory is a separate, equatable pipeline output: editing one factory (or anything else)
/// regenerates only the factories whose model changed. The factory model holds no locations.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class ReactiveFactoryGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var factories = context.SyntaxProvider.ForAttributeWithMetadataName(
                KnownNames.ReactiveFactoryAttribute,
                static (node, _) => node is TypeDeclarationSyntax,
                static (ctx, ct) => Build(ctx, ct))
            .WithTrackingName(TrackingNames.Factories);

        //Source and diagnostics are separate outputs: diagnostics carry locations, which change on most edits,
        //while the factory model does not
        var source = factories
            .Select(static (r, _) => r.Model)
            .WithTrackingName(TrackingNames.FactorySource);
        var diagnostics = factories
            .Select(static (r, _) => r.Diagnostics)
            .WithTrackingName(TrackingNames.FactoryDiagnostics);

        context.RegisterSourceOutput(diagnostics, static (spc, diagnostics) =>
        {
            foreach (var d in diagnostics)
                spc.ReportDiagnostic(d.ToDiagnostic());
        });

        context.RegisterSourceOutput(source, static (spc, model) =>
        {
            if (model != null)
                spc.AddSource(model.HintName, FactoryImplementationWriter.GenerateCSharp(model));
        });
    }

    private static FactoryResult Build(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        var symbol = (INamedTypeSymbol)context.TargetSymbol;

        //A partial factory may carry attributes on several declarations: generate once,
        //from the declaration holding the first attribute
        var first = symbol.GetAttributes()
            .Select(a => a.ApplicationSyntaxReference)
            .Where(r => r != null && context.Attributes.Any(a => a.ApplicationSyntaxReference == r))
            .OrderBy(r => r!.SyntaxTree.FilePath, StringComparer.Ordinal)
            .ThenBy(r => r!.Span.Start)
            .FirstOrDefault();
        if (first != null && (first.SyntaxTree != context.TargetNode.SyntaxTree || !context.TargetNode.Span.Contains(first.Span)))
            return FactoryResult.None;

        var factory = new TypeSymbol(symbol, ((TypeDeclarationSyntax)context.TargetNode).IsPartial());
        var diagnostics = new List<DiagnosticInfo>();
        var log = new ErrorLogWriter(diagnostics);
        FactoryModel? model = null;
        try
        {
            if (new FactoryDependencyTreeBuilder(log).Build(factory, out var tree))
                model = FactoryModelBuilder.Create(tree);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.FatalFactoryGenerationError(factory, e);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new FactoryResult(model, diagnostics.ToEquatableArray());
    }
}
