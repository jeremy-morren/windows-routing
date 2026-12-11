using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;

// Pipeline models: every type here has value equality and holds no symbols, syntax or compilations,
// so unchanged inputs are cached between compilations (i.e. keystrokes).

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// The routes declared by one constructor or static method (one per attribute)
/// </summary>
internal sealed record RouteMemberResult(
    LocationInfo? Location,
    EquatableArray<RouteEntry> Routes,
    EquatableArray<DiagnosticInfo> Diagnostics);

/// <summary>
/// A route, and where it is declared (for ordering, and reporting duplicates)
/// </summary>
internal sealed record RouteEntry(RouteModel Route, LocationInfo? Location);

/// <summary>
/// A class marked with <c>[WindowsRoutingContext]</c>
/// </summary>
internal sealed record ContextResult(
    string DisplayName,
    LocationInfo? Location,
    ContextModel? Model,
    EquatableArray<DiagnosticInfo> Diagnostics);

internal sealed record ContextModel(string? Namespace, string Name, string FullName);

/// <summary>
/// A project's routes and contexts, combined and checked
/// </summary>
/// <param name="Context">The context's own file, or null without a (single, valid) context</param>
/// <param name="Types">A file per view model type with routes, ordered by type name</param>
/// <param name="Diagnostics">The diagnostics for the whole project</param>
internal sealed record RoutingModel(
    RoutingContextSourceModel? Context,
    EquatableArray<RouteTypeSourceModel> Types,
    EquatableArray<DiagnosticInfo> Diagnostics);

/// <summary>
/// The context's own file, which implements <c>IWindowsRoutingContext</c> by calling each type's route method.
/// Knows of each type only its method, and whether it creates a single route (so the file is rewritten when a type
/// goes from one route to several), not the routes themselves.
/// Holds only the method names, so it is rewritten when a view model type gains or loses its routes,
/// not when a route changes.
/// </summary>
internal sealed record RoutingContextSourceModel(ContextModel Context, ContextMemberNames Members, EquatableArray<RouteTypeReference> Types);

/// <summary>
/// A view model type's route method, as the context calls it
/// </summary>
/// <param name="Method">The context method that creates the type's routes</param>
/// <param name="Single">
/// Whether the type has a single route (the usual case): its method then returns the route, not an array
/// </param>
internal sealed record RouteTypeReference(string Method, bool Single);

/// <summary>
/// The names of the members the generator adds to the context class itself
/// </summary>
/// <param name="Routes">The field holding every route</param>
/// <param name="CreateRoutes">The method that creates them</param>
/// <param name="RouteCount">The constant holding their number</param>
internal sealed record ContextMemberNames(string Routes, string CreateRoutes, string RouteCount)
{
    /// <summary>
    /// The member names for a context: a member cannot have its class's name, so a context named e.g. <c>Routes</c>
    /// gets a field named <c>Routes_</c>
    /// </summary>
    public static ContextMemberNames For(ContextModel context)
    {
        string Name(string name) => name == context.Name ? $"{name}_" : name;
        return new ContextMemberNames(Name("Routes"), Name("CreateRoutes"), Name("RouteCount"));
    }

    public IEnumerable<string> All => [Routes, CreateRoutes, RouteCount];
}

/// <summary>
/// The routes of one view model type, written to their own file as a method on the context: editing a route
/// rewrites only that type's file. Holds no locations, so edits that only move declarations (e.g. typing in a
/// method body above a route) leave it unchanged.
/// </summary>
/// <param name="Context">The routing context the method is declared on</param>
/// <param name="ViewModelType">The fully qualified view model type</param>
/// <param name="Method">The context method that creates the routes</param>
/// <param name="HintName">The generated file name</param>
/// <param name="Routes">The routes, in declaration order</param>
internal sealed record RouteTypeSourceModel(
    ContextModel Context,
    string ViewModelType,
    string Method,
    string HintName,
    EquatableArray<RouteModel> Routes)
{
    /// <summary>
    /// Whether the type has a single route: its method then returns the route, not an array
    /// </summary>
    public bool Single => Routes.Count == 1;
}

/// <param name="MethodName">The static method's name, or null for a constructor</param>
/// <param name="MemberIsPublic">Whether the member is public: reflection finds it with <c>BindingFlags.Public</c>, otherwise <c>NonPublic</c></param>
internal sealed record RouteModel(
    string Template,
    string MemberDisplay,
    string ViewModelType,
    RouteMemberKind Kind,
    string? MethodName,
    bool MemberIsPublic,
    EquatableArray<string> MemberParameterTypes,
    EquatableArray<string> ArgumentTypes,
    EquatableArray<SegmentModel> Segments,
    EquatableArray<ArgumentModel> Arguments,
    EquatableArray<string> ObsoleteDiagnosticIds)
{
    /// <summary>
    /// Keys identifying the paths the route matches: two routes sharing a key collide.
    /// A route whose last segment is optional matches with and without it, so has two keys.
    /// </summary>
    public IEnumerable<string> GetMatchKeys()
    {
        yield return GetMatchKey(Segments.Count);
        if (Segments.Count > 0 && Segments[Segments.Count - 1].Optional)
            yield return GetMatchKey(Segments.Count - 1);
    }

    private string GetMatchKey(int length) =>
        string.Join("/", Segments.Take(length).Select(s => s.MatchKey));
}

internal enum RouteMemberKind
{
    Constructor,
    Method,
    AsyncMethod,
}

internal enum SegmentKind
{
    Literal,

    /// <summary>
    /// A parameter bound to a string, which needs no parsing
    /// </summary>
    String,

    /// <summary>
    /// A parameter parsed with <c>T.TryParse(ReadOnlySpan&lt;char&gt;, ...)</c>
    /// </summary>
    Primitive,

    /// <summary>
    /// A parameter parsed with <c>ISpanParsable&lt;T&gt;</c> or <c>IParsable&lt;T&gt;</c>, using the invariant culture
    /// </summary>
    Parsable,
}

/// <param name="Value">The literal text, or the parameter name</param>
/// <param name="Kind">The segment kind</param>
/// <param name="ParseType">The type parsed from the segment (the underlying type, for nullable value types)</param>
/// <param name="Optional">Whether the segment is an optional parameter (always the last)</param>
/// <param name="Constraints">The explicit constraints, e.g. <c>{id:min(1)}</c></param>
/// <param name="SpanParsable">
/// For <see cref="SegmentKind.Parsable"/>, whether the type implements <c>ISpanParsable&lt;T&gt;</c>, so is parsed
/// from the segment's span rather than a string
/// </param>
internal sealed record SegmentModel(
    string Value,
    SegmentKind Kind,
    string? ParseType,
    bool Optional,
    EquatableArray<ConstraintModel> Constraints,
    bool SpanParsable)
{
    /// <summary>
    /// Whether the segment is a parameter with a constraint, explicit or inferred from its type
    /// </summary>
    public bool IsConstrained => Kind is SegmentKind.Primitive or SegmentKind.Parsable || Constraints.Count > 0;

    /// <summary>
    /// Literals match case-insensitively. Parameters match by the checks made on them: the parameter type, then the
    /// constraints. So <c>{id}</c> as an <c>int</c> and <c>{name}</c> as a <c>string</c> differ, and <c>{id:int}</c>
    /// as a <c>string</c> is the same as <c>{id}</c> as an <c>int</c>.
    /// </summary>
    public string MatchKey
    {
        get
        {
            if (Kind == SegmentKind.Literal)
                return $"L:{Value.ToUpperInvariant()}";

            var checks = new SortedSet<string>(StringComparer.Ordinal);
            if (ParseType != null)
                checks.Add(ParseType);
            foreach (var c in Constraints)
                checks.Add(c.MatchKey);
            return checks.Count == 0 ? "P:string" : $"P:{string.Join("&", checks)}";
        }
    }
}

/// <param name="Name">The constraint name, in lower case</param>
/// <param name="Method">The <c>WindowsRouting.RouteConstraints</c> method that checks it</param>
/// <param name="Type">For a type constraint, the type it requires</param>
/// <param name="Arguments">The normalized arguments</param>
internal sealed record ConstraintModel(string Name, string Method, string? Type, EquatableArray<string> Arguments)
{
    /// <summary>
    /// A type constraint is keyed by its type, so <c>{id:int}</c> on a <c>string</c> matches <c>{id}</c> on an <c>int</c>
    /// </summary>
    public string MatchKey => Type ?? (Arguments.Count == 0 ? Name : $"{Name}({string.Join(",", Arguments)})");
}

internal enum ArgumentKind
{
    CancellationToken,

    /// <summary>
    /// A required service: <c>GetRequiredService</c>
    /// </summary>
    Service,

    /// <summary>
    /// A nullable reference type service: <c>GetService</c>, null if not registered
    /// </summary>
    OptionalService,
    Parameter,
    Query,
    Segment,
}

/// <param name="Kind">Where the argument comes from</param>
/// <param name="Type">The member parameter type</param>
/// <param name="Name">The parameter name, or the query string key</param>
/// <param name="SegmentIndex">The route segment, for <see cref="ArgumentKind.Segment"/></param>
internal sealed record ArgumentModel(ArgumentKind Kind, string Type, string Name, int SegmentIndex = -1);
