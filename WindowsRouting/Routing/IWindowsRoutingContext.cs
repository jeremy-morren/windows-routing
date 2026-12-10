using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// The routes of one project
/// </summary>
/// <remarks>
/// Implemented by the source generator on the project's <see cref="WindowsRoutingContextAttribute"/> class.
/// </remarks>
[PublicAPI]
public interface IWindowsRoutingContext
{
    /// <summary>
    /// The routes declared in the project, one per <see cref="LoaderRouteAttribute"/>
    /// </summary>
    IReadOnlyList<IWindowsRoute> Routes { get; }
}
