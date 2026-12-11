using System.Diagnostics;
using System.Reflection;
using System.Text;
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
    public IWindowsRoute? Match(string path) => Match(path, LogLevel.Information);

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

        //The invocation keeps the segments, so their bounds are on the heap
        var absolutePath = GetAbsolutePath(path, out var query);
        var bounds = new int[2 * CountSegments(absolutePath)];
        var buffer = SplitPath(absolutePath, bounds);

        //Debug level: the match is usually logged already, by GetViewModelType
        var route = Match(path, new RouteSegments(buffer.AsSpan(), bounds), LogLevel.Debug);
        if (route == null)
            return null; //Error already logged

        var start = Stopwatch.GetTimestamp();
        var invocation = new RouteInvocation(route, path, buffer, bounds, query, services, arguments, cancellationToken);
        var viewModel = await route.CreateViewModel(invocation).ConfigureAwait(false);
        var elapsed = GetElapsed(start);

        _logger.LogInformation("Created view model. Path: {Path}. Elapsed: {Elapsed:#,0.##}ms. Type: {ViewModelType}",
            path, elapsed.TotalMilliseconds, viewModel.GetType());
        return new RoutedViewModel(viewModel, path, route, elapsed);
    }

    private IWindowsRoute? Match(string path, LogLevel level)
    {
        //Short paths are split on the stack
        const int maxStackSegments = 16;

        var absolutePath = GetAbsolutePath(path, out _);
        var count = CountSegments(absolutePath);
        Span<int> bounds = count <= maxStackSegments ? stackalloc int[2 * count] : new int[2 * count];
        var buffer = SplitPath(absolutePath, bounds);
        return Match(path, new RouteSegments(buffer.AsSpan(), bounds), level);
    }

    private IWindowsRoute? Match(string path, RouteSegments segments, LogLevel level)
    {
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

    /// <summary>
    /// The path's absolute path, without the leading and any trailing <c>/</c>, and its query string
    /// </summary>
    internal static string GetAbsolutePath(string path, out string query)
    {
        if (path == null) throw new ArgumentNullException(nameof(path));

        if (!Uri.TryCreate(path, UriKind.Relative, out _))
            throw new ArgumentOutOfRangeException(nameof(path), path, "Path is not a valid relative URI");

        var uri = new Uri(new Uri("http://localhost"), path);
        query = uri.Query;
        var absolute = uri.AbsolutePath;
        var end = absolute.Length > 1 && absolute[absolute.Length - 1] == '/'
            ? absolute.Length - 1 //Remove trailing slash
            : absolute.Length;
        return absolute.Substring(1, end - 1);
    }

    /// <summary>
    /// The number of segments in an absolute path (from <see cref="GetAbsolutePath"/>): an empty path is one empty segment
    /// </summary>
    internal static int CountSegments(string absolutePath)
    {
        var count = 1;
        foreach (var c in absolutePath)
        {
            if (c == '/')
                count++;
        }
        return count;
    }

    /// <summary>
    /// Splits an absolute path into URL-decoded segments, writing the start and length of each to <paramref name="bounds"/>
    /// </summary>
    /// <returns>
    /// The buffer the segments are slices of: the path itself, unless a segment is URL-encoded
    /// </returns>
    internal static string SplitPath(string absolutePath, Span<int> bounds)
    {
        var decode = false;
        var start = 0;
        for (var i = 0; i < bounds.Length / 2; i++)
        {
            var end = absolutePath.IndexOf('/', start);
            if (end < 0)
                end = absolutePath.Length;
            bounds[2 * i] = start;
            bounds[2 * i + 1] = end - start;
            decode |= absolutePath.IndexOfAny(EncodedChars, start, end - start) >= 0;
            start = end + 1;
        }
        if (!decode)
            return absolutePath;

        //Decode each segment on its own: an encoded '/' (%2F) stays in its segment
        var buffer = new StringBuilder(absolutePath.Length);
        for (var i = 0; i < bounds.Length / 2; i++)
        {
            var segment = absolutePath.Substring(bounds[2 * i], bounds[2 * i + 1]);
            bounds[2 * i] = buffer.Length;
            buffer.Append(HttpUtility.UrlDecode(segment));
            bounds[2 * i + 1] = buffer.Length - bounds[2 * i];
        }
        return buffer.ToString();
    }

    private static readonly char[] EncodedChars = ['%', '+'];
}
