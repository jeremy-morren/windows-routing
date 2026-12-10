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
