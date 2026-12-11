using System.Globalization;
using System.Text.RegularExpressions;

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// The kinds of argument a constraint takes, e.g. <c>length(4)</c> or <c>range(1,10)</c>
/// </summary>
internal enum ConstraintArguments
{
    None,
    Int,
    IntOrTwoInts,
    Long,
    TwoLongs,
    Regex,
}

/// <param name="Name">The name, as written in templates</param>
/// <param name="Method">The <c>WindowsRouting.RouteConstraints</c> method that checks it</param>
/// <param name="Arguments">The arguments it takes</param>
/// <param name="Type">
/// For a type constraint (e.g. <c>int</c>), the type it requires, fully qualified as a parameter type would be
/// </param>
internal sealed record KnownConstraint(string Name, string Method, ConstraintArguments Arguments, string? Type = null);

/// <summary>
/// ASP.NET Core's built-in route constraints
/// </summary>
internal static class KnownConstraints
{
    private static readonly KnownConstraint[] All =
    [
        new("int", "Int", ConstraintArguments.None, "int"),
        new("long", "Long", ConstraintArguments.None, "long"),
        new("bool", "Bool", ConstraintArguments.None, "bool"),
        new("decimal", "Decimal", ConstraintArguments.None, "decimal"),
        new("double", "Double", ConstraintArguments.None, "double"),
        new("float", "Float", ConstraintArguments.None, "float"),
        new("datetime", "DateTime", ConstraintArguments.None, "global::System.DateTime"),
        new("guid", "Guid", ConstraintArguments.None, "global::System.Guid"),
        new("alpha", "Alpha", ConstraintArguments.None),
        new("required", "Required", ConstraintArguments.None),
        new("file", "File", ConstraintArguments.None),
        new("nonfile", "NonFile", ConstraintArguments.None),
        new("minlength", "MinLength", ConstraintArguments.Int),
        new("maxlength", "MaxLength", ConstraintArguments.Int),
        new("length", "Length", ConstraintArguments.IntOrTwoInts),
        new("min", "Min", ConstraintArguments.Long),
        new("max", "Max", ConstraintArguments.Long),
        new("range", "Range", ConstraintArguments.TwoLongs),
        new("regex", "Regex", ConstraintArguments.Regex),
    ];

    /// <summary>
    /// Constraints by name: names are case-insensitive, as in ASP.NET Core
    /// </summary>
    public static readonly IReadOnlyDictionary<string, KnownConstraint> ByName =
        All.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The types that type constraints require
    /// </summary>
    public static readonly IReadOnlyCollection<string> Types =
        new HashSet<string>(All.Where(c => c.Type != null).Select(c => c.Type!));

    public static string Names => string.Join(", ", All.Select(c => c.Name));

    /// <summary>
    /// Checks and normalizes a constraint's arguments
    /// </summary>
    /// <param name="constraint">The constraint</param>
    /// <param name="arguments">The text between the parentheses, or null if there were none</param>
    /// <param name="normalized">The arguments: numbers in invariant form, or the regex pattern</param>
    /// <param name="error">Why the arguments are invalid</param>
    public static bool TryParseArguments(KnownConstraint constraint,
        string? arguments,
        out string[] normalized,
        out string? error)
    {
        normalized = [];
        error = null;
        if (constraint.Arguments == ConstraintArguments.None)
        {
            if (arguments == null)
                return true;
            error = "it takes no arguments";
            return false;
        }

        if (arguments == null)
        {
            error = $"it needs {Describe(constraint.Arguments)}";
            return false;
        }

        if (constraint.Arguments == ConstraintArguments.Regex)
        {
            try
            {
                _ = new Regex(arguments, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            }
            catch (ArgumentException e)
            {
                error = $"the regular expression is invalid: {e.Message}";
                return false;
            }
            normalized = [arguments];
            return true;
        }

        //Numbers: lengths are ints of at least 0, min/max/range are longs
        var isLength = constraint.Arguments is ConstraintArguments.Int or ConstraintArguments.IntOrTwoInts;
        var values = new List<long>();
        foreach (var part in arguments.Split(','))
        {
            if (!long.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                || (isLength && value is < 0 or > int.MaxValue))
            {
                error = $"it needs {Describe(constraint.Arguments)}";
                return false;
            }
            values.Add(value);
        }

        var countValid = constraint.Arguments switch
        {
            ConstraintArguments.IntOrTwoInts => values.Count is 1 or 2,
            ConstraintArguments.TwoLongs => values.Count == 2,
            _ => values.Count == 1,
        };
        if (!countValid)
        {
            error = $"it needs {Describe(constraint.Arguments)}";
            return false;
        }
        if (values.Count == 2 && values[0] > values[1])
        {
            error = "the minimum is greater than the maximum";
            return false;
        }
        normalized = values.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray();
        return true;
    }

    private static string Describe(ConstraintArguments arguments) => arguments switch
    {
        ConstraintArguments.Int => "a length, e.g. (4)",
        ConstraintArguments.IntOrTwoInts => "a length, e.g. (4), or a minimum and maximum length, e.g. (4,8)",
        ConstraintArguments.Long => "an integer, e.g. (1)",
        ConstraintArguments.TwoLongs => "a minimum and maximum, e.g. (1,10)",
        ConstraintArguments.Regex => "a regular expression, e.g. (^[a-z]+$)",
        _ => "no arguments",
    };
}
