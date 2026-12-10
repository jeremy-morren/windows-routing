using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace WindowsRouting.IntegrationTests;

public class GeneratedRoutingTests
{
    private readonly IServiceProvider _services = new ServiceCollection()
        .AddSingleton<ItemStore>()
        .AddWindowsRouting(new TestRoutes())
        .AddTransient<TestViewModelFactory>()
        .BuildServiceProvider();

    private WindowsRouter Router => _services.GetRequiredService<WindowsRouter>();

    private async Task<T> Create<T>(string path)
    {
        var result = await Router.CreateViewModel(path, _services, default);
        result.ShouldNotBeNull();
        return result.ViewModel.ShouldBeOfType<T>();
    }

    [Fact]
    public void ContextHasEveryRoute()
    {
        IWindowsRoutingContext context = new TestRoutes();
        context.Routes.Select(r => r.Template).ShouldBe(
        [
            "Items/{id}",
            "Items/{name}",
            "Items/new",
            "Search/{page?}",
            "Orders/{id}",
            "Orders/{id}/Dialog"
        ], ignoreOrder: true);
    }

    [Fact]
    public void RoutesDescribeTheirMembers()
    {
        var routes = ((IWindowsRoutingContext)new TestRoutes()).Routes.ToDictionary(r => r.Template);

        routes["Items/{id}"].Member.ShouldBe(typeof(ItemViewModel).GetConstructors().Single());
        routes["Items/{name}"].Member.Name.ShouldBe(nameof(ItemByNameViewModel.Load));
        routes["Search/{page?}"].Member.Name.ShouldBe(nameof(SearchViewModel.LoadAsync)); //internal
        routes["Orders/{id}"].ParameterTypes.ShouldBe([typeof(IWindow), typeof(DialogOptions)]);
        routes["Items/new"].Segments.ShouldBe([RouteSegmentKind.Literal, RouteSegmentKind.Literal]);
    }

    [Fact]
    public async Task ConstructorRouteWithService()
    {
        (await Create<ItemViewModel>("Items/5")).Name.ShouldBe("Item 5");
    }

    [Fact]
    public async Task StringRouteAtSamePositionAsInt()
    {
        (await Create<ItemByNameViewModel>("items/widget")).Name.ShouldBe("widget");
    }

    [Fact]
    public async Task LiteralBeatsParameters()
    {
        var window = new Window();
        var result = await Router.CreateViewModel<IWindow>("Items/new", _services, window, default);
        result!.ViewModel.ShouldBeOfType<NewItemViewModel>().Window.ShouldBeSameAs(window);
    }

    [Theory]
    [InlineData("Search", null, null)]
    [InlineData("Search/", null, null)]
    [InlineData("Search/3", 3, null)]
    [InlineData("Search/3?q=red%20pipe", 3, "red pipe")]
    public async Task OptionalSegmentAndQuery(string path, int? page, string? query)
    {
        var vm = await Create<SearchViewModel>(path);
        vm.Page.ShouldBe(page);
        vm.Query.ShouldBe(query);
    }

    [Fact]
    public async Task InvalidTypedSegmentDoesNotMatch()
    {
        //Not an int, so not Search/{page?}
        (await Router.CreateViewModel("Search/abc", _services, default)).ShouldBeNull();
    }

    [Theory]
    [InlineData("Orders/ORD-7")]
    [InlineData("Orders/ORD-7/Dialog")]
    public async Task ParsableSegmentWithArguments(string path)
    {
        var window = new Window();
        var options = new DialogOptions("Order");
        var result = await Router.CreateViewModel<DialogOptions, IWindow>(path, _services, options, window, default);
        var vm = result!.ViewModel.ShouldBeOfType<OrderViewModel>();
        vm.Id.ShouldBe(new OrderId(7));
        vm.Owner.ShouldBeSameAs(window);
        vm.Options.ShouldBeSameAs(options);
    }

    [Fact]
    public async Task ArgumentsAreMatchedByDeclaredType()
    {
        //Window, not IWindow
        await Should.ThrowAsync<InvalidOperationException>(() =>
            Router.CreateViewModel("Items/new", _services, new Window(), default));
    }

    [Fact]
    public void GetViewModelType()
    {
        Router.GetViewModelType("Items/5").ShouldBe(typeof(ItemViewModel));
        Router.GetViewModelType("Items/new").ShouldBe(typeof(NewItemViewModel));
        Router.GetViewModelType("Nowhere").ShouldBeNull();
    }

    [Fact]
    public void FactoryGeneratorRunsAlongside()
    {
        var factory = _services.GetRequiredService<TestViewModelFactory>();
        factory.ItemViewModel(9).Name.ShouldBe("Item 9");
    }
}
