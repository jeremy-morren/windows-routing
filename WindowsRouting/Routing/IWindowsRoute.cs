using System.Reflection;
using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// A route that creates a view model
/// </summary>
[PublicAPI]
public interface IWindowsRoute
{
    /// <summary>
    /// The view model type the route creates
    /// </summary>
    Type ViewModelType { get; }

    /// <summary>
    /// The route template (from <see cref="LoaderRouteAttribute"/>)
    /// </summary>
    string Template { get; }

    /// <summary>
    /// The constructor or static method that creates the view model
    /// </summary>
    MethodBase Member { get; }

    /// <summary>
    /// The types of the <see cref="FromParametersAttribute"/> parameters, in declaration order
    /// </summary>
    IReadOnlyList<Type> ParameterTypes { get; }

    /// <summary>
    /// The kind of each template segment, used to rank routes that match the same path
    /// </summary>
    IReadOnlyList<RouteSegmentKind> Segments { get; }

    /// <summary>
    /// Checks if the route matches a path
    /// </summary>
    /// <param name="segments">The path, split by <c>/</c> and URL-decoded</param>
    bool Matches(RouteSegments segments);

    /// <summary>
    /// Creates the view model for a matched path
    /// </summary>
    Task<object> CreateViewModel(RouteInvocation invocation);
}
