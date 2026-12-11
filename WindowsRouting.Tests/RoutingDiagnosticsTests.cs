using Microsoft.CodeAnalysis;
using Shouldly;
using WindowsRouting.SourceGenerators.Routing;

namespace WindowsRouting.Tests;

public class RoutingDiagnosticsTests
{
    private const string Header = """
        using System;
        using System.Diagnostics.CodeAnalysis;
        using System.Threading;
        using System.Threading.Tasks;
        using WindowsRouting;

        namespace T;

        [WindowsRoutingContext]
        public partial class Routes;

        public class Service { }
        public interface IWindow { }

        public readonly record struct OrderId : IParsable<OrderId>
        {
            public static OrderId Parse(string s, IFormatProvider? provider) => default;
            public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out OrderId result) { result = default; return true; }
        }

        public readonly record struct CustomerId : IParsable<CustomerId>
        {
            public static CustomerId Parse(string s, IFormatProvider? provider) => default;
            public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out CustomerId result) { result = default; return true; }
        }

        """;

    private static GeneratorRun Run(string source) =>
        GeneratorTestHelper.Run(new RoutingGenerator(), Header + source);

    private static IReadOnlyList<string> Diagnostics(string source) => Run(source).DiagnosticIds;

    /// <summary>
    /// Two routes on different view models: VM2 is declared second, so it is the one reported as a duplicate
    /// </summary>
    private static string TwoRoutes(string template1, string parameters1, string template2, string parameters2) => $$"""
        public class VM1
        {
            [LoaderRoute("{{template1}}")]
            public VM1({{parameters1}}) { }
        }

        public class VM2
        {
            [LoaderRoute("{{template2}}")]
            public static VM2 Load({{parameters2}}) => new();
        }
        """;

    #region Duplicate routes

    [Theory]
    //Same literal, compared case-insensitively
    [InlineData("Items/{id}", "int id", "Items/{id}", "int id")]
    [InlineData("Items/{id}", "int id", "ITEMS/{id}", "int id")]
    //Parameter names do not matter, types do
    [InlineData("Items/{id}", "string id", "Items/{ID}", "string id")]
    [InlineData("Items/{id}", "string id", "Items/{name}", "string name")]
    [InlineData("Items/{id}", "OrderId id", "Items/{key}", "OrderId key")]
    //Nullable and non-nullable of the same type parse the same values
    [InlineData("Items/{id?}", "int? id", "Items/{id}", "int id")]
    //An optional segment matches with and without it
    [InlineData("Items/{id?}", "int? id", "Items", "")]
    [InlineData("Items/{id?}", "string id", "Items/{id}", "string id")]
    [InlineData("{id?}", "string id", "{id}", "string id")]
    //Constraints: a type constraint on a string is the same as that type; order, case and spacing do not matter
    [InlineData("Items/{id:int}", "string id", "Items/{id}", "int id")]
    [InlineData("Items/{id:int}", "int id", "Items/{id}", "int id")]
    [InlineData("Items/{a:alpha:minlength(2)}", "string a", "Items/{b:MINLENGTH( 2 ):Alpha}", "string b")]
    [InlineData("Items/{id:int?}", "string? id", "Items/{id}", "int id")]
    public void DuplicateRoutesAreErrors(string template1, string parameters1, string template2, string parameters2)
    {
        var run = Run(TwoRoutes(template1, parameters1, template2, parameters2));

        run.DiagnosticIds.ShouldBe(["WR3017"]);
        var message = run.Diagnostics.Single().GetMessage();
        message.ShouldStartWith($"Route '{template2}' on 'T.VM2.Load(");
        message.ShouldContain($"as route '{template1}' on 'T.VM1.VM1(");
    }

    [Theory]
    //Different types at the same position: the router picks the more specific at runtime
    [InlineData("Items/{id}", "int id", "Items/{id}", "string id")]
    [InlineData("Items/{id}", "int id", "Items/{id}", "long id")]
    [InlineData("Items/{id}", "OrderId id", "Items/{id}", "CustomerId id")]
    [InlineData("Items/{id}", "OrderId id", "Items/{id}", "string id")]
    [InlineData("Items/{id?}", "string id", "Items/{id}", "int id")]
    [InlineData("Items/{id?}", "int? id", "Items/{id}", "Guid id")]
    //A literal never collides with a parameter
    [InlineData("Items/new", "", "Items/{id}", "string id")]
    [InlineData("{id}", "string id", "Items", "")]
    //Different lengths
    [InlineData("Items/{id}", "int id", "Items/{id}/Edit", "int id")]
    [InlineData("Items/{id?}", "int? id", "Items/{id}/Edit", "int id")]
    //Constraints
    [InlineData("Items/{id:alpha}", "string id", "Items/{id}", "string id")]
    [InlineData("Items/{id:int}", "OrderId id", "Items/{id}", "OrderId id")]
    [InlineData("Items/{id:min(1)}", "int id", "Items/{id:min(2)}", "int id")]
    [InlineData("Items/{id:int}", "string id", "Items/{id:long}", "string id")]
    public void DifferentRoutesAreNotDuplicates(string template1, string parameters1, string template2, string parameters2)
    {
        var run = Run(TwoRoutes(template1, parameters1, template2, parameters2));

        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
    }

    [Fact]
    public void DuplicateAttributeOnOneMember()
    {
        Diagnostics("""
            public class VM
            {
                [LoaderRoute("VM/{id}")]
                [LoaderRoute("vm/{id}")]
                public VM(int id) { }
            }
            """).ShouldBe(["WR3017"]);
    }

    [Fact]
    public void DuplicateRoutesAcrossFiles()
    {
        const string vm1 = """
            using WindowsRouting;
            namespace T;
            public class VM1
            {
                [LoaderRoute("VM")]
                public VM1() { }
            }
            """;
        const string vm2 = """
            using WindowsRouting;
            namespace T;
            public class VM2
            {
                [LoaderRoute("VM")]
                public VM2() { }
            }
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), Header, vm1, vm2);
        run.DiagnosticIds.ShouldBe(["WR3017"]);
        //Reported on the later file
        run.Diagnostics.Single().Location.GetLineSpan().Path.ShouldBe("Source2.cs");
    }

    #endregion

    #region Contexts

    [Fact]
    public void MultipleContexts()
    {
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), Header, """
            using WindowsRouting;
            namespace T;
            [WindowsRoutingContext]
            public partial class OtherRoutes;
            """);
        run.DiagnosticIds.ShouldBe(["WR2003", "WR2003"]);
        run.Driver.GetRunResult().GeneratedTrees.ShouldBeEmpty();
    }

    [Fact]
    public void RoutesWithoutContext()
    {
        const string source = """
            using WindowsRouting;
            namespace T;
            public class VM
            {
                [LoaderRoute("VM")]
                public VM() { }
            }
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), source);
        run.DiagnosticIds.ShouldBe(["WR2004"]);
        run.Diagnostics.Single().Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("public class NotPartial;", "WR2001")]
    [InlineData("public partial class Generic<T>;", "WR2002")]
    [InlineData("public static partial class Static;", "WR2002")]
    [InlineData("public partial record Record;", "WR2002")]
    [InlineData("public partial class Outer { [WindowsRoutingContext] public partial class Nested; }", "WR2002")]
    public void InvalidContext(string declaration, string id)
    {
        var source = $"""
            using WindowsRouting;
            namespace T;
            {(declaration.Contains("Outer") ? "" : "[WindowsRoutingContext]")}
            {declaration}
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), source);
        run.DiagnosticIds.ShouldBe([id]);
        run.Driver.GetRunResult().GeneratedTrees.ShouldBeEmpty();
    }

    #endregion

    #region Members

    [Theory]
    [InlineData("[LoaderRoute(\"VM\")] public VM Load() => this;", "WR3001")]
    [InlineData("[LoaderRoute(\"VM\")] public static object Load() => new VM();", "WR3002")]
    [InlineData("[LoaderRoute(\"VM\")] public static Task<object> Load() => null!;", "WR3002")]
    [InlineData("[LoaderRoute(\"VM\")] private VM(int unused, string other) { }", "WR3003")]
    [InlineData("[LoaderRoute(\"VM\")] private static VM Load() => new VM();", "WR3003")]
    [InlineData("[LoaderRoute(\"VM\")] public static VM Load<TArg>() => new VM();", "WR3004")]
    [InlineData("[LoaderRoute(\"VM/{id}\")] public static VM Load(ref int id) => new VM();", "WR3006")]
    public void InvalidMember(string member, string id)
    {
        Diagnostics($$"""
            public class VM
            {
                public VM() { }
                {{member}}
            }
            """).ShouldBe([id]);
    }

    [Fact]
    public void MemberOfPrivateType()
    {
        Diagnostics("""
            public class Outer
            {
                private class VM
                {
                    [LoaderRoute("VM")]
                    public VM() { }
                }
            }
            """).ShouldBe(["WR3003"]);
    }

    [Fact]
    public void MemberOfGenericType()
    {
        Diagnostics("""
            public class VM<TArg>
            {
                [LoaderRoute("VM")]
                public VM() { }
            }
            """).ShouldBe(["WR3004"]);
    }

    [Fact]
    public void ConstructorOfAbstractType()
    {
        Diagnostics("""
            public abstract class VM
            {
                [LoaderRoute("VM")]
                public VM() { }
            }
            """).ShouldBe(["WR3005"]);
    }

    #endregion

    #region Parameters

    [Theory]
    [InlineData("VM/{id}/{ID}", "int id", "WR3007")]
    [InlineData("VM/{id?}/Edit", "int? id", "WR3008")]
    [InlineData("VM/{id}", "object id", "WR3009")]
    [InlineData("VM/{id}", "Service id", "WR3009")]
    [InlineData("VM/{id}", "DateTimeKind id", "WR3009")]
    [InlineData("VM/{id?}", "int id", "WR3010")]
    [InlineData("VM/{id}", "int? id", "WR3011")]
    [InlineData("VM", "int id", "WR3012")]
    [InlineData("VM/{id}/{name}", "int id", "WR3013")]
    [InlineData("VM", "[FromLoaderQuery] int id", "WR3014")]
    [InlineData("VM", "[FromParameters] IWindow a, [FromParameters] IWindow b", "WR3015")]
    [InlineData("VM/{id", "int id", "WR3018")]
    [InlineData("VM/{id:}", "int id", "WR3018")]
    [InlineData("VM/{id:int(}", "int id", "WR3018")]
    [InlineData("VM/{id?:int}", "int? id", "WR3018")]
    [InlineData("VM/{id:foo}", "int id", "WR3019")]
    [InlineData("VM/{id:int(5)}", "int id", "WR3020")]
    [InlineData("VM/{id:min}", "int id", "WR3020")]
    [InlineData("VM/{id:min(a)}", "int id", "WR3020")]
    [InlineData("VM/{id:length(-1)}", "string id", "WR3020")]
    [InlineData("VM/{id:length(1,2,3)}", "string id", "WR3020")]
    [InlineData("VM/{id:range(5,1)}", "int id", "WR3020")]
    [InlineData("VM/{id:regex([)}", "string id", "WR3020")]
    [InlineData("VM/{id:guid}", "int id", "WR3021")]
    [InlineData("VM/{id:int}", "long id", "WR3021")]
    [InlineData("VM/{id:int?}", "global::System.DateTime? id", "WR3021")]
    public void InvalidParameters(string template, string parameters, string id)
    {
        Diagnostics($$"""
            public class VM
            {
                [LoaderRoute("{{template}}")]
                public VM({{parameters}}) { }
            }
            """).ShouldContain(id);
    }

    [Fact]
    public void TooManyArguments()
    {
        var parameters = string.Join(", ", Enumerable.Range(1, 9).Select(i => $"[FromParameters] int[{new string(',', i - 1)}] a{i}"));
        Diagnostics($$"""
            public class VM
            {
                [LoaderRoute("VM")]
                public VM({{parameters}}) { }
            }
            """).ShouldBe(["WR3016"]);
    }

    [Fact]
    public void EightArgumentsAreAllowed()
    {
        var parameters = string.Join(", ", Enumerable.Range(1, 8).Select(i => $"[FromParameters] int[{new string(',', i - 1)}] a{i}"));
        var run = Run($$"""
            public class VM
            {
                [LoaderRoute("VM")]
                public VM({{parameters}}) { }
            }
            """);
        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
    }

    [Fact]
    public void ParameterErrorIsPerRoute()
    {
        //'name' is a segment of the first route only
        Diagnostics("""
            public class VM
            {
                [LoaderRoute("VM/{name}")]
                [LoaderRoute("VM")]
                public VM(string name) { }
            }
            """).ShouldBe(["WR3012"]);
    }

    [Fact]
    public void ValidRoutesCompile()
    {
        var run = Run("""
            public class VM
            {
                [LoaderRoute("VM/{id}/{order}/{customer?}")]
                public VM(int id,
                    OrderId order,
                    CustomerId? customer,
                    [FromLoaderQuery("q")] string? query,
                    [FromServices] Service service,
                    [FromParameters] IWindow window,
                    CancellationToken ct) { }

                [LoaderRoute("VM/Sync/{name?}")]
                public static VM Load(string? name, [FromParameters] IWindow window) => new(0, default, null, null, new Service(), window, default);

                [LoaderRoute("VM/Async/{flag}")]
                internal static Task<VM> LoadAsync(bool flag, CancellationToken ct) => null!;
            }
            """);
        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("{id:int}", "int id")]
    [InlineData("{id:int}", "string id")]
    [InlineData("{id:int}", "OrderId id")]
    [InlineData("{id:int?}", "OrderId? id")]
    [InlineData("{id:min(1):max(10)}", "int id")]
    [InlineData("{id:range(-5,5)}", "long id")]
    [InlineData("{name:alpha:minlength(2):maxlength(8)}", "string name")]
    [InlineData("{code:length(3)}", "string code")]
    [InlineData("{code:length(2,4)?}", "string? code")]
    [InlineData("{code:regex(^[0-9]{{3}}(-[0-9]+)?$)}", "string code")] //Parentheses, ")?" and doubled braces
    [InlineData("{when:datetime}", "global::System.DateTime when")]
    [InlineData("{id:guid}", "global::System.Guid id")]
    [InlineData("{flag:bool:required}", "bool flag")]
    [InlineData("{file:file}", "string file")]
    [InlineData("{path:nonfile}", "string path")]
    [InlineData("{amount:decimal}", "decimal amount")]
    [InlineData("{ratio:double}", "string ratio")]
    [InlineData("{ratio:float}", "float ratio")]
    public void ValidConstraintsCompile(string segment, string parameter)
    {
        var run = Run($$"""
            public class VM
            {
                [LoaderRoute("VM/{{segment}}")]
                public VM({{parameter}}) { }
            }
            """);
        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
        run.GeneratedCodeDiagnostics.ShouldBeEmpty();
    }

    #endregion
}
