using JetBrains.Annotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WindowsRouting;

/// <summary>
/// Registers <see cref="WindowsRouter"/>
/// </summary>
[PublicAPI]
public static class WindowsRoutingServiceCollectionExtensions
{
    /// <summary>
    /// Registers a singleton <see cref="WindowsRouter"/> over the routes of <paramref name="contexts"/>
    /// </summary>
    public static IServiceCollection AddWindowsRouting(this IServiceCollection services, params IWindowsRoutingContext[] contexts)
    {
        if (services == null) throw new ArgumentNullException(nameof(services));
        if (contexts == null) throw new ArgumentNullException(nameof(contexts));

        services.AddSingleton(sp => new WindowsRouter(sp.GetService<ILogger<WindowsRouter>>(), contexts));
        return services;
    }
}
