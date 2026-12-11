using Microsoft.CodeAnalysis;

namespace WindowsRouting.SourceGenerators.Diagnostics;

/// <summary>
/// Every diagnostic the generators report. New IDs must also be added to AnalyzerReleases.Unshipped.md.
/// </summary>
internal static class Descriptors
{
    private const string GeneratorCategory = "WindowsRouting.Generator";
    private const string FactoryCategory = "WindowsRouting.Factory";
    private const string RoutingCategory = "WindowsRouting.Routing";

    #region Generator (WR0xxx)

    public static readonly DiagnosticDescriptor FactoryGenerationFailed = new(
        "WR0001", "Unexpected error generating view model factory",
        "An unexpected error occurred generating view model factory '{0}': {1}",
        GeneratorCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RoutingGenerationFailed = new(
        "WR0002", "Unexpected error generating routes",
        "An unexpected error occurred generating routes: {0}",
        GeneratorCategory, DiagnosticSeverity.Error, true);

    #endregion

    #region Factory (WR1xxx)

    public static readonly DiagnosticDescriptor FactoryNotPartial = new(
        "WR1001", "View model factory must be partial",
        "View model factory '{0}' must be declared as partial to enable source generation",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor FactoryGeneric = new(
        "WR1002", "View model factory cannot be generic",
        "View model factory '{0}' cannot be a generic type",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor DuplicateViewModel = new(
        "WR1003", "Duplicate view model type",
        "View model factory '{0}' has duplicate view model type '{1}'",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor ViewModelNotReferenceType = new(
        "WR1004", "View model must be a reference type",
        "View model factory '{0}': view model '{1}' must be a reference type",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor ViewModelAbstract = new(
        "WR1005", "View model cannot be abstract",
        "View model factory '{0}': view model '{1}' cannot be abstract",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor MultipleConstructors = new(
        "WR1006", "Multiple constructors defined on view model",
        "View model '{0}' from factory '{1}' has multiple public constructors",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor SharedStateNotReferenceType = new(
        "WR1007", "Shared state must be a reference type",
        "Shared state '{0}' on view model '{1}' must be a reference type",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor SharedStateAbstract = new(
        "WR1008", "Shared state cannot be abstract",
        "Shared state '{0}' on view model '{1}' cannot be an abstract type",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor SharedStateNoParameterlessConstructor = new(
        "WR1009", "Shared state must have a parameterless constructor",
        "Shared state '{0}' on view model '{1}' has no parameterless constructor",
        FactoryCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor IncorrectLoaderSignature = new(
        "WR1010", "Incorrect loader method signature",
        "Loader '{0}' must return Task<T> where T is the view model type",
        FactoryCategory, DiagnosticSeverity.Error, true);

    #endregion

    #region Routing context (WR2xxx)

    public static readonly DiagnosticDescriptor ContextNotPartial = new(
        "WR2001", "Routing context must be partial",
        "Routing context '{0}' must be declared as partial to enable source generation",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor ContextInvalid = new(
        "WR2002", "Routing context must be a non-generic, top-level class",
        "Routing context '{0}' must be a non-static, non-generic, top-level class (not a record)",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor MultipleContexts = new(
        "WR2003", "Multiple routing contexts in one project",
        "Routing context '{0}' is one of several in this project ({1}); a project may have only one [WindowsRoutingContext] class",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RoutesWithoutContext = new(
        "WR2004", "Routes declared without a routing context",
        "This project declares routes, but no [WindowsRoutingContext] class to register them, so they cannot be used",
        RoutingCategory, DiagnosticSeverity.Warning, true);

    #endregion

    #region Routes (WR3xxx)

    public static readonly DiagnosticDescriptor InvalidRouteMember = new(
        "WR3001", "Route must be declared on a constructor or static method",
        "Route member '{0}' must be a constructor or a static method",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor IncorrectRouteReturnType = new(
        "WR3002", "Incorrect route method signature",
        "Route method '{0}' must return T or Task<T>, where T is the containing view model type",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RouteMemberNotAccessible = new(
        "WR3003", "Route member must be accessible",
        "Route member '{0}' and its containing types must be public or internal",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RouteMemberGeneric = new(
        "WR3004", "Route member cannot be generic",
        "Route member '{0}' cannot be a generic method, or be declared in a generic type",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RouteViewModelAbstract = new(
        "WR3005", "Route constructor cannot be on an abstract type",
        "Route constructor '{0}' is declared on an abstract type",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor UnsupportedRouteParameter = new(
        "WR3006", "Unsupported route parameter",
        "Parameter '{0}' cannot be a ref, out or in parameter",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor DuplicateRouteParameter = new(
        "WR3007", "Duplicate route parameter",
        "Parameter '{0}' is defined multiple times in route '{1}'",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor OptionalRouteParameterNotLast = new(
        "WR3008", "Optional parameter is not last segment",
        "Optional parameter '{0}' must be the last segment of route '{1}'",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor UnknownRouteParameterType = new(
        "WR3009", "Unsupported route parameter type",
        "Route parameter '{0}' has type '{1}', which is not string, a primitive, or IParsable<T>",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor OptionalRouteParameterNotNullable = new(
        "WR3010", "Optional route parameter must be nullable",
        "Route parameter '{0}' is optional, so its type must be nullable",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RequiredRouteParameterNullable = new(
        "WR3011", "Required route parameter cannot be nullable",
        "Route parameter '{0}' is required, so its type cannot be nullable",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RouteParameterNotProvided = new(
        "WR3012", "Parameter not provided by route",
        "Parameter '{0}' is not provided by route '{1}': it is not a route segment, and has no [FromServices], [FromParameters] or [FromLoaderQuery] attribute",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RouteSegmentNotOnMember = new(
        "WR3013", "Route segment parameter not found on member",
        "Route segment '{0}' of route '{1}' has no matching parameter on '{2}'",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor QueryParameterNotString = new(
        "WR3014", "Query parameter must be a string",
        "Parameter '{0}' is loaded from the query string, so its type must be string",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor DuplicateArgumentType = new(
        "WR3015", "Duplicate [FromParameters] type",
        "Parameter '{0}' has the same type '{1}' as another [FromParameters] parameter; arguments are matched by type, so each must differ",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor TooManyArguments = new(
        "WR3016", "Too many [FromParameters] parameters",
        "Route member '{0}' has {1} [FromParameters] parameters; at most 8 are supported",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor DuplicateRoute = new(
        "WR3017", "Duplicate route",
        "Route '{0}' on '{1}' matches the same paths as route '{2}' on '{3}'",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor InvalidRouteSegment = new(
        "WR3018", "Invalid route segment",
        "Segment '{0}' of route '{1}' is not a valid parameter: use {{name}}, {{name:constraint}}, or {{name?}} for an optional last segment",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor UnknownRouteConstraint = new(
        "WR3019", "Unknown route constraint",
        "Parameter '{0}' of route '{1}' has unknown constraint '{2}': the constraints are {3}",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor InvalidRouteConstraintArguments = new(
        "WR3020", "Invalid route constraint arguments",
        "Constraint '{0}' on parameter '{1}' of route '{2}' is invalid: {3}",
        RoutingCategory, DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor RouteConstraintTypeMismatch = new(
        "WR3021", "Route constraint does not match parameter type",
        "Constraint '{0}' on parameter '{1}' of route '{2}' can never match a parameter of type '{3}': remove the constraint, or change the parameter type",
        RoutingCategory, DiagnosticSeverity.Error, true);

    #endregion
}
