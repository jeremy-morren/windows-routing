using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;

// Pipeline models: value equality, and no symbols, syntax or compilations,
// so an unchanged factory is cached between compilations (i.e. keystrokes).

namespace WindowsRouting.SourceGenerators.DependencyInjection.Models;

internal sealed record FactoryResult(FactoryModel? Model, EquatableArray<DiagnosticInfo> Diagnostics)
{
    public static readonly FactoryResult None = new(null, EquatableArray<DiagnosticInfo>.Empty);
}

/// <param name="HintName">The generated file name</param>
/// <param name="Namespace">The factory namespace, or null for the global namespace</param>
/// <param name="TypeNames">The factory name, preceded by the names of its containing types (outermost first)</param>
/// <param name="Services">Types injected via the factory constructor</param>
/// <param name="SharedState">Types held as fields, shared between view models</param>
/// <param name="Methods">The view model factory methods</param>
internal sealed record FactoryModel(
    string HintName,
    string? Namespace,
    EquatableArray<string> TypeNames,
    EquatableArray<string> Services,
    EquatableArray<string> SharedState,
    EquatableArray<FactoryMethodModel> Methods);

/// <param name="LoaderMethod">The static <c>Load*</c> method to call; null to call the constructor</param>
/// <param name="ViewModelType">The fully qualified view model type</param>
/// <param name="ViewModelName">The view model type name</param>
/// <param name="Parameters">The factory method parameter declarations</param>
/// <param name="Arguments">The arguments passed to the constructor or loader method</param>
internal sealed record FactoryMethodModel(
    string? LoaderMethod,
    string ViewModelType,
    string ViewModelName,
    EquatableArray<string> Parameters,
    EquatableArray<string> Arguments);
