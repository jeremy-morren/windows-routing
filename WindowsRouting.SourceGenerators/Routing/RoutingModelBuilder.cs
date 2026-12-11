using System.Collections.Immutable;
using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// Combines a project's routes and contexts. Works on models only, so it is cheap to re-run.
/// </summary>
internal static class RoutingModelBuilder
{
    public static RoutingModel Build(ImmutableArray<RouteMemberResult> members, ImmutableArray<ContextResult> contexts)
    {
        var diagnostics = new List<DiagnosticInfo>();
        foreach (var m in members)
            diagnostics.AddRange(m.Diagnostics);
        foreach (var c in contexts)
            diagnostics.AddRange(c.Diagnostics);

        //Stable order, whatever order the pipeline delivers members in
        var routes = members
            .SelectMany(m => m.Routes)
            .OrderBy(r => r.Location?.FilePath, StringComparer.Ordinal)
            .ThenBy(r => r.Location?.TextSpan.Start ?? 0)
            .ToList();

        ContextModel? context = null;
        switch (contexts.Length)
        {
            case 0:
                if (members.Length > 0)
                {
                    var first = members
                        .OrderBy(m => m.Location?.FilePath, StringComparer.Ordinal)
                        .ThenBy(m => m.Location?.TextSpan.Start ?? 0)
                        .First();
                    diagnostics.Add(DiagnosticInfo.Create(Descriptors.RoutesWithoutContext, first.Location));
                }
                break;
            case 1:
                context = contexts[0].Model;
                break;
            default:
                var names = string.Join(", ", contexts.Select(c => c.DisplayName).OrderBy(n => n, StringComparer.Ordinal));
                foreach (var c in contexts)
                    diagnostics.Add(DiagnosticInfo.Create(Descriptors.MultipleContexts, c.Location, c.DisplayName, names));
                break;
        }

        AddDuplicateRoutes(routes, diagnostics);

        if (context == null)
            return new RoutingModel(null, EquatableArray<RouteTypeSourceModel>.Empty, diagnostics.ToEquatableArray());

        var contextMembers = ContextMemberNames.For(context);
        var types = GetTypes(context, contextMembers, routes);
        return new RoutingModel(
            new RoutingContextSourceModel(context, contextMembers, types.Select(t => new RouteTypeReference(t.Method, t.Single)).ToEquatableArray()),
            types.ToEquatableArray(),
            diagnostics.ToEquatableArray());
    }

    /// <summary>
    /// Groups routes by view model type, ordered by type name, so that adding a route to one type leaves the others' files alone
    /// </summary>
    private static List<RouteTypeSourceModel> GetTypes(ContextModel context, ContextMemberNames members, List<RouteEntry> routes)
    {
        //Each type's method and count constant are named after the type, as is its file. Two types could map to
        //the same name (e.g. 'A.B_C' and 'A_B.C'), a name could be taken by the context's own members, or by another
        //type's count constant, and hint names ignore case: so make them unique
        var used = new HashSet<string>(members.All, StringComparer.OrdinalIgnoreCase)
        {
            context.Name, //A member cannot have its class's name
        };
        var types = new List<RouteTypeSourceModel>();
        foreach (var group in routes
                     .GroupBy(r => r.Route.ViewModelType, StringComparer.Ordinal)
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var name = SafeName(group.Key);
            var unique = name;
            for (var i = 2; used.Contains(unique) || used.Contains(RoutingContextWriter.CountConstant(unique)); i++)
                unique = $"{name}_{i}";
            used.Add(unique);
            used.Add(RoutingContextWriter.CountConstant(unique));

            types.Add(new RouteTypeSourceModel(
                context,
                group.Key,
                unique,
                $"{context.FullName}.{unique}.WindowsRouting.g.cs",
                group.Select(r => r.Route).ToEquatableArray()));
        }
        return types;
    }

    /// <summary>
    /// A type name as an identifier, e.g. <c>global::A.B.C</c> becomes <c>A_B_C</c>
    /// </summary>
    private static string SafeName(string typeName)
    {
        const string global = "global::";
        if (typeName.StartsWith(global, StringComparison.Ordinal))
            typeName = typeName.Substring(global.Length);
        var chars = typeName.Select(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' ? c : '_');
        return new string(chars.ToArray());
    }

    /// <summary>
    /// Reports each route that matches the same paths as an earlier one
    /// </summary>
    private static void AddDuplicateRoutes(List<RouteEntry> routes, List<DiagnosticInfo> diagnostics)
    {
        var seen = new Dictionary<string, RouteModel>(StringComparer.Ordinal);
        foreach (var (route, location) in routes)
        {
            foreach (var key in route.GetMatchKeys())
            {
                if (seen.TryGetValue(key, out var other))
                {
                    diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateRoute, location,
                        route.Template, route.MemberDisplay, other.Template, other.MemberDisplay));
                    break;
                }
            }
            foreach (var key in route.GetMatchKeys())
            {
                if (!seen.ContainsKey(key))
                    seen.Add(key, route);
            }
        }
    }
}
