using System.Globalization;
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
            "Orders/{id}/Dialog",
            "Prices/{amount}",
            "Legacy",
            "Legacy/{id}",
            "Codes/{number:range(1,10)}",
            "Codes/{code:regex(^[a-z]{{3}}$)}",
            "Codes/{code}",
            "Codes/{id:int}/Parsable"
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

    [Theory]
    [InlineData("Prices/1.5", "1.5")]
    [InlineData("Prices/1,000.25", "1000.25")]
    public async Task NumbersAreParsedWithInvariantCulture(string path, string expected)
    {
        //In de-DE, '.' is the thousands separator and ',' the decimal point
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            (await Create<PriceViewModel>(path)).Amount.ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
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
        vm.Audit.ShouldBeNull(); //Nullable service, not registered
    }

    [Fact]
    public async Task NullableServiceIsResolvedWhenRegistered()
    {
        var audit = new AuditLog();
        var services = new ServiceCollection().AddSingleton<IAuditLog>(audit).BuildServiceProvider();
        var result = await Router.CreateViewModel("Search", services, default);
        result!.ViewModel.ShouldBeOfType<SearchViewModel>().Audit.ShouldBeSameAs(audit);
    }

    private sealed class AuditLog : IAuditLog;

    [Theory]
    [InlineData("Codes/5", "range", "5")]
    [InlineData("Codes/10", "range", "10")]
    [InlineData("Codes/11", "any", "11")] //Out of range
    [InlineData("Codes/abc", "regex", "abc")]
    [InlineData("Codes/ABC", "regex", "ABC")] //Regex ignores case
    [InlineData("Codes/abcd", "any", "abcd")]
    [InlineData("Codes/7/Parsable", "parsable", "7")]
    public async Task ConstrainedRoutesBeatUnconstrained(string path, string kind, string code)
    {
        var vm = await Create<CodeViewModel>(path);
        vm.Kind.ShouldBe(kind);
        vm.Code.ShouldBe(code);
    }

    [Fact]
    public async Task ConstraintNarrowsParsableType()
    {
        //OrderNumber.TryParse accepts 'abc', the :int constraint does not
        (await Router.CreateViewModel("Codes/abc/Parsable", _services, default)).ShouldBeNull();
    }

    [Fact]
    public void ConstraintsMakeSegmentsConstrained()
    {
        var routes = ((IWindowsRoutingContext)new TestRoutes()).Routes.ToDictionary(r => r.Template);
        routes["Codes/{code:regex(^[a-z]{{3}}$)}"].Segments.ShouldBe([RouteSegmentKind.Literal, RouteSegmentKind.ConstrainedParameter]);
        routes["Codes/{code}"].Segments.ShouldBe([RouteSegmentKind.Literal, RouteSegmentKind.Parameter]);
        routes["Items/{id}"].Segments.ShouldBe([RouteSegmentKind.Literal, RouteSegmentKind.ConstrainedParameter]);
    }

    [Theory]
    [InlineData("Legacy")]
    [InlineData("Legacy/5")]
    public async Task ObsoleteRoutesWork(string path)
    {
#pragma warning disable WRTEST001
        (await Router.CreateViewModel(path, _services, default))!.ViewModel.ShouldBeOfType<LegacyViewModel>();
#pragma warning restore WRTEST001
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
