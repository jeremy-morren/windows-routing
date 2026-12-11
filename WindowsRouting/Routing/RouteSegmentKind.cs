namespace WindowsRouting;

/// <summary>
/// The kind of a route template segment
/// </summary>
/// <remarks>
/// Values are ordered by precedence, as ASP.NET Core's route precedence orders segments: when several routes match
/// a path, the route with the more specific segment at the first position where they differ is chosen
/// (see <see cref="WindowsRouter"/>).
/// </remarks>
public enum RouteSegmentKind
{
    /// <summary>
    /// A literal segment, e.g. <c>Colours</c>
    /// </summary>
    Literal = 0,

    /// <summary>
    /// A parameter with a constraint: explicit, e.g. <c>{name:alpha}</c>, or inferred from a parameter type
    /// other than <c>string</c>, e.g. <c>{id}</c> bound to an <c>int</c>
    /// </summary>
    ConstrainedParameter = 1,

    /// <summary>
    /// A parameter that accepts any value: <c>{name}</c> bound to a <c>string</c>, with no constraint
    /// </summary>
    Parameter = 2,
}
