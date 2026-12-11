using System.ComponentModel;
using System.Reflection;
using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// A route emitted by the source generator
/// </summary>
[PublicAPI]
public sealed class WindowsRoute : IWindowsRoute
{
    private readonly Func<MethodBase?> _resolveMember;
    private readonly Type[] _parameterTypes;
    private readonly RouteSegmentKind[] _segments;
    private readonly RouteMatcher _matches;
    private readonly Func<RouteInvocation, Task<object>> _create;
    private MethodBase? _member;

    /// <summary>
    /// Creates a route. Called by generated code.
    /// </summary>
    /// <param name="viewModelType">The view model type the route creates</param>
    /// <param name="template">The route template</param>
    /// <param name="member">
    /// Finds the constructor or static method that creates the view model, searching only where it is declared
    /// </param>
    /// <param name="parameterTypes">The types of the <see cref="FromParametersAttribute"/> parameters</param>
    /// <param name="segments">The kind of each template segment</param>
    /// <param name="matches">Checks a path against the template</param>
    /// <param name="create">Creates the view model</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public WindowsRoute(
        Type viewModelType,
        string template,
        Func<MethodBase?> member,
        Type[] parameterTypes,
        RouteSegmentKind[] segments,
        RouteMatcher matches,
        Func<RouteInvocation, Task<object>> create)
    {
        ViewModelType = viewModelType ?? throw new ArgumentNullException(nameof(viewModelType));
        Template = template ?? throw new ArgumentNullException(nameof(template));
        _resolveMember = member ?? throw new ArgumentNullException(nameof(member));
        _parameterTypes = parameterTypes ?? throw new ArgumentNullException(nameof(parameterTypes));
        _segments = segments ?? throw new ArgumentNullException(nameof(segments));
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _create = create ?? throw new ArgumentNullException(nameof(create));
    }

    /// <inheritdoc />
    public Type ViewModelType { get; }

    /// <inheritdoc />
    [RouteTemplate]
    public string Template { get; }

    /// <inheritdoc />
    public MethodBase Member => TryGetMember() ?? throw new InvalidOperationException(
        $"The member of route '{Template}' was not found on '{ViewModelType}'");

    /// <inheritdoc />
    public IReadOnlyList<Type> ParameterTypes => _parameterTypes;

    /// <inheritdoc />
    public IReadOnlyList<RouteSegmentKind> Segments => _segments;

    /// <inheritdoc />
    public bool Matches(RouteSegments segments) => _matches(segments);

    /// <inheritdoc />
    public Task<object> CreateViewModel(RouteInvocation invocation) => _create(invocation);

    private MethodBase? TryGetMember() => _member ??= _resolveMember();

    /// <inheritdoc />
    public override string ToString() => TryGetMember() switch
    {
        ConstructorInfo => $"{Template} ({ViewModelType.Name} constructor)",
        { } method => $"{Template} ({ViewModelType.Name}.{method.Name})",
        null => $"{Template} ({ViewModelType.Name})"
    };
}
