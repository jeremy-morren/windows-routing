using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// A path's segments: split by <c>/</c> and URL-decoded, as slices of one buffer, without a string per segment
/// </summary>
[PublicAPI]
public readonly ref struct RouteSegments
{
    private readonly ReadOnlySpan<char> _buffer;
    private readonly ReadOnlySpan<int> _bounds;

    /// <param name="buffer">The decoded path</param>
    /// <param name="bounds">The start and length of each segment in <paramref name="buffer"/></param>
    internal RouteSegments(ReadOnlySpan<char> buffer, ReadOnlySpan<int> bounds)
    {
        _buffer = buffer;
        _bounds = bounds;
    }

    /// <summary>
    /// The number of segments
    /// </summary>
    public int Length => _bounds.Length / 2;

    /// <summary>
    /// A segment, URL-decoded
    /// </summary>
    public ReadOnlySpan<char> this[int index] => _buffer.Slice(_bounds[2 * index], _bounds[2 * index + 1]);

    /// <summary>
    /// The segments, joined by <c>/</c>
    /// </summary>
    public override string ToString()
    {
        var segments = new string[Length];
        for (var i = 0; i < segments.Length; i++)
            segments[i] = this[i].ToString();
        return string.Join("/", segments);
    }
}

/// <summary>
/// Checks a path against a route's template. Emitted by the source generator.
/// </summary>
public delegate bool RouteMatcher(RouteSegments segments);
