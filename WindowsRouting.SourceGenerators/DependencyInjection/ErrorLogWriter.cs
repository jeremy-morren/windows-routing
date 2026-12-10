using Microsoft.CodeAnalysis;
using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Symbols;

namespace WindowsRouting.SourceGenerators.DependencyInjection;

/// <summary>
/// Collects view model factory diagnostics as equatable <see cref="DiagnosticInfo"/>
/// </summary>
internal class ErrorLogWriter
{
    private readonly List<DiagnosticInfo> _diagnostics;

    public ErrorLogWriter(List<DiagnosticInfo> diagnostics) => _diagnostics = diagnostics;

    private void Report(DiagnosticDescriptor descriptor, Location location, params object?[] args) =>
        _diagnostics.Add(DiagnosticInfo.Create(descriptor, LocationInfo.From(location), args));

    public void FatalFactoryGenerationError(IType factory, Exception e) =>
        Report(Descriptors.FactoryGenerationFailed, factory.Location, factory, $"{e.GetType()}: {e.Message}");

    public void FactoryIsNotPartial(IType factory) =>
        Report(Descriptors.FactoryNotPartial, factory.Location, factory);

    public void FactoryIsGenericType(IType factory) =>
        Report(Descriptors.FactoryGeneric, factory.Location, factory);

    public void DuplicateViewModel(IType factory, IType viewModel) =>
        Report(Descriptors.DuplicateViewModel, factory.Location, factory, viewModel);

    public void ViewModelNotReferenceType(IType factory, IType viewModel) =>
        Report(Descriptors.ViewModelNotReferenceType, factory.Location, factory, viewModel);

    public void ViewModelIsAbstract(IType factory, IType viewModel) =>
        Report(Descriptors.ViewModelAbstract, factory.Location, factory, viewModel);

    public void MultipleConstructorsDefined(IType factory, IType viewModel) =>
        Report(Descriptors.MultipleConstructors, viewModel.Location, viewModel, factory);

    public void StateNotReferenceType(IType viewModel, IParameter parameter) =>
        Report(Descriptors.SharedStateNotReferenceType, parameter.Location, parameter.Type, viewModel);

    public void StateIsAbstractType(IType viewModel, IParameter parameter) =>
        Report(Descriptors.SharedStateAbstract, parameter.Location, parameter.Type, viewModel);

    public void StateHasNoParameterlessConstructor(IType viewModel, IParameter parameter) =>
        Report(Descriptors.SharedStateNoParameterlessConstructor, parameter.Location, parameter.Type, viewModel);

    public void IncorrectLoaderSignature(IMethod method) =>
        Report(Descriptors.IncorrectLoaderSignature, method.Location, method);
}
