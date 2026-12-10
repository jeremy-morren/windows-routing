namespace WindowsRouting;

/// <summary>
/// The strongly typed arguments passed to <see cref="WindowsRouter.CreateViewModel{T1}"/> and its overloads
/// </summary>
/// <remarks>
/// Each argument is keyed by its declared generic type, not its runtime type,
/// so a parameter of an interface type is matched by <c>CreateViewModel&lt;IInterface&gt;</c>.
/// </remarks>
internal sealed class RouteArguments
{
    public static readonly RouteArguments Empty = new([], []);

    private readonly Type[] _types;
    private readonly object?[] _values;

    private RouteArguments(Type[] types, object?[] values)
    {
        for (var i = 0; i < types.Length; i++)
        for (var j = i + 1; j < types.Length; j++)
        {
            if (types[i] == types[j])
                throw new ArgumentException(
                    $"Arguments {i + 1} and {j + 1} are both of type '{types[i]}'. Arguments are matched to route parameters by type, so each must be of a different type.");
        }
        _types = types;
        _values = values;
    }

    public IReadOnlyList<Type> Types => _types;

    public bool TryGet<T>(out T value)
    {
        var index = Array.IndexOf(_types, typeof(T));
        if (index < 0)
        {
            value = default!;
            return false;
        }
        value = (T)_values[index]!;
        return true;
    }

    public static RouteArguments Create<T1>(T1 a1) =>
        new([typeof(T1)], [a1]);

    public static RouteArguments Create<T1, T2>(T1 a1, T2 a2) =>
        new([typeof(T1), typeof(T2)], [a1, a2]);

    public static RouteArguments Create<T1, T2, T3>(T1 a1, T2 a2, T3 a3) =>
        new([typeof(T1), typeof(T2), typeof(T3)], [a1, a2, a3]);

    public static RouteArguments Create<T1, T2, T3, T4>(T1 a1, T2 a2, T3 a3, T4 a4) =>
        new([typeof(T1), typeof(T2), typeof(T3), typeof(T4)], [a1, a2, a3, a4]);

    public static RouteArguments Create<T1, T2, T3, T4, T5>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5) =>
        new([typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5)], [a1, a2, a3, a4, a5]);

    public static RouteArguments Create<T1, T2, T3, T4, T5, T6>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6) =>
        new([typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5), typeof(T6)], [a1, a2, a3, a4, a5, a6]);

    public static RouteArguments Create<T1, T2, T3, T4, T5, T6, T7>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6, T7 a7) =>
        new([typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5), typeof(T6), typeof(T7)], [a1, a2, a3, a4, a5, a6, a7]);

    public static RouteArguments Create<T1, T2, T3, T4, T5, T6, T7, T8>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6, T7 a7, T8 a8) =>
        new([typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5), typeof(T6), typeof(T7), typeof(T8)], [a1, a2, a3, a4, a5, a6, a7, a8]);
}
