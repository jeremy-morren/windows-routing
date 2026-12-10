using WindowsRouting.SourceGenerators.DependencyInjection.Models;
using WindowsRouting.SourceGenerators.Framework;
using WindowsRouting.SourceGenerators.Symbols;

namespace WindowsRouting.SourceGenerators.DependencyInjection;

/// <summary>
/// Flattens a <see cref="FactoryDependencyTree"/> (which holds symbols) into an equatable <see cref="FactoryModel"/>
/// </summary>
internal static class FactoryModelBuilder
{
    public static FactoryModel Create(FactoryDependencyTree tree)
    {
        //Map of services and shared state to field names
        var services = Enumerable.Range(0, tree.Services.Count)
            .ToDictionary(i => tree.Services[i], i => $"this._service{i}");
        var sharedState = Enumerable.Range(0, tree.SharedState.Count)
            .ToDictionary(i => tree.SharedState[i], i => $"this._state{i}");

        var typeNames = new List<string>();
        for (var t = tree.FactoryType; t != null; t = t.ContainingType)
            typeNames.Insert(0, t.Name);

        var methods = tree.ViewModels.Select(vm =>
        {
            var parameters = vm.MethodParams
                .Select(p =>
                {
                    var nullable = p.Type is { IsNullable: true, IsReferenceType: true } ? "?" : null;
                    return $"{p.Type.CSharpName}{nullable} {p.Name}";
                })
                .ToEquatableArray();

            var (loader, memberParameters) = vm switch
            {
                ConstructorViewModel c => ((string?)null, c.Constructor.Parameters),
                LoaderViewModel l => (l.Method.Name, l.Method.Parameters),
                _ => throw new NotImplementedException()
            };

            var arguments = memberParameters
                .Select(p => Argument(tree, p, services, sharedState))
                .ToEquatableArray();

            return new FactoryMethodModel(loader, vm.Type.CSharpName, vm.Type.Name, parameters, arguments);
        });

        return new FactoryModel(
            $"{tree.FactoryType.FullName}.g.cs",
            tree.FactoryType.IsInGlobalNamespace ? null : tree.FactoryType.Namespace,
            typeNames.ToEquatableArray(),
            tree.Services.Select(s => s.CSharpName).ToEquatableArray(),
            tree.SharedState.Select(s => s.CSharpName).ToEquatableArray(),
            methods.ToEquatableArray());
    }

    private static string Argument(FactoryDependencyTree tree,
        IParameter param,
        Dictionary<IType, string> services,
        Dictionary<IType, string> sharedState)
    {
        //If is wrapping factory type, then use 'this'
        if (param.Type.Equals(tree.FactoryType))
            return "this";

        if (param.Type.IsCancellationToken())
            return "ct";

        if (AttributeHelpers.HasFromServicesAttribute(param))
            return services[param.Type];

        if (AttributeHelpers.HasSharedStateAttribute(param))
            return sharedState[param.Type];

        //Comes from method parameter
        return param.Name;
    }
}
