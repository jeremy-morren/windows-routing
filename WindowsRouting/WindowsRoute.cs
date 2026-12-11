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
    private const BindingFlags MemberFlags =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private readonly string? _methodName;
    private readonly Type[] _memberParameters;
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
    /// <param name="methodName">The static method's name, or <c>null</c> if the route is a constructor</param>
    /// <param name="memberParameters">The member's parameter types, to resolve <see cref="Member"/></param>
    /// <param name="parameterTypes">The types of the <see cref="FromParametersAttribute"/> parameters</param>
    /// <param name="segments">The kind of each template segment</param>
    /// <param name="matches">Checks a path against the template</param>
    /// <param name="create">Creates the view model</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public WindowsRoute(
        Type viewModelType,
        string template,
        string? methodName,
        Type[] memberParameters,
        Type[] parameterTypes,
        RouteSegmentKind[] segments,
        RouteMatcher matches,
        Func<RouteInvocation, Task<object>> create)
    {
        ViewModelType = viewModelType ?? throw new ArgumentNullException(nameof(viewModelType));
        Template = template ?? throw new ArgumentNullException(nameof(template));
        _methodName = methodName;
        _memberParameters = memberParameters ?? throw new ArgumentNullException(nameof(memberParameters));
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
    public MethodBase Member => _member ??= ResolveMember();

    /// <inheritdoc />
    public IReadOnlyList<Type> ParameterTypes => _parameterTypes;

    /// <inheritdoc />
    public IReadOnlyList<RouteSegmentKind> Segments => _segments;

    /// <inheritdoc />
    public bool Matches(RouteSegments segments) => _matches(segments);

    /// <inheritdoc />
    public Task<object> CreateViewModel(RouteInvocation invocation) => _create(invocation);

    private MethodBase ResolveMember()
    {
        MethodBase? member = _methodName == null
            ? ViewModelType.GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, _memberParameters, null)
            : ViewModelType.GetMethod(_methodName, MemberFlags, null, _memberParameters, null);
        return member ?? throw new InvalidOperationException(
            $"{(_methodName == null ? "Constructor" : $"Method '{_methodName}'")} of route '{Template}' was not found on '{ViewModelType}'");
    }

    /// <inheritdoc />
    public override string ToString() =>
        $"{Template} ({ViewModelType.Name}{(_methodName == null ? " constructor" : $".{_methodName}")})";
}
