using System.Collections.Specialized;
using System.Diagnostics;
using System.Reflection;
using System.Web;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace WindowsRouting;

/// <summary>
/// Creates view models from paths, using the routes of the given contexts
/// </summary>
/// <remarks>
/// <para>
/// There is no discovery: only the routes of the contexts passed to the constructor are used.
/// </para>
/// <para>
/// Routes are chosen as ASP.NET Core chooses endpoints. Every route that matches the path is a candidate,
/// and the candidate with the lowest route precedence wins: templates are compared segment by segment, left to right,
/// and at the first segment that differs a literal beats a constrained parameter, which beats an unconstrained one
/// (see <see cref="RouteSegmentKind"/>). A template that ends where the other continues is the more
/// specific. If the best candidates are equally specific, an <see cref="AmbiguousMatchException"/> is thrown.
/// </para>
/// </remarks>
[PublicAPI]
public sealed class WindowsRouter
{
    private readonly ILogger _logger;
    private readonly IWindowsRoute[] _routes;

    /// <summary>
    /// Creates a router over the routes of <paramref name="contexts"/>
    /// </summary>
    public WindowsRouter(params IWindowsRoutingContext[] contexts)
        : this(null, contexts)
    {
    }

    /// <summary>
    /// Creates a router over the routes of <paramref name="contexts"/>
    /// </summary>
    public WindowsRouter(ILogger<WindowsRouter>? logger, params IWindowsRoutingContext[] contexts)
    {
        if (contexts == null) throw new ArgumentNullException(nameof(contexts));

        var types = new HashSet<Type>();
        foreach (var context in contexts)
        {
            if (context == null)
                throw new ArgumentException("Routing context cannot be null", nameof(contexts));
            if (!types.Add(context.GetType()))
                throw new ArgumentException($"Routing context '{context.GetType()}' was passed more than once", nameof(contexts));
        }

        _logger = logger ?? (ILogger)NullLogger.Instance;
        _routes = contexts.SelectMany(c => c.Routes).ToArray();
    }

    /// <summary>
    /// All routes, from every context
    /// </summary>
    public IReadOnlyList<IWindowsRoute> Routes => _routes;

    /// <summary>
    /// Finds the route for a path, or <c>null</c> (logged) if no route matches it
    /// </summary>
    /// <exception cref="AmbiguousMatchException">The most specific routes that match the path are equally specific</exception>
    public IWindowsRoute? Match(string path) => Match(path, LogLevel.Information, out _, out _);

    /// <summary>
    /// Gets the view model type for a path, or <c>null</c> (logged) if no route matches it
    /// </summary>
    /// <exception cref="AmbiguousMatchException">The most specific routes that match the path are equally specific</exception>
    public Type? GetViewModelType(string path) => Match(path)?.ViewModelType;

    /// <summary>
    /// Creates the view model for a path, returning <c>null</c> (logged) if no route matches it
    /// </summary>
    /// <exception cref="AmbiguousMatchException">The most specific routes that match the path are equally specific</exception>
    /// <param name="path">The path to route, e.g. <c>Colours/5?tab=2</c></param>
    /// <param name="services">Resolves <see cref="FromServicesAttribute"/> parameters</param>
    /// <param name="cancellationToken">Passed to <see cref="CancellationToken"/> parameters</param>
    public Task<RoutedViewModel?> CreateViewModel(string path, IServiceProvider services, CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Empty, cancellationToken);

    /// <summary>
    /// Creates the view model for a path, returning <c>null</c> (logged) if no route matches it
    /// </summary>
    /// <exception cref="AmbiguousMatchException">The most specific routes that match the path are equally specific</exception>
    /// <param name="path">The path to route, e.g. <c>Colours/5?tab=2</c></param>
    /// <param name="services">Resolves <see cref="FromServicesAttribute"/> parameters</param>
    /// <param name="arg1">Bound to the <see cref="FromParametersAttribute"/> parameter of type exactly <typeparamref name="T1"/></param>
    /// <param name="cancellationToken">Passed to <see cref="CancellationToken"/> parameters</param>
    public Task<RoutedViewModel?> CreateViewModel<T1>(string path, IServiceProvider services,
        T1 arg1,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1), cancellationToken);

    /// <inheritdoc cref="CreateViewModel{T1}"/>
    public Task<RoutedViewModel?> CreateViewModel<T1, T2>(string path, IServiceProvider services,
        T1 arg1, T2 arg2,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1, arg2), cancellationToken);

    /// <inheritdoc cref="CreateViewModel{T1}"/>
    public Task<RoutedViewModel?> CreateViewModel<T1, T2, T3>(string path, IServiceProvider services,
        T1 arg1, T2 arg2, T3 arg3,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1, arg2, arg3), cancellationToken);

    /// <inheritdoc cref="CreateViewModel{T1}"/>
    public Task<RoutedViewModel?> CreateViewModel<T1, T2, T3, T4>(string path, IServiceProvider services,
        T1 arg1, T2 arg2, T3 arg3, T4 arg4,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1, arg2, arg3, arg4), cancellationToken);

    /// <inheritdoc cref="CreateViewModel{T1}"/>
    public Task<RoutedViewModel?> CreateViewModel<T1, T2, T3, T4, T5>(string path, IServiceProvider services,
        T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1, arg2, arg3, arg4, arg5), cancellationToken);

    /// <inheritdoc cref="CreateViewModel{T1}"/>
    public Task<RoutedViewModel?> CreateViewModel<T1, T2, T3, T4, T5, T6>(string path, IServiceProvider services,
        T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1, arg2, arg3, arg4, arg5, arg6), cancellationToken);

    /// <inheritdoc cref="CreateViewModel{T1}"/>
    public Task<RoutedViewModel?> CreateViewModel<T1, T2, T3, T4, T5, T6, T7>(string path, IServiceProvider services,
        T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1, arg2, arg3, arg4, arg5, arg6, arg7), cancellationToken);

    /// <inheritdoc cref="CreateViewModel{T1}"/>
    public Task<RoutedViewModel?> CreateViewModel<T1, T2, T3, T4, T5, T6, T7, T8>(string path, IServiceProvider services,
        T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8,
        CancellationToken cancellationToken) =>
        Create(path, services, RouteArguments.Create(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8), cancellationToken);

    private async Task<RoutedViewModel?> Create(string path,
        IServiceProvider services,
        RouteArguments arguments,
        CancellationToken cancellationToken)
    {
        if (services == null) throw new ArgumentNullException(nameof(services));

        //Debug level: the match is usually logged already, by GetViewModelType
        var route = Match(path, LogLevel.Debug, out var segments, out var query);
        if (route == null)
            return null; //Error already logged

        var start = Stopwatch.GetTimestamp();
        var invocation = new RouteInvocation(route, path, segments, query, services, arguments, cancellationToken);
        var viewModel = await route.CreateViewModel(invocation).ConfigureAwait(false);
        var elapsed = GetElapsed(start);

        _logger.LogInformation("Created view model. Path: {Path}. Elapsed: {Elapsed:#,0.##}ms. Type: {ViewModelType}",
            path, elapsed.TotalMilliseconds, viewModel.GetType());
        return new RoutedViewModel(viewModel, path, route, elapsed);
    }

    private IWindowsRoute? Match(string path, LogLevel level, out string[] segments, out NameValueCollection query)
    {
        if (path == null) throw new ArgumentNullException(nameof(path));

        if (!Uri.TryCreate(path, UriKind.Relative, out _))
            throw new ArgumentOutOfRangeException(nameof(path), path, "Path is not a valid relative URI");

        ParsePath(path, out segments, out query);

        var matches = new List<IWindowsRoute>();
        foreach (var route in _routes)
        {
            if (route.Matches(segments))
                matches.Add(route);
        }

        switch (matches.Count)
        {
            case 0:
                _logger.LogError("No route found for path {Path}", path);
                return null;
            case 1:
                _logger.Log(level, "Matched path {Path} to route {Route}", path, matches[0]);
                return matches[0];
        }

        //Several routes match: the most specific wins, as in ASP.NET Core's DefaultEndpointSelector
        matches.Sort(CompareSpecificity);
        if (CompareSpecificity(matches[0], matches[1]) == 0)
        {
            var ambiguous = matches.TakeWhile(m => CompareSpecificity(matches[0], m) == 0);
            throw new AmbiguousMatchException(
                $"The path '{path}' matched multiple routes. Matches: {Environment.NewLine}{Environment.NewLine}" +
                string.Join(Environment.NewLine, ambiguous));
        }

        _logger.Log(level, "Matched path {Path} to route {Route} (most specific of {Count})",
            path, matches[0], matches.Count);
        return matches[0];
    }

    /// <summary>
    /// Orders routes most specific first, as ASP.NET Core's inbound route precedence does
    /// </summary>
    /// <remarks>
    /// The first segment whose kind differs decides. A missing segment is the most specific of all,
    /// so <c>Search</c> beats <c>Search/{page?}</c>.
    /// </remarks>
    internal static int CompareSpecificity(IWindowsRoute x, IWindowsRoute y)
    {
        var length = Math.Max(x.Segments.Count, y.Segments.Count);
        for (var i = 0; i < length; i++)
        {
            var c = Precedence(x, i).CompareTo(Precedence(y, i));
            if (c != 0) return c;
        }
        return 0;
    }

    /// <summary>
    /// The precedence digit of a segment: lower is more specific
    /// </summary>
    private static int Precedence(IWindowsRoute route, int index) =>
        index < route.Segments.Count ? (int)route.Segments[index] + 1 : 0;

    private static TimeSpan GetElapsed(long start)
    {
        var stop = Stopwatch.GetTimestamp();
        var seconds = (stop - start) / (double)Stopwatch.Frequency;
        return TimeSpan.FromSeconds(seconds);
    }

    internal static void ParsePath(string path, out string[] segments, out NameValueCollection query)
    {
        var uri = new Uri(new Uri("http://localhost"), path);
        var absolute = uri.AbsolutePath;
        if (absolute.Length > 1 && absolute.EndsWith("/"))
            absolute = absolute.Substring(0, absolute.Length - 1); //Remove trailing slash
        segments = absolute.Substring(1).Split('/');
        for (var i = 0; i < segments.Length; i++)
            segments[i] = HttpUtility.UrlDecode(segments[i]);
        query = HttpUtility.ParseQueryString(uri.Query);
    }
}
