using WindowsRouting.SourceGenerators.DependencyInjection;
using Shouldly;

namespace WindowsRouting.Tests;

public class DependencyInjectionGeneratorTests
{
    [Fact]
    public async Task Generate()
    {
        var run = GeneratorTestHelper.Run(new ReactiveFactoryGenerator(), GeneratorTestHelper.ReadInput("ViewModels.cs"));

        await Verify(run.Driver);

        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
    }

    [Fact]
    public void FactoryMustBePartial()
    {
        const string source = """
            using WindowsRouting;
            namespace T;
            public class VM { }
            [ReactiveFactory(typeof(VM))]
            public class Factory { }
            """;
        GeneratorTestHelper.Run(new ReactiveFactoryGenerator(), source).DiagnosticIds.ShouldBe(["WR1001"]);
    }

    [Fact]
    public void PartialFactoryGeneratesOnce()
    {
        const string source = """
            using WindowsRouting;
            namespace T;
            public class VM1 { }
            public class VM2 { }
            [ReactiveFactory(typeof(VM1))]
            public partial class Factory { }
            [ReactiveFactory(typeof(VM2))]
            public partial class Factory { }
            """;
        var run = GeneratorTestHelper.Run(new ReactiveFactoryGenerator(), source);
        run.Diagnostics.ShouldBeEmpty();
        run.OutputErrors.ShouldBeEmpty();
        run.Driver.GetRunResult().GeneratedTrees.Length.ShouldBe(1);
    }
}
