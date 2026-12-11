using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace WindowsRouting.Tests;

public class WindowsRouterTests
{
    private static readonly IServiceProvider Services = new ServiceCollection().BuildServiceProvider();

    private interface IWindow;

    private sealed class Window : IWindow;

    private sealed class Context(params IWindowsRoute[] routes) : IWindowsRoutingContext
    {
        public IReadOnlyList<IWindowsRoute> Routes { get; } = routes;
    }

    private sealed class OtherContext(params IWindowsRoute[] routes) : IWindowsRoutingContext
    {
        public IReadOnlyList<IWindowsRoute> Routes { get; } = routes;
    }

    /// <summary>
    /// A route whose view model is its template, or what <paramref name="create"/> returns
    /// </summary>
    private static WindowsRoute Route(string template,
        RouteMatcher matches,
        RouteSegmentKind[] segments,
        Func<RouteInvocation, object>? create = null) =>
        new(typeof(object),
            template,
            static () => typeof(object).GetConstructor(Type.EmptyTypes),
            [],
            segments,
            matches,
            i => Task.FromResult(create?.Invoke(i) ?? template));

    private static readonly WindowsRoute ItemById = Route("Items/{id}",
        s => s.Length == 2 && s[0] is "Items" && int.TryParse(s[1], out _),
        [RouteSegmentKind.Literal, RouteSegmentKind.ConstrainedParameter]);

    private static readonly WindowsRoute ItemByName = Route("Items/{name}",
        s => s.Length == 2 && s[0] is "Items",
        [RouteSegmentKind.Literal, RouteSegmentKind.Parameter]);

    private static readonly WindowsRoute NewItem = Route("Items/new",
        s => s.Length == 2 && s[0] is "Items" && s[1] is "new",
        [RouteSegmentKind.Literal, RouteSegmentKind.Literal]);

    private static readonly WindowsRoute Catchall = Route("{page}",
        s => s.Length == 1,
        [RouteSegmentKind.Parameter]);

    private static async Task<object?> Create(WindowsRouter router, string path) =>
        (await router.CreateViewModel(path, Services, default))?.ViewModel;

    [Theory]
    [InlineData("Items/5", "Items/{id}")]
    [InlineData("Items/abc", "Items/{name}")]
    [InlineData("Items/new", "Items/new")]
    [InlineData("Items", "{page}")]
    public async Task MostSpecificRouteWins(string path, string expected)
    {
        //Routes split across contexts, in reverse order of specificity
        var router = new WindowsRouter(new Context(Catchall, ItemByName), new OtherContext(ItemById, NewItem));
        (await Create(router, path)).ShouldBe(expected);
        router.Match(path)!.Template.ShouldBe(expected);
    }

    [Fact]
    public async Task EquallySpecificRoutesAreAmbiguous()
    {
        //As ASP.NET Core's DefaultEndpointSelector: an AmbiguousMatchException listing the matches
        var other = Route("Items/{key}", s => s.Length == 2, [RouteSegmentKind.Literal, RouteSegmentKind.Parameter]);
        var router = new WindowsRouter(new Context(ItemByName, other, Catchall));

        var e = await Should.ThrowAsync<AmbiguousMatchException>(() => Create(router, "Items/abc"));
        e.Message.ShouldContain("Items/{name}");
        e.Message.ShouldContain("Items/{key}");
        Should.Throw<AmbiguousMatchException>(() => router.Match("Items/abc"));
        Should.Throw<AmbiguousMatchException>(() => router.GetViewModelType("Items/abc"));
    }

    [Fact]
    public void AmbiguityOnlyAmongTheMostSpecific()
    {
        //Equally specific routes below the winner are not ambiguous
        var other = Route("Items/{key}", s => s.Length == 2, [RouteSegmentKind.Literal, RouteSegmentKind.Parameter]);
        var router = new WindowsRouter(new Context(ItemByName, other, ItemById));
        router.Match("Items/5").ShouldBe(ItemById);
    }

    /// <summary>
    /// The first segment that differs decides, as in ASP.NET Core's route precedence,
    /// even when the loser has more literals after it
    /// </summary>
    [Theory]
    [InlineData(new[] { RouteSegmentKind.Literal, RouteSegmentKind.Parameter, RouteSegmentKind.Parameter },
        new[] { RouteSegmentKind.Parameter, RouteSegmentKind.Literal, RouteSegmentKind.Literal })]
    [InlineData(new[] { RouteSegmentKind.Literal, RouteSegmentKind.ConstrainedParameter },
        new[] { RouteSegmentKind.Literal, RouteSegmentKind.Parameter })]
    [InlineData(new[] { RouteSegmentKind.ConstrainedParameter, RouteSegmentKind.Parameter },
        new[] { RouteSegmentKind.Parameter, RouteSegmentKind.ConstrainedParameter })]
    [InlineData(new[] { RouteSegmentKind.Literal }, new[] { RouteSegmentKind.Literal, RouteSegmentKind.ConstrainedParameter })]
    [InlineData(new[] { RouteSegmentKind.Literal }, new[] { RouteSegmentKind.Literal, RouteSegmentKind.Literal })]
    public void FirstDifferingSegmentDecides(RouteSegmentKind[] winner, RouteSegmentKind[] loser)
    {
        var w = Route("Winner", _ => true, winner);
        var l = Route("Loser", _ => true, loser);
        WindowsRouter.CompareSpecificity(w, l).ShouldBeLessThan(0);
        WindowsRouter.CompareSpecificity(l, w).ShouldBeGreaterThan(0);
        new WindowsRouter(new Context(l, w)).Match("any").ShouldBe(w);
    }

    [Fact]
    public void OmittedOptionalSegmentLosesToShorterRoute()
    {
        //Search/{page?} and Search in different contexts: Search is the more specific, as in ASP.NET Core
        var search = Route("Search", s => s is ["Search"], [RouteSegmentKind.Literal]);
        var paged = Route("Search/{page?}", s => s.Length is 1 or 2 && s[0] is "Search",
            [RouteSegmentKind.Literal, RouteSegmentKind.ConstrainedParameter]);
        var router = new WindowsRouter(new Context(paged), new OtherContext(search));
        router.Match("Search").ShouldBe(search);
        router.Match("Search/2").ShouldBe(paged);
    }

    [Fact]
    public async Task NoMatchReturnsNull()
    {
        var router = new WindowsRouter(new Context(ItemById));
        (await Create(router, "Other/5")).ShouldBeNull();
    }

    [Theory]
    [InlineData("Items/a%20b/", new[] { "Items", "a b" }, null)]
    [InlineData("/Items/5?q=x&r=y", new[] { "Items", "5" }, "x")]
    [InlineData("", new[] { "" }, null)]
    [InlineData("Items/a%2Fb/c+d", new[] { "Items", "a/b", "c d" }, null)]
    [InlineData("A//B", new[] { "A", "", "B" }, null)]
    public void ParsesPath(string path, string[] segments, string? q)
    {
        var absolute = WindowsRouter.GetAbsolutePath(path, out var query);
        var bounds = new int[2 * WindowsRouter.CountSegments(absolute)];
        var actual = new RouteSegments(WindowsRouter.SplitPath(absolute, bounds).AsSpan(), bounds);

        var parsed = new string[actual.Length];
        for (var i = 0; i < parsed.Length; i++)
            parsed[i] = actual[i].ToString();
        parsed.ShouldBe(segments);
        System.Web.HttpUtility.ParseQueryString(query)["q"].ShouldBe(q);
    }

    [Fact]
    public void UnencodedPathIsNotCopied()
    {
        var absolute = WindowsRouter.GetAbsolutePath("Items/5", out _);
        WindowsRouter.SplitPath(absolute, new int[4]).ShouldBeSameAs(absolute);
    }

    [Fact]
    public async Task ResultDescribesRoute()
    {
        var router = new WindowsRouter(new Context(ItemById));
        var result = await router.CreateViewModel("Items/5", Services, default);
        result.ShouldNotBeNull();
        result.Path.ShouldBe("Items/5");
        result.Route.ShouldBe(ItemById);
        result.ViewModel.ShouldBe("Items/{id}");
    }

    #region Arguments

    private static readonly WindowsRoute WindowRoute = Route("Window",
        s => s is ["Window"],
        [RouteSegmentKind.Literal],
        i => i.GetArgument<IWindow>("window"));

    [Fact]
    public async Task ArgumentIsMatchedByDeclaredType()
    {
        var router = new WindowsRouter(new Context(WindowRoute));
        var window = new Window();
        var result = await router.CreateViewModel<IWindow>("Window", Services, window, default);
        result!.ViewModel.ShouldBeSameAs(window);
    }

    [Fact]
    public async Task ArgumentOfRuntimeTypeIsNotMatched()
    {
        //Declared as Window, not IWindow: arguments are matched exactly, not by assignability
        var router = new WindowsRouter(new Context(WindowRoute));
        var e = await Should.ThrowAsync<InvalidOperationException>(() =>
            router.CreateViewModel("Window", Services, new Window(), default));
        e.Message.ShouldContain("CreateViewModel<IWindow>");
    }

    [Fact]
    public async Task MissingArgumentThrows()
    {
        var router = new WindowsRouter(new Context(WindowRoute));
        var e = await Should.ThrowAsync<InvalidOperationException>(() => router.CreateViewModel("Window", Services, default));
        e.Message.ShouldContain("no arguments were supplied");
    }

    [Fact]
    public async Task UnusedArgumentsAreIgnored()
    {
        var router = new WindowsRouter(new Context(WindowRoute));
        var window = new Window();
        var result = await router.CreateViewModel<int, IWindow, string>("Window", Services, 1, window, "unused", default);
        result!.ViewModel.ShouldBeSameAs(window);
    }

    [Fact]
    public async Task EightArguments()
    {
        var route = Route("All", s => s is ["All"], [RouteSegmentKind.Literal], i =>
            (i.GetArgument<int>("a"), i.GetArgument<long>("b"), i.GetArgument<short>("c"), i.GetArgument<byte>("d"),
                i.GetArgument<string>("e"), i.GetArgument<char>("f"), i.GetArgument<bool>("g"), i.GetArgument<IWindow?>("h")));
        var router = new WindowsRouter(new Context(route));
        var result = await router.CreateViewModel<int, long, short, byte, string, char, bool, IWindow?>(
            "All", Services, 1, 2, 3, 4, "5", '6', true, null, default);
        result!.ViewModel.ShouldBe((1, 2L, (short)3, (byte)4, "5", '6', true, (IWindow?)null));
    }

    [Fact]
    public async Task DuplicateArgumentTypesThrow()
    {
        var router = new WindowsRouter(new Context(WindowRoute));
        await Should.ThrowAsync<ArgumentException>(() =>
            router.CreateViewModel<IWindow, IWindow>("Window", Services, new Window(), new Window(), default));
    }

    #endregion

    [Fact]
    public void SameContextTwiceThrows()
    {
        Should.Throw<ArgumentException>(() => new WindowsRouter(new Context(), new Context()));
    }

    [Fact]
    public void AddWindowsRoutingRegistersRouter()
    {
        var services = new ServiceCollection().AddWindowsRouting(new Context(ItemById)).BuildServiceProvider();
        var router = services.GetRequiredService<WindowsRouter>();
        router.Routes.ShouldBe([ItemById]);
        services.GetRequiredService<WindowsRouter>().ShouldBeSameAs(router);
    }
}
