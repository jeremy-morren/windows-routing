using System.Collections.Specialized;
using System.Web;
using System.ComponentModel;
using JetBrains.Annotations;
using Microsoft.Extensions.DependencyInjection;

namespace WindowsRouting;

/// <summary>
/// A request to create a view model from a matched route
/// </summary>
[PublicAPI]
public sealed class RouteInvocation
{
    private readonly RouteArguments _arguments;
    private readonly string _segmentBuffer;
    private readonly int[] _segmentBounds;
    private readonly string _queryString;
    private NameValueCollection? _query;

    internal RouteInvocation(
        IWindowsRoute route,
        string path,
        string segmentBuffer,
        int[] segmentBounds,
        string queryString,
        IServiceProvider services,
        RouteArguments arguments,
        CancellationToken cancellationToken)
    {
        Route = route;
        Path = path;
        _segmentBuffer = segmentBuffer;
        _segmentBounds = segmentBounds;
        _queryString = queryString;
        Services = services;
        _arguments = arguments;
        CancellationToken = cancellationToken;
    }

    /// <summary>
    /// The route being invoked
    /// </summary>
    public IWindowsRoute Route { get; }

    /// <summary>
    /// The path being routed
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// The path, split by <c>/</c> and URL-decoded
    /// </summary>
    public RouteSegments Segments => new(_segmentBuffer.AsSpan(), _segmentBounds);

    /// <summary>
    /// The parsed query string, parsed when first used
    /// </summary>
    public NameValueCollection Query => _query ??= HttpUtility.ParseQueryString(_queryString);

    /// <summary>
    /// Resolves <see cref="FromServicesAttribute"/> parameters
    /// </summary>
    public IServiceProvider Services { get; }

    /// <summary>
    /// The cancellation token passed to <see cref="WindowsRouter.CreateViewModel"/>
    /// </summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>
    /// The declared types of the arguments passed to <see cref="WindowsRouter.CreateViewModel"/>
    /// </summary>
    public IReadOnlyList<Type> ArgumentTypes => _arguments.Types;

    /// <summary>
    /// Gets a <see cref="FromServicesAttribute"/> parameter, throwing if the service is not registered
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public T GetRequiredService<T>() where T : notnull => Services.GetRequiredService<T>();

    /// <summary>
    /// Gets a nullable <see cref="FromServicesAttribute"/> parameter, e.g. <c>[FromServices] ILogger? logger</c>:
    /// <c>null</c> if the service is not registered
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public T? GetService<T>() where T : class => Services.GetService<T>();

    /// <summary>
    /// Gets a <see cref="FromParametersAttribute"/> parameter: the argument whose declared type is exactly <typeparamref name="T"/>
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public T GetArgument<T>(string parameterName)
    {
        if (_arguments.TryGet<T>(out var value))
            return value;

        var supplied = _arguments.Types.Count == 0
            ? "no arguments were supplied"
            : $"the arguments supplied were of type {string.Join(", ", _arguments.Types.Select(t => $"'{t}'"))}";
        throw new InvalidOperationException(
            $"Route '{Route.Template}' requires an argument of type '{typeof(T)}' for parameter '{parameterName}', but {supplied}. " +
            $"Arguments are matched by their declared type exactly: pass it as CreateViewModel<{typeof(T).Name}>(...).");
    }

    /// <summary>
    /// Gets a <see cref="FromLoaderQueryAttribute"/> parameter
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public string? GetQuery(string name) => Query.GetValues(name)?.FirstOrDefault();
}
