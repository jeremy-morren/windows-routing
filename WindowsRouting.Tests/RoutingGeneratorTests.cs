using Shouldly;
using WindowsRouting.SourceGenerators.Routing;

namespace WindowsRouting.Tests;

public class RoutingGeneratorTests
{
    [Fact]
    public async Task Generate()
    {
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), GeneratorTestHelper.ReadInput("ViewModels.cs"));

        await Verify(run.Driver);

        run.Diagnostics.ShouldBeEmpty();
        //The StronglyTypedId generator does not run here, so GeneratedStrongId has no Parse/TryParse
        //(in a real build it does: the attribute is how the routing generator knows it will)
        run.OutputErrors
            .Where(e => !e.GetMessage().Contains("GeneratedStrongId"))
            .ShouldBeEmpty();
    }

    [Fact]
    public void GlobalNamespaceContext()
    {
        const string source = """
            using WindowsRouting;
            [WindowsRoutingContext]
            public partial class Routes;
            public class VM
            {
                [LoaderRoute("VM")]
                public VM() { }
            }
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), source);
        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
    }

    [Fact]
    public void ObsoleteRoutesCompileWithoutWarnings()
    {
        const string source = """
            using System;
            using WindowsRouting;
            namespace T;
            [WindowsRoutingContext]
            public partial class Routes;
            public class VM
            {
                [Obsolete]
                [LoaderRoute("A")]
                public VM() { }

                [Obsolete("Use A")]
                [LoaderRoute("B/{id}")]
                public static VM B(int id, [FromParameters] OldArgument arg) => new();
            }
            [Obsolete("Old view model", DiagnosticId = "OLD001")]
            public class OldVM
            {
                [Obsolete("Old route", DiagnosticId = "OLD002")]
                [LoaderRoute("Old")]
                public OldVM() { }
            }
            [Obsolete("Old argument", DiagnosticId = "OLD003")]
            public class OldArgument;
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), source);
        run.Diagnostics.ShouldBeEmpty();
        run.GeneratedCodeDiagnostics.ShouldBeEmpty();
        //Each view model type's file disables the custom IDs its own routes use
        var trees = run.Driver.GetRunResult().GeneratedTrees;
        string File(string type) => trees.Single(t => t.FilePath.EndsWith($"T.Routes.{type}.WindowsRouting.g.cs")).ToString();
        File("T_VM").ShouldContain("#pragma warning disable CS0612, CS0618");
        File("T_VM").ShouldContain("#pragma warning disable OLD003");
        File("T_VM").ShouldNotContain("OLD001");
        File("T_OldVM").ShouldContain("#pragma warning disable OLD001, OLD002");
    }

    [Fact]
    public void TypeNamesDoNotClashWithContextMembers()
    {
        //In the global namespace, each type's method is named exactly as the type: these would clash with the
        //context's own members (Routes, RouteCount; CreateRoutes is the context's own name) and with each
        //other's count constants (A_Count)
        const string source = """
            using WindowsRouting;
            [WindowsRoutingContext]
            public partial class CreateRoutes;
            public class Routes { [LoaderRoute("Routes")] public Routes() { } }
            public class RouteCount { [LoaderRoute("RouteCount")] public RouteCount() { } }
            public class A { [LoaderRoute("A")] public A() { } }
            public class A_Count { [LoaderRoute("A_Count")] public A_Count() { } }
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), source);
        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
        run.GeneratedCodeDiagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void NullableServicesAreOptional()
    {
        const string source = """
            using System;
            using WindowsRouting;
            namespace T;
            [WindowsRoutingContext]
            public partial class Routes;
            public interface IOptional;
            public class Required;
            public class VM
            {
                [LoaderRoute("A")]
                public VM([FromServices] IOptional? optional, [FromServices] Required required, [FromServices] Required? optionalClass) { }
            }
            #nullable disable
            public class Oblivious
            {
                [LoaderRoute("B")]
                public Oblivious([FromServices] IOptional service) { }
            }
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), source);
        run.Diagnostics.ShouldBeEmpty();
        run.GeneratedCodeDiagnostics.ShouldBeEmpty();
        var generated = string.Join("\n", run.Driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()));
        generated.ShouldContain("new global::T.VM(i.GetService<global::T.IOptional>(), i.GetRequiredService<global::T.Required>(), i.GetService<global::T.Required>())");
        generated.ShouldContain("new global::T.Oblivious(i.GetRequiredService<global::T.IOptional>())");
    }

    [Fact]
    public void ContextWithoutRoutes()
    {
        const string source = """
            using WindowsRouting;
            namespace T;
            [WindowsRoutingContext]
            internal partial class Routes;
            """;
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), source);
        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
        run.Driver.GetRunResult().GeneratedTrees.Length.ShouldBe(1);
    }

    [Fact]
    public void NoRoutesNoContextGeneratesNothing()
    {
        var run = GeneratorTestHelper.Run(new RoutingGenerator(), "namespace T; public class C { }");
        run.Diagnostics.ShouldBeEmpty();
        run.Driver.GetRunResult().GeneratedTrees.ShouldBeEmpty();
    }
}
