using System.Diagnostics.CodeAnalysis;

namespace WindowsRouting.IntegrationTests;

[WindowsRoutingContext]
public partial class TestRoutes;

public interface IWindow;

public sealed class Window : IWindow;

public sealed record DialogOptions(string Title);

/// <summary>
/// Never registered: a nullable <see cref="FromServicesAttribute"/> parameter of this type is null
/// </summary>
public interface IAuditLog;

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
    private SearchViewModel(int? page, string? query, IAuditLog? audit) => (Page, Query, Audit) = (page, query, audit);

    public int? Page { get; }
    public string? Query { get; }
    public IAuditLog? Audit { get; }

    [LoaderRoute("Search/{page?}")]
    internal static async Task<SearchViewModel> LoadAsync(int? page,
        [FromLoaderQuery("q")] string? query,
        [FromServices] IAuditLog? audit,
        CancellationToken ct)
    {
        await Task.Delay(1, ct);
        return new SearchViewModel(page, query, audit);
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
/// A decimal segment, which is parsed with the invariant culture
/// </summary>
public class PriceViewModel
{
    [LoaderRoute("Prices/{amount}")]
    public PriceViewModel(decimal amount) => Amount = amount;

    public decimal Amount { get; }
}

/// <summary>
/// Explicit constraints: <c>Codes/5</c> goes to the range, <c>Codes/abc</c> to the regex, anything else to the plain string
/// </summary>
public class CodeViewModel
{
    private CodeViewModel(string kind, string code) => (Kind, Code) = (kind, code);

    public string Kind { get; }
    public string Code { get; }

    [LoaderRoute("Codes/{number:range(1,10)}")]
    public static CodeViewModel Number(int number) => new("range", number.ToString(System.Globalization.CultureInfo.InvariantCulture));

    [LoaderRoute("Codes/{code:regex(^[a-z]{{3}}$)}")]
    public static CodeViewModel Short(string code) => new("regex", code);

    [LoaderRoute("Codes/{code}")]
    public static CodeViewModel Any(string code) => new("any", code);

    [LoaderRoute("Codes/{id:int}/Parsable")]
    public static CodeViewModel Parsable(OrderNumber id) => new("parsable", id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
}

/// <summary>
/// An <see cref="IParsable{TSelf}"/> type, narrowed by an <c>:int</c> constraint
/// </summary>
public readonly record struct OrderNumber(int Value) : IParsable<OrderNumber>
{
    public static OrderNumber Parse(string s, IFormatProvider? provider) => new(int.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out OrderNumber result)
    {
        //Accepts anything: only the :int constraint stops 'abc'
        result = new OrderNumber(int.TryParse(s, provider, out var value) ? value : -1);
        return true;
    }
}

/// <summary>
/// Obsolete routes still work, without warnings from the generated code (the build treats warnings as errors)
/// </summary>
[Obsolete("Legacy view model", DiagnosticId = "WRTEST001")]
public class LegacyViewModel
{
    [Obsolete]
    [LoaderRoute("Legacy")]
    public LegacyViewModel() { }

    [Obsolete("Legacy route", DiagnosticId = "WRTEST002")]
    [LoaderRoute("Legacy/{id}")]
    public static LegacyViewModel Load(int id) => new();
}

/// <summary>
/// The view model factory generator, side by side with routes
/// </summary>
[ReactiveFactory(typeof(ItemViewModel))]
public partial class TestViewModelFactory;
