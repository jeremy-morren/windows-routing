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
        TrackingNames.RoutingSource, TrackingNames.RoutingDiagnostics
    ];

    private static readonly string[] FactorySteps =
    [
        TrackingNames.Factories, TrackingNames.FactorySource, TrackingNames.FactoryDiagnostics
    ];

    public static TheoryData<string> Generators => new() { "Routing", "Factory" };

    private static (IIncrementalGenerator Generator, string[] AllSteps, string[] OutputSteps) Create(string name) => name switch
    {
        "Routing" => (new RoutingGenerator(), RoutingSteps, [TrackingNames.RoutingSource, TrackingNames.RoutingDiagnostics]),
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
    public void EditToOneRouteOnlyRebuildsThatRoute()
    {
        var (_, second) = RunTwice(new RoutingGenerator(), c =>
        {
            var tree = c.SyntaxTrees.Single();
            //Same length, so no other declaration moves
            var edited = tree.GetText().ToString().Replace("[LoaderRoute(\"VM2\")]", "[LoaderRoute(\"VMX\")]");
            return c.ReplaceSyntaxTree(tree, tree.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(edited)));
        });

        var routes = second.Results.Single().TrackedSteps[TrackingNames.Routes]
            .SelectMany(s => s.Outputs)
            .ToList();
        routes.Count(o => o.Reason == IncrementalStepRunReason.Modified).ShouldBe(1);
        routes.Count(o => o.Reason is IncrementalStepRunReason.Unchanged or IncrementalStepRunReason.Cached).ShouldBe(routes.Count - 1);

        second.Results.Single().TrackedSteps[TrackingNames.RoutingSource]
            .SelectMany(s => s.Outputs)
            .ShouldAllBe(o => o.Reason == IncrementalStepRunReason.Modified);
        second.GeneratedTrees.Single().ToString().ShouldContain("\"VMX\"");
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
