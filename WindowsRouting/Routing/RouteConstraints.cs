using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WindowsRouting;

/// <summary>
/// The route constraints a template may use, e.g. <c>{id:int}</c>: called by generated code
/// </summary>
/// <remarks>
/// Each matches ASP.NET Core's constraint of the same name, applied to a URL-decoded path segment.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class RouteConstraints
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(10);
    private static readonly ConcurrentDictionary<string, Regex> Regexes = new(StringComparer.Ordinal);

    /// <summary><c>{x:int}</c>: a 32-bit integer</summary>
    public static bool Int(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);

    /// <summary><c>{x:long}</c>: a 64-bit integer</summary>
    public static bool Long(string value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);

    /// <summary><c>{x:bool}</c>: <c>true</c> or <c>false</c>, any case</summary>
    public static bool Bool(string value) => bool.TryParse(value, out _);

    /// <summary><c>{x:decimal}</c>: a decimal number</summary>
    public static bool Decimal(string value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _);

    /// <summary><c>{x:double}</c>: a 64-bit floating-point number</summary>
    public static bool Double(string value) =>
        double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _);

    /// <summary><c>{x:float}</c>: a 32-bit floating-point number</summary>
    public static bool Float(string value) =>
        float.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _);

    /// <summary><c>{x:datetime}</c>: a date and time</summary>
    public static bool DateTime(string value) =>
        System.DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary><c>{x:guid}</c>: a GUID</summary>
    public static bool Guid(string value) => System.Guid.TryParse(value, out _);

    /// <summary><c>{x:alpha}</c>: only the letters a-z, any case</summary>
    public static bool Alpha(string value)
    {
        foreach (var c in value)
        {
            if (c is not (>= 'a' and <= 'z' or >= 'A' and <= 'Z'))
                return false;
        }
        return true;
    }

    /// <summary><c>{x:required}</c>: not empty</summary>
    public static bool Required(string value) => !string.IsNullOrEmpty(value);

    /// <summary><c>{x:minlength(n)}</c>: at least <paramref name="minLength"/> characters</summary>
    public static bool MinLength(string value, int minLength) => value.Length >= minLength;

    /// <summary><c>{x:maxlength(n)}</c>: at most <paramref name="maxLength"/> characters</summary>
    public static bool MaxLength(string value, int maxLength) => value.Length <= maxLength;

    /// <summary><c>{x:length(n)}</c>: exactly <paramref name="length"/> characters</summary>
    public static bool Length(string value, int length) => value.Length == length;

    /// <summary><c>{x:length(min,max)}</c>: between <paramref name="minLength"/> and <paramref name="maxLength"/> characters</summary>
    public static bool Length(string value, int minLength, int maxLength) =>
        value.Length >= minLength && value.Length <= maxLength;

    /// <summary><c>{x:min(n)}</c>: an integer of at least <paramref name="min"/></summary>
    public static bool Min(string value, long min) => TryParseLong(value, out var v) && v >= min;

    /// <summary><c>{x:max(n)}</c>: an integer of at most <paramref name="max"/></summary>
    public static bool Max(string value, long max) => TryParseLong(value, out var v) && v <= max;

    /// <summary><c>{x:range(min,max)}</c>: an integer between <paramref name="min"/> and <paramref name="max"/></summary>
    public static bool Range(string value, long min, long max) => TryParseLong(value, out var v) && v >= min && v <= max;

    /// <summary>
    /// <c>{x:regex(expression)}</c>: matches <paramref name="pattern"/>, ignoring case. The pattern is not anchored:
    /// use <c>^</c> and <c>$</c> to match the whole segment.
    /// </summary>
    public static bool Regex(string value, string pattern) =>
        Regexes.GetOrAdd(pattern, static p => new Regex(p,
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                RegexTimeout))
            .IsMatch(value);

    /// <summary>
    /// <c>{x:file}</c>: looks like a file name, i.e. has a dot followed by something other than dots
    /// </summary>
    public static bool File(string value)
    {
        var dot = value.IndexOf('.');
        if (dot < 0)
            return false;
        for (var i = dot + 1; i < value.Length; i++)
        {
            if (value[i] != '.')
                return true;
        }
        return false;
    }

    /// <summary><c>{x:nonfile}</c>: does not look like a file name (see <see cref="File"/>)</summary>
    public static bool NonFile(string value) => !File(value);

    private static bool TryParseLong(string value, out long result) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
}
