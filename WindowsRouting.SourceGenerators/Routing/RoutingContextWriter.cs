using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// Writes the <c>IWindowsRoutingContext</c> implementation for a project's routing context
/// </summary>
internal sealed class RoutingContextWriter
{
    private const string Route = "global::WindowsRouting.WindowsRoute";
    private const string IRoute = "global::WindowsRouting.IWindowsRoute";
    private const string IContext = "global::WindowsRouting.IWindowsRoutingContext";
    private const string SegmentKindType = "global::WindowsRouting.RouteSegmentKind";
    private const string Type = "global::System.Type";
    private const string Task = "global::System.Threading.Tasks.Task";
    private const string InvariantCulture = "global::System.Globalization.CultureInfo.InvariantCulture";
    private const string RoutesField = "__WindowsRouting_Routes";

    private readonly IndentedWriter _writer = new();

    public static string HintName(ContextModel context) => $"{context.FullName}.WindowsRouting.g.cs";

    public static string Write(ContextModel context, IReadOnlyList<RouteModel> routes)
    {
        var writer = new RoutingContextWriter();
        writer.WriteContext(context, routes);
        return writer._writer.ToString();
    }

    private void WriteContext(ContextModel context, IReadOnlyList<RouteModel> routes)
    {
        _writer.WriteFileHeader("disable", usingLogging: false);

        if (context.Namespace != null)
        {
            _writer.WriteLine($"namespace {context.Namespace}");
            _writer.WriteLineThenPush('{');
        }

        _writer.WriteAttributes();
        _writer.WriteLine($"partial class {context.Name} : {IContext}");
        _writer.WriteLineThenPush('{');

        _writer.WriteLine($"private static readonly {IRoute}[] {RoutesField} = new {IRoute}[]");
        _writer.WriteLineThenPush('{');
        foreach (var route in routes)
            WriteRoute(route);
        _writer.PopThenWriteLine("};");
        _writer.WriteLine();

        _writer.WriteLine($"global::System.Collections.Generic.IReadOnlyList<{IRoute}> {IContext}.Routes => {RoutesField};");

        _writer.PopAll();
    }

    private void WriteRoute(RouteModel route)
    {
        _writer.WriteLineThenPush($"new {Route}(");
        _writer.WriteLine($"typeof({route.ViewModelType}),");
        _writer.WriteLine($"{route.Template.ToStringLiteral()},");
        _writer.WriteLine($"{route.MemberName.ToStringLiteral()},");
        _writer.WriteLine($"{TypeArray(route.MemberParameterTypes)},");
        _writer.WriteLine($"{TypeArray(route.ArgumentTypes)},");
        _writer.WriteLine($"{SegmentKinds(route)},");
        _writer.WriteLine($"{Matches(route)},");
        _writer.WriteLine($"{Create(route)}),");
        _writer.Pop();
    }

    private static string TypeArray(IReadOnlyList<string> types) =>
        types.Count == 0
            ? $"global::System.Array.Empty<{Type}>()"
            : $"new {Type}[] {{ {string.Join(", ", types.Select(t => $"typeof({t})"))} }}";

    private static string SegmentKinds(RouteModel route)
    {
        var kinds = route.Segments.Select(s => s.Kind switch
        {
            SegmentKind.Literal => "Literal",
            SegmentKind.String => "StringParameter",
            _ => "TypedParameter"
        });
        return route.Segments.Count == 0
            ? $"global::System.Array.Empty<{SegmentKindType}>()"
            : $"new {SegmentKindType}[] {{ {string.Join(", ", kinds.Select(k => $"{SegmentKindType}.{k}"))} }}";
    }

    /// <summary>
    /// <c>static s => s.Length == 2 &amp;&amp; string.Equals(s[0], "VM", ...) &amp;&amp; int.TryParse(s[1], out _)</c>
    /// </summary>
    private static string Matches(RouteModel route)
    {
        var count = route.Segments.Count;
        var length = $"s.Length == {count}";
        var clauses = new List<string>
        {
            count > 0 && route.Segments[count - 1].Optional
                ? $"({length} || s.Length == {count - 1})" //Optional last segment may be omitted
                : length
        };

        for (var i = 0; i < count; i++)
        {
            var segment = route.Segments[i];
            switch (segment.Kind)
            {
                case SegmentKind.Literal:
                    clauses.Add($"string.Equals(s[{i}], {segment.Value.ToStringLiteral()}, global::System.StringComparison.OrdinalIgnoreCase)");
                    break;
                case SegmentKind.String:
                    break; //Anything matches
                case SegmentKind.Primitive:
                case SegmentKind.Parsable:
                    var tryParse = segment.Kind == SegmentKind.Parsable
                        ? $"{segment.ParseType}.TryParse(s[{i}], {InvariantCulture}, out _)"
                        : $"{segment.ParseType}.TryParse(s[{i}], out _)";
                    if (segment.Optional)
                        tryParse = $"(s.Length <= {i} || string.IsNullOrEmpty(s[{i}]) || {tryParse})";
                    clauses.Add(tryParse);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(route), segment.Kind, "Unknown segment kind");
            }
        }

        return $"static s => {string.Join(" && ", clauses)}";
    }

    /// <summary>
    /// <c>static async i => (object)(await VM.Load(int.Parse(i.Segments[1]), i.GetService&lt;Api&gt;(), i.CancellationToken))</c>
    /// </summary>
    private static string Create(RouteModel route)
    {
        var args = string.Join(", ", route.Arguments.Select(a => Argument(route, a)));
        return route.Kind switch
        {
            RouteMemberKind.Constructor =>
                $"static i => {Task}.FromResult<object>(new {route.ViewModelType}({args}))",
            RouteMemberKind.Method =>
                $"static i => {Task}.FromResult<object>({route.ViewModelType}.{route.MemberName}({args}))",
            RouteMemberKind.AsyncMethod =>
                $"static async i => (object)(await {route.ViewModelType}.{route.MemberName}({args}).ConfigureAwait(false))",
            _ => throw new ArgumentOutOfRangeException(nameof(route), route.Kind, "Unknown member kind")
        };
    }

    private static string Argument(RouteModel route, ArgumentModel argument)
    {
        switch (argument.Kind)
        {
            case ArgumentKind.CancellationToken:
                return "i.CancellationToken";
            case ArgumentKind.Service:
                return $"i.GetService<{argument.Type}>()";
            case ArgumentKind.Parameter:
                return $"i.GetArgument<{argument.Type}>({argument.Name.ToStringLiteral()})";
            case ArgumentKind.Query:
                return $"i.GetQuery({argument.Name.ToStringLiteral()})";
            case ArgumentKind.Segment:
                var index = argument.SegmentIndex;
                var segment = route.Segments[index];
                var value = $"i.Segments[{index}]";
                value = segment.Kind switch
                {
                    SegmentKind.String => value,
                    SegmentKind.Primitive => $"{segment.ParseType}.Parse({value})",
                    SegmentKind.Parsable => $"{segment.ParseType}.Parse({value}, {InvariantCulture})",
                    _ => throw new ArgumentOutOfRangeException(nameof(argument), segment.Kind, "Unexpected segment kind")
                };
                return segment.Optional
                    //An omitted optional segment is default(T?)
                    ? $"(i.Segments.Length <= {index} || string.IsNullOrEmpty(i.Segments[{index}]) ? default({argument.Type}) : {value})"
                    : value;
            default:
                throw new ArgumentOutOfRangeException(nameof(argument), argument.Kind, "Unknown argument kind");
        }
    }
}
