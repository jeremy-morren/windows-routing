using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// A view model created by <see cref="WindowsRouter"/>
/// </summary>
/// <param name="ViewModel">The view model</param>
/// <param name="Path">The path that was routed</param>
/// <param name="Route">The route that matched the path</param>
/// <param name="Elapsed">Time taken to create the view model</param>
[PublicAPI]
public sealed record RoutedViewModel(object ViewModel, string Path, IWindowsRoute Route, TimeSpan Elapsed);
