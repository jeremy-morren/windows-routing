using Microsoft.CodeAnalysis;
using WindowsRouting.SourceGenerators.DependencyInjection.Models;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.DependencyInjection;

/// <summary>
/// Flattens a <see cref="FactoryDependencyTree"/> (which holds symbols) into an equatable <see cref="FactoryModel"/>
/// </summary>
internal static class FactoryModelBuilder
{
    public static FactoryModel Create(FactoryDependencyTree tree)
    {
        //Map of services to field names
        var services = new Dictionary<ITypeSymbol, string>(tree.Services.Count, SymbolEqualityComparer.Default);
        for (var i = 0; i < tree.Services.Count; i++)
            services.Add(tree.Services[i], $"this._service{i}");

        var typeNames = new List<string>();
        for (var t = tree.FactoryType; t != null; t = t.ContainingType)
            typeNames.Insert(0, t.Name);

        var methods = tree.ViewModels.Select(vm =>
        {
            var parameters = vm.MethodParams
                .Select(p =>
                {
                    var nullable = p.Type is { IsReferenceType: true } && p.Type.IsNullable() ? "?" : null;
                    return $"{p.Type.ToFullyQualifiedName()}{nullable} {p.Name}";
                })
                .ToEquatableArray();

            var (loader, memberParameters) = vm switch
            {
                ConstructorViewModel c => ((string?)null, c.Constructor.Parameters),
                LoaderViewModel l => (l.Method.Name, l.Method.Parameters),
                _ => throw new NotImplementedException()
            };

            var arguments = memberParameters
                .Select(p => Argument(tree, p, services))
                .ToEquatableArray();

            return new FactoryMethodModel(loader, vm.Type.ToFullyQualifiedName(), vm.Type.Name, parameters, arguments);
        });

        return new FactoryModel(
            $"{tree.FactoryType.ToDisplayString()}.g.cs",
            tree.FactoryType.ContainingNamespace is null or { IsGlobalNamespace: true }
                ? null
                : tree.FactoryType.ContainingNamespace.ToDisplayString(),
            typeNames.ToEquatableArray(),
            tree.Services.Select(s => s.ToFullyQualifiedName()).ToEquatableArray(),
            methods.ToEquatableArray());
    }

    private static string Argument(FactoryDependencyTree tree,
        IParameterSymbol param,
        Dictionary<ITypeSymbol, string> services)
    {
        //If is wrapping factory type, then use 'this'
        if (SymbolEqualityComparer.Default.Equals(param.Type, tree.FactoryType))
            return "this";

        if (param.Type.IsCancellationToken())
            return "ct";

        if (param.HasWindowsRoutingAttribute(KnownNames.FromServicesAttribute))
            return services[param.Type];

        //Comes from method parameter
        return param.Name;
    }
}
