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
| A route segment | `{name}`, `{name:constraint}`, or `{name?}` for an optional last segment. `string`, primitives, `IParsable<T>` and `[StronglyTypedId]` types. Optional segments need a nullable type. |
| The query string | `[FromLoaderQuery]` or `[FromLoaderQuery("key")]` on a `string` |
| The service provider | `[FromServices]`: required (`GetRequiredService`), or optional (`GetService`, `null` if not registered) on a nullable class or interface, e.g. `ILogger? logger` |
| A `CreateViewModel` argument | `[FromParameters]` |
| The cancellation token | `CancellationToken` |

`[FromParameters]` arguments are strongly typed: `CreateViewModel<T1, ..., T8>` binds each parameter to the
argument whose declared type is exactly the parameter type. A parameter of type `IWindow` is bound by
`CreateViewModel<IWindow>(..., window, ...)`; `CreateViewModel<Window>` does not bind it. A route may take up
to 8 such parameters, each of a different type. Arguments a route does not use are ignored.

A route member, its view model or its parameter types may be `[Obsolete]`: the generated code disables the
obsolete warnings (CS0612, CS0618, and any custom `DiagnosticId`), so the route still builds without warnings.

## Route matching

Routes match as ASP.NET Core endpoint routing does, with one difference: a parameter's type is a constraint.

### Constraints

A parameter segment may have ASP.NET Core's built-in constraints, chained and combined with optional segments:
`{id:int}`, `{id:min(1):max(100)}`, `{code:length(2,4)?}`.

| Constraint | Matches |
|---|---|
| `int`, `long`, `bool`, `decimal`, `double`, `float`, `datetime`, `guid` | A value of that type, in the invariant culture |
| `alpha` | Only the letters a-z, any case |
| `required` | Not empty |
| `minlength(n)`, `maxlength(n)`, `length(n)`, `length(min,max)` | A value of that many characters |
| `min(n)`, `max(n)`, `range(min,max)` | An integer in that range |
| `regex(expression)` | A regular expression, ignoring case. Not anchored: use `^` and `$`. Braces may be doubled, as ASP.NET Core requires: `regex(^\d{{3}}$)` |
| `file`, `nonfile` | A value that looks like a file name (a dot followed by other characters), or does not |

Unlike ASP.NET Core, a parameter whose type is not `string` is constrained by its type, with no `:constraint`:
`{id}` bound to an `int` only matches integers, as `{id:int}` would. Parsing uses the invariant culture.

Explicit constraints add to the type. A type constraint can narrow a `string` or an `IParsable<T>` type
(`{id:int}` bound to an `OrderId` must be an `int` and parse as an `OrderId`), but on a parameter that is one
of the constraint types it must name that type: `{id:guid}` on an `int` is an error (WR3021). Unknown
constraints and invalid arguments are errors too (WR3019, WR3020). Custom constraints, default values
(`{id=5}`) and catch-all parameters (`{*rest}`) are not supported.

### Precedence

When several routes match a path, the most specific wins, using ASP.NET Core's route precedence. Templates are
compared segment by segment, left to right, and the first segment that differs decides: a literal beats a
constrained parameter (explicit or inferred from its type), which beats an unconstrained `string` parameter.
A template that ends where the other continues is the more specific, so `Search` beats `Search/{page?}`.

So `Items/new` goes to the literal route, `Items/5` to `Items/{id}` on an `int`, and `Items/abc` to
`Items/{name}` on a `string`. If the most specific matching routes are equally specific (e.g. `{id:int}` and
`{id:min(1)}` both matching `5`, or the same route in two projects' contexts), the router throws an
`AmbiguousMatchException` listing them, as ASP.NET Core does. A path no route matches is logged, and returns `null`.

### Duplicate routes

Literal segments match case-insensitively. Two routes that would match exactly the same paths are a
compile-time error (WR3017). Parameters are the same when they make the same checks: the parameter type
(nullable or not) and the constraints, in any order. `{id:int}` on a `string` is the same as `{id}` on an
`int`. Parameter names do not matter. A route ending in an optional segment is checked both with and without it.
Routes that differ only in parameter type or constraints (e.g. `Items/{id}` as an `int` and `Items/{name}` as a
`string`) are allowed: precedence picks between them.

### Spans

Matching allocates nothing per route. The path is split once into `RouteSegments`, slices of one buffer (the path
itself, unless a segment is URL-encoded), and each route's generated matcher works on those spans: literals compare
with `MemoryExtensions.Equals`, and values parse with the span overloads of `TryParse`. A type that implements only
`IParsable<T>`, not `ISpanParsable<T>`, is parsed from a string; so is a `[StronglyTypedId]` type, whose interfaces
the routing generator cannot see. Arguments are parsed from spans too; `string` arguments are the only copies.

The generated code uses the span overloads, so it needs .NET (not .NET Framework).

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
* Each view model type's routes are generated in their own file, as a method on the routing context, so editing a
  route rewrites only that type's file. Each type's file also declares its number of routes as a constant; the
  context's own file sums those constants (at compile time) for the capacity of its route list, and calls the
  methods. So it changes only when a type gains or loses all its routes.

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
| `WindowsRouting` | Attributes and router (netstandard2.0, and net8.0 for span parsing). Packs as `WindowsRouting`, with the generator in `analyzers/dotnet/cs`. |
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
* Numbers in route segments are parsed with the invariant culture, not the current culture.
* An ambiguous path throws `AmbiguousMatchException`.
