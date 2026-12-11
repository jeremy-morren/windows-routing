using System.Collections;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using WindowsRouting.SourceGenerators.DependencyInjection;
using WindowsRouting.SourceGenerators.Framework;
using WindowsRouting.SourceGenerators.Routing;

namespace WindowsRouting.Tests;

/// <summary>
/// The generators must not re-run their output stages on edits that do not change their models:
/// that is what keeps typing in the IDE fast
/// </summary>
public class IncrementalGenerationTests
{
    private static readonly string[] RoutingSteps =
    [
        TrackingNames.Routes, TrackingNames.Contexts, TrackingNames.RoutingModel,
        TrackingNames.RoutingContextSource, TrackingNames.RoutingTypeSource, TrackingNames.RoutingDiagnostics
    ];

    private static readonly string[] FactorySteps =
    [
        TrackingNames.Factories, TrackingNames.FactorySource, TrackingNames.FactoryDiagnostics
    ];

    public static TheoryData<string> Generators => new() { "Routing", "Factory" };

    private static (IIncrementalGenerator Generator, string[] AllSteps, string[] OutputSteps) Create(string name) => name switch
    {
        "Routing" => (new RoutingGenerator(), RoutingSteps,
            [TrackingNames.RoutingContextSource, TrackingNames.RoutingTypeSource, TrackingNames.RoutingDiagnostics]),
        "Factory" => (new ReactiveFactoryGenerator(), FactorySteps, [TrackingNames.FactorySource, TrackingNames.FactoryDiagnostics]),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    [Theory]
    [MemberData(nameof(Generators))]
    public void UnrelatedFileAddedIsCached(string name)
    {
        var (generator, steps, _) = Create(name);
        var (first, second) = RunTwice(generator, c =>
            c.AddSyntaxTrees(CSharpSyntaxTree.ParseText("namespace Other; public class Unrelated { }", GeneratorTestHelper.ParseOptions)));

        AssertCached(second, steps);
        AssertSameOutput(first, second);
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void EditInsideMethodBodyIsCached(string name)
    {
        //A keystroke inside a member body: the tree holding the routes changes, and declarations after
        //the edit move (so their locations change), but the models that produce source do not
        var (generator, _, steps) = Create(name);
        var (first, second) = RunTwice(generator, c =>
        {
            var tree = c.SyntaxTrees.Single();
            var text = tree.GetText().ToString();
            const string body = "throw new NotImplementedException();";
            var index = text.IndexOf(body, StringComparison.Ordinal);
            index.ShouldBeGreaterThan(0);
            var edited = text.Insert(index, "var unused = 1; ");
            return c.ReplaceSyntaxTree(tree, tree.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(edited)));
        });

        AssertCached(second, steps);
        AssertSameOutput(first, second);
    }

    [Fact]
    public void EditToOneRouteOnlyRewritesThatTypesFile()
    {
        var (first, second) = RunTwice(new RoutingGenerator(), c =>
        {
            var tree = c.SyntaxTrees.Single();
            //Same length, so no other declaration moves
            var edited = tree.GetText().ToString().Replace("[LoaderRoute(\"VM2\")]", "[LoaderRoute(\"VMX\")]");
            return c.ReplaceSyntaxTree(tree, tree.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(edited)));
        });

        var steps = second.Results.Single().TrackedSteps;
        var routes = steps[TrackingNames.Routes].SelectMany(s => s.Outputs).ToList();
        routes.Count(o => o.Reason == IncrementalStepRunReason.Modified).ShouldBe(1);
        routes.Count(o => o.Reason is IncrementalStepRunReason.Unchanged or IncrementalStepRunReason.Cached).ShouldBe(routes.Count - 1);

        //The context's file only lists the types, which did not change
        steps[TrackingNames.RoutingContextSource].SelectMany(s => s.Outputs)
            .ShouldAllBe(o => o.Reason == IncrementalStepRunReason.Unchanged);

        //Of the type files, only ViewModel2's is rewritten
        var types = steps[TrackingNames.RoutingTypeSource].SelectMany(s => s.Outputs).ToList();
        types.Count.ShouldBeGreaterThan(1);
        types.Where(o => o.Reason == IncrementalStepRunReason.Modified)
            .Select(o => ((RouteTypeSourceModel)o.Value).ViewModelType)
            .ShouldBe(["global::Tree.Models.ViewModel2"]);
        types.Count(o => o.Reason == IncrementalStepRunReason.Unchanged).ShouldBe(types.Count - 1);

        second.Results.Single().TrackedOutputSteps
            .SelectMany(s => s.Value)
            .SelectMany(s => s.Outputs)
            .Count(o => o.Reason != IncrementalStepRunReason.Cached)
            .ShouldBe(1, "only ViewModel2's file is written");

        var changed = second.GeneratedTrees.Zip(first.GeneratedTrees)
            .Where(x => x.First.ToString() != x.Second.ToString())
            .Select(x => Path.GetFileName(x.First.FilePath))
            .ToList();
        changed.ShouldHaveSingleItem().ShouldContain("ViewModel2");
        second.GeneratedTrees.Single(t => t.FilePath.Contains("ViewModel2")).ToString().ShouldContain("\"VMX\"");
    }

    [Fact]
    public void NewRouteOnlyRewritesItsTypesFile()
    {
        //ViewModel1 already has several routes
        var (_, second) = RunTwice(new RoutingGenerator(), c =>
        {
            var tree = c.SyntaxTrees.Single();
            var edited = tree.GetText().ToString().Replace("[LoaderRoute(\"VM1/{id}\")]", "[LoaderRoute(\"VM1/{id}\")][LoaderRoute(\"VM1/Other/{id}\")]");
            return c.ReplaceSyntaxTree(tree, tree.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(edited)));
        });

        var steps = second.Results.Single().TrackedSteps;
        //The context's file sums the types' count constants, so does not hold the counts themselves
        steps[TrackingNames.RoutingContextSource].SelectMany(s => s.Outputs)
            .ShouldAllBe(o => o.Reason == IncrementalStepRunReason.Unchanged);
        steps[TrackingNames.RoutingTypeSource].SelectMany(s => s.Outputs)
            .Where(o => o.Reason == IncrementalStepRunReason.Modified)
            .Select(o => ((RouteTypeSourceModel)o.Value).ViewModelType)
            .ShouldBe(["global::Tree.Models.ViewModel1"]);
        second.GeneratedTrees.Single(t => t.FilePath.Contains("ViewModel1")).ToString()
            .ShouldContain("private const int Tree_Models_ViewModel1_Count = 3;");
    }

    [Fact]
    public void SecondRouteOnATypeRewritesTheContextsFile()
    {
        //ViewModel2 has a single route, so its method returns the route and the context adds it with Add:
        //with a second, it returns an array, added with AddRange
        var (first, second) = RunTwice(new RoutingGenerator(), c =>
        {
            var tree = c.SyntaxTrees.Single();
            var edited = tree.GetText().ToString().Replace("[LoaderRoute(\"VM2\")]", "[LoaderRoute(\"VM2\")][LoaderRoute(\"VM2/Other\")]");
            return c.ReplaceSyntaxTree(tree, tree.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(edited)));
        });

        static string Context(GeneratorDriverRunResult r) =>
            r.GeneratedTrees.Single(t => t.FilePath.EndsWith("TreeRoutes.WindowsRouting.g.cs")).ToString();
        Context(first).ShouldContain("routes.Add(Tree_Models_ViewModel2());");
        Context(second).ShouldContain("routes.AddRange(Tree_Models_ViewModel2());");

        second.Results.Single().TrackedSteps[TrackingNames.RoutingContextSource].SelectMany(s => s.Outputs)
            .ShouldAllBe(o => o.Reason == IncrementalStepRunReason.Modified);
    }

    [Fact]
    public void NewViewModelTypeRewritesTheContextsFile()
    {
        var (first, second) = RunTwice(new RoutingGenerator(), c => c.AddSyntaxTrees(CSharpSyntaxTree.ParseText(
            "namespace Tree.Models { public class NewViewModel { [WindowsRouting.LoaderRoute(\"New\")] public NewViewModel() { } } }",
            GeneratorTestHelper.ParseOptions)));

        var steps = second.Results.Single().TrackedSteps;
        steps[TrackingNames.RoutingContextSource].SelectMany(s => s.Outputs)
            .ShouldAllBe(o => o.Reason == IncrementalStepRunReason.Modified);
        second.GeneratedTrees.Length.ShouldBe(first.GeneratedTrees.Length + 1);
        second.GeneratedTrees.ShouldContain(t => t.FilePath.Contains("Tree_Models_NewViewModel"));
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void ModelsHoldNoSymbolsOrSyntax(string name)
    {
        var (generator, steps, _) = Create(name);
        var (first, _) = RunTwice(generator, c => c);

        foreach (var step in steps)
        foreach (var run in first.Results.Single().TrackedSteps[step])
        foreach (var (value, _) in run.Outputs)
            AssertNoRoslynObjects(value, step, []);
    }

    private static (GeneratorDriverRunResult First, GeneratorDriverRunResult Second) RunTwice(
        IIncrementalGenerator generator,
        Func<Compilation, Compilation> edit)
    {
        var compilation = GeneratorTestHelper.CreateCompilation(GeneratorTestHelper.ReadInput("ViewModels.cs"));
        var driver = GeneratorTestHelper.CreateDriver(generator).RunGenerators(compilation);
        var first = driver.GetRunResult();
        first.Diagnostics.ShouldBeEmpty();

        driver = driver.RunGenerators(edit(compilation.Clone()));
        return (first, driver.GetRunResult());
    }

    private static void AssertCached(GeneratorDriverRunResult result, string[] steps)
    {
        var tracked = result.Results.Single().TrackedSteps;
        foreach (var step in steps)
        {
            tracked.Keys.ShouldContain(step);
            var reasons = tracked[step].SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();
            reasons.ShouldNotBeEmpty();
            reasons.ShouldAllBe(r => r == IncrementalStepRunReason.Cached || r == IncrementalStepRunReason.Unchanged,
                $"Step '{step}' was re-run: {string.Join(", ", reasons)}");
        }

        //The output stage (writing source) did not run again
        result.Results.Single().TrackedOutputSteps
            .SelectMany(s => s.Value)
            .SelectMany(s => s.Outputs)
            .ShouldAllBe(o => o.Reason == IncrementalStepRunReason.Cached);
    }

    private static void AssertSameOutput(GeneratorDriverRunResult first, GeneratorDriverRunResult second)
    {
        second.GeneratedTrees.Select(t => t.ToString())
            .ShouldBe(first.GeneratedTrees.Select(t => t.ToString()));
    }

    /// <summary>
    /// Symbols, syntax and compilations in a model break caching (they are never equal across compilations)
    /// and keep old compilations alive
    /// </summary>
    private static void AssertNoRoslynObjects(object? value, string path, HashSet<object> visited)
    {
        if (value is null || value is string || value.GetType().IsPrimitive || value.GetType().IsEnum || value is DiagnosticDescriptor)
            return;
        if (!value.GetType().IsValueType && !visited.Add(value))
            return;

        (value is ISymbol or SyntaxNode or SyntaxTree or Compilation or SemanticModel or Location)
            .ShouldBeFalse($"{path} holds a {value.GetType()}");

        if (value is IEnumerable enumerable)
        {
            var i = 0;
            foreach (var item in enumerable)
                AssertNoRoslynObjects(item, $"{path}[{i++}]", visited);
            return;
        }

        foreach (var field in value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            AssertNoRoslynObjects(field.GetValue(value), $"{path}.{field.Name}", visited);
    }
}
