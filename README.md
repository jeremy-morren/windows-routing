# WindowsRouting

Compile-time routing for Windows (WPF / ReactiveUI) view models. Routes are declared on constructors and
static methods, collected by a source generator into one routing context per project, and resolved by a
`WindowsRouter` built from those contexts: no reflection-based discovery, and route conflicts are build errors.

The package also contains the `[ReactiveFactory]` view model factory generator.

## Getting started

Declare the project's routing context: one non-generic, top-level `partial class` per project.

```csharp
[WindowsRoutingContext]
public partial class BusinessRoutes;
```

Declare routes on constructors or static methods of the view model they create:

```csharp
public class ColourViewModel
{
    // Constructor route
    [LoaderRoute("Colours/{id}")]
    public ColourViewModel(ColourId id, [FromServices] ApiClient api, [FromParameters] IWindow owner) { ... }

    // Static method route: returns the view model, or a Task of it
    [LoaderRoute("Colours/new")]
    public static async Task<ColourViewModel> CreateAsync([FromServices] ApiClient api, CancellationToken ct) { ... }
}
```

Build a router from every project's context, and create view models from paths:

```csharp
services.AddWindowsRouting(new BusinessRoutes(), new SidRoutes());

var router = services.GetRequiredService<WindowsRouter>();
var result = await router.CreateViewModel<IWindow>("Colours/5?tab=2", serviceProvider, window, ct);
```

## Parameters

Each parameter of a route member is bound from exactly one of:

| Source | Declared as |
|---|---|
| A route segment | `{name}`, or `{name?}` for an optional last segment. `string`, primitives, `IParsable<T>` and `[StronglyTypedId]` types. Optional segments need a nullable type. |
| The query string | `[FromLoaderQuery]` or `[FromLoaderQuery("key")]` on a `string` |
| The service provider | `[FromServices]` |
| A `CreateViewModel` argument | `[FromParameters]` |
| The cancellation token | `CancellationToken` |

`[FromParameters]` arguments are strongly typed: `CreateViewModel<T1, ..., T8>` binds each parameter to the
argument whose declared type is exactly the parameter type. A parameter of type `IWindow` is bound by
`CreateViewModel<IWindow>(..., window, ...)`; `CreateViewModel<Window>` does not bind it. A route may take up
to 8 such parameters, each of a different type. Arguments a route does not use are ignored.

## Route matching

Literal segments match case-insensitively. Two routes that could match the same paths are a compile-time error
(WR3017). Routes are the same when every segment is the same: equal literals, or parameters of the same type
(nullable or not). Parameter names do not matter. A route ending in an optional segment is checked both with
and without it.

Routes that differ only in parameter type (e.g. `Items/{id}` as an `int` and `Items/{name}` as a `string`) are
allowed. At runtime the most specific matching route wins, comparing segments left to right: a literal beats a
typed parameter, which beats a string parameter. `Items/5` goes to the `int` route, `Items/abc` to the `string`
one. If two routes are equally specific (e.g. an `int` and a `long` at the same position, or the same route in
two projects' contexts), the path is ambiguous and the router logs an error and returns `null`.

## Diagnostics

| Range | Area |
|---|---|
| WR0xxx | Unexpected generator errors |
| WR1xxx | `[ReactiveFactory]` view model factories |
| WR2xxx | `[WindowsRoutingContext]`: missing, duplicated or invalid contexts |
| WR3xxx | `[LoaderRoute]`: member signatures, parameters, templates and duplicate routes |

The full list is in [AnalyzerReleases.Unshipped.md](WindowsRouting.SourceGenerators/AnalyzerReleases.Unshipped.md).
On release, move its entries to `AnalyzerReleases.Shipped.md` under a `## Release x.y.z` heading.

## IDE performance

Both generators are incremental and built not to slow down typing:

* Candidates are found with `ForAttributeWithMetadataName`, from syntax alone.
* Symbols are read once per changed member and turned into equatable models that hold no symbols, syntax or
  compilations, so unchanged members are cached.
* Generated source comes from location-free models: typing inside a method body, which moves every declaration
  below it, does not rewrite the generated files. Diagnostics, which carry locations, are a separate output.

`IncrementalGenerationTests` checks all of this for each pipeline step.

## Consuming from source

A repository that vendors this one (e.g. as a git submodule) can reference the projects directly instead of the
package:

```xml
<Import Project="path/to/WindowsRouting.ProjectReference.props" />
```

## Repository layout

| Project | |
|---|---|
| `WindowsRouting` | Attributes and router (netstandard2.0). Packs as `WindowsRouting`, with the generator in `analyzers/dotnet/cs`. |
| `WindowsRouting.SourceGenerators` | The source generators (netstandard2.0, Roslyn 4.8+). |
| `WindowsRouting.Tests` | Generator snapshot, diagnostic and caching tests; router tests. |
| `WindowsRouting.IntegrationTests` | Consumes the generator via `WindowsRouting.ProjectReference.props` and runs the generated code. |

```powershell
dotnet test WindowsRouting.slnx
./Publish.ps1
```

## Migrating from ReactiveInjection

* `using ReactiveInjection;` / `using ReactiveInjection.Loader;` become `using WindowsRouting;`, and
  `ReactiveInjection.ProjectReference.props` becomes `WindowsRouting.ProjectReference.props`.
* Add one `[WindowsRoutingContext] partial class` to each project that declares routes (WR2004 warns where one is missing).
* `AddReactiveLoaderService()` (which scanned loaded assemblies) becomes `AddWindowsRouting(contexts...)`.
* `ReactiveLoaderService.Load(path, [window], ct)` becomes `WindowsRouter.CreateViewModel<IWindow>(path, services, window, ct)`;
  `LoadedViewModel` becomes `RoutedViewModel`, and its `Loader.Method` / `Loader.RouteTemplate` become `Route.Member` / `Route.Template`.
* Diagnostic IDs moved from `RI1xxx` to `WRxxxx`.
