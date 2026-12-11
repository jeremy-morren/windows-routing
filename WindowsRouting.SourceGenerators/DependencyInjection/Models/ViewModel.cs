using Microsoft.CodeAnalysis;

namespace WindowsRouting.SourceGenerators.DependencyInjection.Models;

internal abstract class ViewModel
{
    /// <summary>
    /// The view model type
    /// </summary>
    public required ITypeSymbol Type { get; init; }

    /// <summary>
    /// The factory method's parameters (i.e. not services, the factory itself or the cancellation token)
    /// </summary>
    public required IParameterSymbol[] MethodParams { get; init; }
}

internal class ConstructorViewModel : ViewModel
{
    /// <summary>
    /// The constructor to use
    /// </summary>
    public required IMethodSymbol Constructor { get; init; }
}
