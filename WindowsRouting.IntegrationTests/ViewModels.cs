using System.Diagnostics.CodeAnalysis;

namespace WindowsRouting.IntegrationTests;

[WindowsRoutingContext]
public partial class TestRoutes;

public interface IWindow;

public sealed class Window : IWindow;

public sealed record DialogOptions(string Title);

public sealed class ItemStore
{
    public string Name(int id) => $"Item {id}";
}

public readonly record struct OrderId(int Value) : IParsable<OrderId>
{
    public static OrderId Parse(string s, IFormatProvider? provider) =>
        TryParse(s, provider, out var result) ? result : throw new FormatException();

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out OrderId result)
    {
        result = default;
        if (s == null || !s.StartsWith("ORD-") || !int.TryParse(s.AsSpan(4), provider, out var value))
            return false;
        result = new OrderId(value);
        return true;
    }
}

/// <summary>
/// Constructor route, with a service
/// </summary>
public class ItemViewModel
{
    [LoaderRoute("Items/{id}")]
    public ItemViewModel(int id, [FromServices] ItemStore store)
    {
        Name = store.Name(id);
    }

    public string Name { get; }
}

/// <summary>
/// Synchronous static method route: a string at the same position as <see cref="ItemViewModel"/>'s int
/// </summary>
public class ItemByNameViewModel
{
    private ItemByNameViewModel(string name) => Name = name;

    public string Name { get; }

    [LoaderRoute("Items/{name}")]
    public static ItemByNameViewModel Load(string name) => new(name);
}

/// <summary>
/// Literal route that takes an interface argument
/// </summary>
public class NewItemViewModel
{
    [LoaderRoute("Items/new")]
    public NewItemViewModel([FromParameters] IWindow window)
    {
        Window = window;
    }

    public IWindow Window { get; }
}

/// <summary>
/// Async static method route, with an optional segment, the query string and a cancellation token
/// </summary>
public class SearchViewModel
{
    private SearchViewModel(int? page, string? query) => (Page, Query) = (page, query);

    public int? Page { get; }
    public string? Query { get; }

    [LoaderRoute("Search/{page?}")]
    internal static async Task<SearchViewModel> LoadAsync(int? page, [FromLoaderQuery("q")] string? query, CancellationToken ct)
    {
        await Task.Delay(1, ct);
        return new SearchViewModel(page, query);
    }
}

/// <summary>
/// Several arguments, and an IParsable segment
/// </summary>
public class OrderViewModel
{
    [LoaderRoute("Orders/{id}")]
    [LoaderRoute("Orders/{id}/Dialog")]
    public OrderViewModel(OrderId id, [FromParameters] IWindow owner, [FromParameters] DialogOptions options)
    {
        Id = id;
        Owner = owner;
        Options = options;
    }

    public OrderId Id { get; }
    public IWindow Owner { get; }
    public DialogOptions Options { get; }
}

/// <summary>
/// The view model factory generator, side by side with routes
/// </summary>
[ReactiveFactory(typeof(ItemViewModel))]
public partial class TestViewModelFactory;
