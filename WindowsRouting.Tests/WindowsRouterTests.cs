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
        Func<string[], bool> matches,
        RouteSegmentKind[] segments,
        Func<RouteInvocation, object>? create = null) =>
        new(typeof(object),
            template,
            "Load",
            [],
            [],
            segments,
            matches,
            i => Task.FromResult(create?.Invoke(i) ?? template));

    private static readonly WindowsRoute ItemById = Route("Items/{id}",
        s => s.Length == 2 && s[0] == "Items" && int.TryParse(s[1], out _),
        [RouteSegmentKind.Literal, RouteSegmentKind.TypedParameter]);

    private static readonly WindowsRoute ItemByName = Route("Items/{name}",
        s => s.Length == 2 && s[0] == "Items",
        [RouteSegmentKind.Literal, RouteSegmentKind.StringParameter]);

    private static readonly WindowsRoute NewItem = Route("Items/new",
        s => s.Length == 2 && s[0] == "Items" && s[1] == "new",
        [RouteSegmentKind.Literal, RouteSegmentKind.Literal]);

    private static readonly WindowsRoute Catchall = Route("{page}",
        s => s.Length == 1,
        [RouteSegmentKind.StringParameter]);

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
        var other = Route("Items/{key}", s => s.Length == 2, [RouteSegmentKind.Literal, RouteSegmentKind.StringParameter]);
        var router = new WindowsRouter(new Context(ItemByName, other));
        (await Create(router, "Items/abc")).ShouldBeNull();
        router.GetViewModelType("Items/abc").ShouldBeNull();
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
    public void ParsesPath(string path, string[] segments, string? q)
    {
        WindowsRouter.ParsePath(path, out var actual, out var query);
        actual.ShouldBe(segments);
        query["q"].ShouldBe(q);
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
