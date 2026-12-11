namespace WindowsRouting.SourceGenerators.Framework;

/// <summary>
/// Metadata names of the types the generators look for
/// </summary>
internal static class KnownNames
{
    public const string Namespace = "WindowsRouting";

    public const string LoaderRouteAttribute = "WindowsRouting.LoaderRouteAttribute";
    public const string WindowsRoutingContextAttribute = "WindowsRouting.WindowsRoutingContextAttribute";
    public const string ReactiveFactoryAttribute = "WindowsRouting.ReactiveFactoryAttribute";

    public const string ReactiveFactoryAttributeName = "ReactiveFactoryAttribute";
    public const string LoaderRouteAttributeName = "LoaderRouteAttribute";
    public const string FromServicesAttribute = "FromServicesAttribute";
    public const string FromParametersAttribute = "FromParametersAttribute";
    public const string FromLoaderQueryAttribute = "FromLoaderQueryAttribute";

    public const string ObsoleteAttribute = "System.ObsoleteAttribute";

    /// <summary>
    /// Maximum number of <c>[FromParameters]</c> parameters: <c>WindowsRouter.CreateViewModel</c> has up to 8 type arguments
    /// </summary>
    public const int MaxArguments = 8;
}

/// <summary>
/// Names of the incremental pipeline steps, so tests can check that they are cached
/// </summary>
internal static class TrackingNames
{
    public const string Routes = nameof(Routes);
    public const string Contexts = nameof(Contexts);
    public const string RoutingModel = nameof(RoutingModel);
    public const string RoutingContextSource = nameof(RoutingContextSource);
    public const string RoutingTypeSource = nameof(RoutingTypeSource);
    public const string RoutingDiagnostics = nameof(RoutingDiagnostics);
    public const string Factories = nameof(Factories);
    public const string FactorySource = nameof(FactorySource);
    public const string FactoryDiagnostics = nameof(FactoryDiagnostics);
}
