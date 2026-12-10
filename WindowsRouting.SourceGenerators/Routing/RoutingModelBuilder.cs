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

        var source = context == null
            ? null
            : new RoutingSourceModel(context, routes.Select(r => r.Route).ToEquatableArray());
        return new RoutingModel(source, diagnostics.ToEquatableArray());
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
