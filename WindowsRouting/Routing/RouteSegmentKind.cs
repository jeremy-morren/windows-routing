namespace WindowsRouting;

/// <summary>
/// The kind of a route template segment
/// </summary>
/// <remarks>
/// Values are ordered by precedence: when several routes match a path, the route with the
/// more specific segment at the first position where they differ is chosen.
/// </remarks>
public enum RouteSegmentKind
{
    /// <summary>
    /// A literal segment, e.g. <c>Colours</c>
    /// </summary>
    Literal = 0,

    /// <summary>
    /// A parameter that must parse as its type, e.g. <c>{id}</c> bound to an <c>int</c>
    /// </summary>
    TypedParameter = 1,

    /// <summary>
    /// A parameter that accepts any value, e.g. <c>{name}</c> bound to a <c>string</c>
    /// </summary>
    StringParameter = 2,
}
