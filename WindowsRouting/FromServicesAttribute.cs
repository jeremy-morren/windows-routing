namespace WindowsRouting;

/// <summary>
/// The parameter is a service resolved from the IoC container
/// </summary>
/// <remarks>
/// For a <see cref="ReactiveFactoryAttribute"/> view model, the service is injected via the factory constructor.
/// For a <see cref="LoaderRouteAttribute"/> route, it is resolved from the <see cref="IServiceProvider"/>
/// passed to <see cref="WindowsRouter.CreateViewModel"/>.
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FromServicesAttribute : Attribute;
