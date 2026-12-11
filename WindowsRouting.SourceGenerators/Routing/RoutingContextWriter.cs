using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// Writes a project's routing context: a file per view model type with its routes, and the context's
/// <c>IWindowsRoutingContext</c> implementation, which collects them
/// </summary>
internal sealed class RoutingContextWriter
{
    private const string Route = "global::WindowsRouting.WindowsRoute";
    private const string IRoute = "global::WindowsRouting.IWindowsRoute";
    private const string IContext = "global::WindowsRouting.IWindowsRoutingContext";
    private const string SegmentKindType = "global::WindowsRouting.RouteSegmentKind";
    private const string Constraints = "global::WindowsRouting.RouteConstraints";
    private const string Type = "global::System.Type";
    private const string Task = "global::System.Threading.Tasks.Task";
    private const string InvariantCulture = "global::System.Globalization.CultureInfo.InvariantCulture";
    private const string NumberStyles = "global::System.Globalization.NumberStyles";
    private const string BindingFlags = "global::System.Reflection.BindingFlags";

    private readonly IndentedWriter _writer = new();

    public static string HintName(ContextModel context) => $"{context.FullName}.WindowsRouting.g.cs";

    /// <summary>
    /// The context's own file: implements <c>IWindowsRoutingContext</c> by calling each type's route method
    /// </summary>
    public static string WriteContext(RoutingContextSourceModel model)
    {
        var writer = new RoutingContextWriter();
        writer.WriteContextFile(model);
        return writer._writer.ToString();
    }

    /// <summary>
    /// A view model type's file: a method on the context that creates the type's routes
    /// </summary>
    public static string WriteType(RouteTypeSourceModel model)
    {
        var writer = new RoutingContextWriter();
        writer.WriteTypeFile(model);
        return writer._writer.ToString();
    }

    private void WriteContextFile(RoutingContextSourceModel model)
    {
        _writer.WriteFileHeader("disable", usingLogging: false);
        WriteContextDeclaration(model.Context, $" : {IContext}", attributes: true);

        //Routes are created by methods rather than static fields in the other files:
        //the order static fields of a partial class are initialized in across files is undefined
        _writer.WriteLine($"private static readonly global::System.Collections.Generic.IReadOnlyList<{IRoute}> {model.Members.Routes} = {model.Members.CreateRoutes}();");
        _writer.WriteLine();

        using (_writer.Block($"private static global::System.Collections.Generic.List<{IRoute}> {model.Members.CreateRoutes}()"))
        {
            _writer.WriteLine($"var routes = new global::System.Collections.Generic.List<{IRoute}>(capacity: {model.Members.RouteCount});");
            foreach (var type in model.Types)
                _writer.WriteLine(type.Single ? $"routes.Add({type.Method}());" : $"routes.AddRange({type.Method}());");
            _writer.WriteLine("return routes;");
        }
        _writer.WriteLine();

        _writer.WriteLine($"global::System.Collections.Generic.IReadOnlyList<{IRoute}> {IContext}.Routes => {model.Members.Routes};");
        _writer.WriteLine();

        //The number of routes: a constant, summed by the compiler from each type's count. This file names the
        //types' constants rather than holding their values, so it is not rewritten when a route is added to a type.
        if (model.Types.Count == 0)
        {
            _writer.WriteLine($"private const int {model.Members.RouteCount} = 0;");
        }
        else
        {
            using (_writer.Indent($"private const int {model.Members.RouteCount} ="))
            {
                for (var i = 0; i < model.Types.Count; i++)
                {
                    var end = i == model.Types.Count - 1 ? ";" : " +";
                    _writer.WriteLine($"{CountConstant(model.Types[i].Method)}{end}");
                }
            }
        }

        _writer.CloseAll();
    }

    private void WriteTypeFile(RouteTypeSourceModel model)
    {
        var obsoleteDiagnosticIds = model.Routes
            .SelectMany(r => r.ObsoleteDiagnosticIds)
            .Distinct()
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        _writer.WriteFileHeader("disable", obsoleteDiagnosticIds, usingLogging: false);

        //The class attributes are written once, in the context's own file: here they would be duplicates
        WriteContextDeclaration(model.Context, null, attributes: false);

        var count = CountConstant(model.Method);
        _writer.WriteLine("/// <summary>");
        _writer.WriteLine(model.Single
            ? $"/// The route to <see cref=\"{model.ViewModelType}\"/>"
            : $"/// The routes to <see cref=\"{model.ViewModelType}\"/>");
        _writer.WriteLine("/// </summary>");
        _writer.WriteAttributes();
        if (model.Single)
        {
            //The usual case: the route itself, with no array
            WriteRoute(model.Routes[0], $"private static {IRoute} {model.Method}() => new {Route}(", ");");
        }
        else
        {
            using (_writer.Block($"private static {IRoute}[] {model.Method}() => new {IRoute}[{count}]", close: "};"))
            {
                foreach (var route in model.Routes)
                    WriteRoute(route, $"new {Route}(", "),");
            }
        }
        _writer.WriteLine();

        //The context sums the types' counts for the capacity of its list. An array is declared at this size,
        //so the compiler checks the count matches the routes.
        _writer.WriteLine($"private const int {count} = {model.Routes.Count};");

        _writer.CloseAll();
    }

    /// <summary>
    /// The constant holding the number of routes a type's route method creates
    /// </summary>
    public static string CountConstant(string method) => $"{method}_Count";

    /// <summary>
    /// Opens the namespace and the context class, closed by <see cref="IndentedWriter.CloseAll"/>
    /// </summary>
    private void WriteContextDeclaration(ContextModel context, string? baseList, bool attributes)
    {
        _writer.OpenNamespace(context.Namespace);
        if (attributes)
            _writer.WriteAttributes();
        _writer.OpenBlock($"partial class {context.Name}{baseList}");
    }

    /// <param name="route">The route</param>
    /// <param name="header">The line that opens the constructor call</param>
    /// <param name="end">What follows the last argument</param>
    private void WriteRoute(RouteModel route, string header, string end)
    {
        using var _ = _writer.Indent(header);
        _writer.WriteLine($"typeof({route.ViewModelType}),");
        _writer.WriteLine($"{route.Template.ToStringLiteral()},");
        _writer.WriteLine($"{ResolveMember(route)},");
        _writer.WriteLine($"{TypeArray(route.ArgumentTypes)},");
        _writer.WriteLine($"{SegmentKinds(route)},");
        _writer.WriteLine($"{Matches(route)},");
        _writer.WriteLine($"{Create(route)}{end}");
    }

    /// <summary>
    /// <c>static () => typeof(VM).GetMethod("Load", BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly, ...)</c>:
    /// finds the route's member by reflection, searching only the kind of member it is
    /// </summary>
    private static string ResolveMember(RouteModel route)
    {
        var access = route.MemberIsPublic ? $"{BindingFlags}.Public" : $"{BindingFlags}.NonPublic";
        var parameters = TypeArray(route.MemberParameterTypes);
        return route.MethodName == null
            ? $"static () => typeof({route.ViewModelType}).GetConstructor({BindingFlags}.Instance | {access}, null, {parameters}, null)"
            : $"static () => typeof({route.ViewModelType}).GetMethod({route.MethodName.ToStringLiteral()}, " +
              $"{BindingFlags}.Static | {access} | {BindingFlags}.DeclaredOnly, null, {parameters}, null)";
    }

    private static string TypeArray(IReadOnlyList<string> types) =>
        types.Count == 0
            ? $"global::System.Array.Empty<{Type}>()"
            : $"new {Type}[] {{ {string.Join(", ", types.Select(t => $"typeof({t})"))} }}";

    private static string SegmentKinds(RouteModel route)
    {
        var kinds = route.Segments.Select(s =>
            s.Kind == SegmentKind.Literal ? "Literal" :
            s.IsConstrained ? "ConstrainedParameter" :
            "Parameter");
        return route.Segments.Count == 0
            ? $"global::System.Array.Empty<{SegmentKindType}>()"
            : $"new {SegmentKindType}[] {{ {string.Join(", ", kinds.Select(k => $"{SegmentKindType}.{k}"))} }}";
    }

    /// <summary>
    /// <c>static s => s.Length == 2 &amp;&amp; MemoryExtensions.Equals(s[0], "VM", ...) &amp;&amp; int.TryParse(s[1], ..., out _)</c>:
    /// the explicit constraints, then the parameter type. Each segment is a span: nothing is allocated to match.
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
                    clauses.Add($"global::System.MemoryExtensions.Equals(s[{i}], {segment.Value.ToStringLiteral()}, global::System.StringComparison.OrdinalIgnoreCase)");
                    break;
                case SegmentKind.String:
                case SegmentKind.Primitive:
                case SegmentKind.Parsable:
                    var value = $"s[{i}]";
                    var checks = segment.Constraints.Select(c => Constraint(c, value)).ToList();
                    if (segment.Kind != SegmentKind.String)
                        checks.Add($"{segment.ParseType}.TryParse({string.Join(", ", [ParseValue(segment, value), ..ParseArguments(segment), "out _"])})");
                    if (checks.Count == 0)
                        break; //An unconstrained string: anything matches
                    var check = string.Join(" && ", checks);
                    if (segment.Optional)
                        check = $"(s.Length <= {i} || {value}.IsEmpty || {(checks.Count > 1 ? $"({check})" : check)})";
                    clauses.Add(check);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(route), segment.Kind, "Unknown segment kind");
            }
        }

        return $"static s => {string.Join(" && ", clauses)}";
    }

    /// <summary>
    /// <c>static async i => (object)(await VM.Load(int.Parse(i.Segments[1]), i.GetRequiredService&lt;Api&gt;(), i.CancellationToken))</c>
    /// </summary>
    private static string Create(RouteModel route)
    {
        var args = string.Join(", ", route.Arguments.Select(a => Argument(route, a)));
        return route.Kind switch
        {
            RouteMemberKind.Constructor =>
                $"static i => {Task}.FromResult<object>(new {route.ViewModelType}({args}))",
            RouteMemberKind.Method =>
                $"static i => {Task}.FromResult<object>({route.ViewModelType}.{route.MethodName}({args}))",
            RouteMemberKind.AsyncMethod =>
                $"static async i => (object)(await {route.ViewModelType}.{route.MethodName}({args}).ConfigureAwait(false))",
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
                return $"i.GetRequiredService<{argument.Type}>()";
            case ArgumentKind.OptionalService:
                return $"i.GetService<{argument.Type}>()";
            case ArgumentKind.Parameter:
                return $"i.GetArgument<{argument.Type}>({argument.Name.ToStringLiteral()})";
            case ArgumentKind.Query:
                return $"i.GetQuery({argument.Name.ToStringLiteral()})";
            case ArgumentKind.Segment:
                var index = argument.SegmentIndex;
                var segment = route.Segments[index];
                var value = $"i.Segments[{index}]";
                var parsed = segment.Kind switch
                {
                    SegmentKind.String => $"{value}.ToString()",
                    SegmentKind.Primitive or SegmentKind.Parsable =>
                        $"{segment.ParseType}.Parse({string.Join(", ", [ParseValue(segment, value), ..ParseArguments(segment)])})",
                    _ => throw new ArgumentOutOfRangeException(nameof(argument), segment.Kind, "Unexpected segment kind")
                };
                return segment.Optional
                    //An omitted optional segment is default(T?)
                    ? $"(i.Segments.Length <= {index} || {value}.IsEmpty ? default({argument.Type}) : {parsed})"
                    : parsed;
            default:
                throw new ArgumentOutOfRangeException(nameof(argument), argument.Kind, "Unknown argument kind");
        }
    }

    /// <summary>
    /// A call to the <c>RouteConstraints</c> method that checks a constraint, e.g. <c>RouteConstraints.Min(s[1], 1)</c>
    /// </summary>
    private static string Constraint(ConstraintModel constraint, string value)
    {
        var arguments = constraint.Name == "regex"
            ? constraint.Arguments.Select(a => a.ToStringLiteral())
            : constraint.Arguments; //Numbers, already normalized
        return $"{Constraints}.{constraint.Method}({string.Join(", ", [value, ..arguments])})";
    }

    /// <summary>
    /// The value passed to <c>Parse</c>/<c>TryParse</c>: the segment's span, unless the type only parses strings
    /// (<c>IParsable&lt;T&gt;</c> without <c>ISpanParsable&lt;T&gt;</c>)
    /// </summary>
    private static string ParseValue(SegmentModel segment, string value) =>
        segment.Kind == SegmentKind.Parsable && !segment.SpanParsable ? $"{value}.ToString()" : value;

    /// <summary>
    /// The arguments after the value for <c>Parse</c>/<c>TryParse</c> on a segment
    /// </summary>
    /// <remarks>
    /// Parsing matches ASP.NET Core's route constraints: the invariant culture, and for numbers the same
    /// <see cref="System.Globalization.NumberStyles"/> as its <c>int</c>, <c>decimal</c> and <c>double</c> constraints
    /// </remarks>
    private static string[] ParseArguments(SegmentModel segment)
    {
        if (segment.Kind == SegmentKind.Parsable)
            return [InvariantCulture];
        return segment.ParseType switch
        {
            "bool" => [], //bool.Parse is culture-invariant
            "decimal" => [$"{NumberStyles}.Number", InvariantCulture],
            "double" or "float" => [$"{NumberStyles}.Float | {NumberStyles}.AllowThousands", InvariantCulture],
            _ => [$"{NumberStyles}.Integer", InvariantCulture],
        };
    }
}
