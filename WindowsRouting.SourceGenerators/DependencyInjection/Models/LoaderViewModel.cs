using Microsoft.CodeAnalysis;

namespace WindowsRouting.SourceGenerators.DependencyInjection.Models;

internal class LoaderViewModel : ViewModel
{
    /// <summary>
    /// A static method to load the view model. Returns Task[ViewModel], name is Load/LoadAsync.
    /// </summary>
    public required IMethodSymbol Method { get; init; }
}
