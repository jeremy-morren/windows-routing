using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// Declares a route that creates the containing view model
/// </summary>
/// <remarks>
/// Applies to a constructor, or to a static method that returns the containing type (or a <see cref="Task{TResult}"/> of it).
/// The project's <see cref="WindowsRoutingContextAttribute"/> class registers every route declared in the project.
/// <para>
/// Each member parameter is bound from one of: a route segment of the same name (<c>{name}</c>, or <c>{name?}</c>
/// for an optional last segment), <see cref="FromLoaderQueryAttribute"/>, <see cref="FromServicesAttribute"/>,
/// <see cref="FromParametersAttribute"/>, or a <see cref="CancellationToken"/>.
/// </para>
/// <para>
/// Routes that could match the same path are a compile-time error. A literal segment never collides with a parameter,
/// and parameters of different types (e.g. <c>int</c> and <c>string</c>) at the same position do not collide either:
/// at runtime the most specific route wins (literal, then typed parameter, then string parameter).
/// </para>
/// </remarks>
[PublicAPI, MeansImplicitUse(ImplicitUseTargetFlags.Itself)]
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor, AllowMultiple = true, Inherited = false)]
public sealed class LoaderRouteAttribute : Attribute
{
    /// <summary>
    /// The route template, e.g. <c>Colours/{id?}</c>
    /// </summary>
    [RouteTemplate]
    public string Route { get; }

    /// <summary>
    /// Declares a route that creates the containing view model
    /// </summary>
    /// <param name="route">The route template, e.g. <c>Colours/{id?}</c></param>
    public LoaderRouteAttribute([RouteTemplate] string route)
    {
        Route = route;
    }
}
