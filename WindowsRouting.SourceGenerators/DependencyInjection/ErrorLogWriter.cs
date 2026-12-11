using Microsoft.CodeAnalysis;
using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.DependencyInjection;

/// <summary>
/// Collects view model factory diagnostics as equatable <see cref="DiagnosticInfo"/>
/// </summary>
internal class ErrorLogWriter
{
    private readonly List<DiagnosticInfo> _diagnostics;

    public ErrorLogWriter(List<DiagnosticInfo> diagnostics) => _diagnostics = diagnostics;

    private void Report(DiagnosticDescriptor descriptor, ISymbol location, params object?[] args) =>
        _diagnostics.Add(DiagnosticInfo.Create(descriptor, LocationInfo.From(location.GetLocation()), args));

    public void FatalFactoryGenerationError(ITypeSymbol factory, Exception e) =>
        Report(Descriptors.FactoryGenerationFailed, factory, factory, $"{e.GetType()}: {e.Message}");

    public void FactoryIsNotPartial(ITypeSymbol factory) =>
        Report(Descriptors.FactoryNotPartial, factory, factory);

    public void FactoryIsGenericType(ITypeSymbol factory) =>
        Report(Descriptors.FactoryGeneric, factory, factory);

    public void DuplicateViewModel(ITypeSymbol factory, ITypeSymbol viewModel) =>
        Report(Descriptors.DuplicateViewModel, factory, factory, viewModel);

    public void ViewModelNotReferenceType(ITypeSymbol factory, ITypeSymbol viewModel) =>
        Report(Descriptors.ViewModelNotReferenceType, factory, factory, viewModel);

    public void ViewModelIsAbstract(ITypeSymbol factory, ITypeSymbol viewModel) =>
        Report(Descriptors.ViewModelAbstract, factory, factory, viewModel);

    public void MultipleConstructorsDefined(ITypeSymbol factory, ITypeSymbol viewModel) =>
        Report(Descriptors.MultipleConstructors, viewModel, viewModel, factory);

    public void IncorrectLoaderSignature(IMethodSymbol method) =>
        Report(Descriptors.IncorrectLoaderSignature, method, method);
}
