using Microsoft.CodeAnalysis;
using WindowsRouting.SourceGenerators.DependencyInjection.Models;
using WindowsRouting.SourceGenerators.Framework;

// ReSharper disable LoopCanBeConvertedToQuery
// ReSharper disable InvertIf
// ReSharper disable MemberCanBeMadeStatic.Global

namespace WindowsRouting.SourceGenerators.DependencyInjection;

internal class FactoryDependencyTreeBuilder
{
    private readonly ErrorLogWriter _log;

    public FactoryDependencyTreeBuilder(ErrorLogWriter log)
    {
        _log = log;
    }

    /// <param name="factory">The factory type</param>
    /// <param name="isPartial">Whether the factory is declared <c>partial</c></param>
    /// <param name="tree">The factory's view models and services</param>
    public bool Build(INamedTypeSymbol factory, bool isPartial, out FactoryDependencyTree tree)
    {
        tree = null!;
        
        if (!isPartial)
        {
            _log.FactoryIsNotPartial(factory);
            return false;
        }
        
        if (factory.IsGenericType)
        {
            _log.FactoryIsGenericType(factory);
            return false;
        }

        var viewModels = new List<(ViewModel ViewModel, List<ITypeSymbol> Services)>();

        var viewModelTypes = factory.GetAttributes()
            .Where(a => a.IsWindowsRoutingAttribute(KnownNames.ReactiveFactoryAttributeName))
            .Select(a => a.ConstructorArguments.Length == 1 && a.ConstructorArguments[0].Value is ITypeSymbol type
                ? type
                : throw new ArgumentException($"Invalid attribute parameter: {a}"))
            .ToArray();

        var duplicates = viewModelTypes.Duplicates<ITypeSymbol, ITypeSymbol>(t => t, SymbolEqualityComparer.Default).ToList();

        if (duplicates.Count > 0)
        {
            foreach (var t in duplicates) 
                _log.DuplicateViewModel(factory, t);
            return false;
        }

        //TODO: Error on different types with same name
        
        foreach (var vmType in viewModelTypes)
        {
            if (!vmType.IsReferenceType)
            {
                _log.ViewModelNotReferenceType(factory, vmType);
                continue;
            }

            if (vmType.IsAbstract)
            {
                _log.ViewModelIsAbstract(factory, vmType);
                continue;
            }

            //Add constructor method
            if (GetConstructor(factory, vmType, out var constructor))
            {
                var vm = new ConstructorViewModel()
                {
                    Type = vmType,
                    MethodParams = GetMethodParameters(factory, constructor.Parameters, out var services),
                    Constructor = constructor
                };
                viewModels.Add((vm, services));
            }

            //Add Load methods
            foreach (var method in vmType.GetMembers().OfType<IMethodSymbol>())
            {
                if (method.MethodKind != MethodKind.Ordinary
                    || !method.IsPublicOrInternal()
                    || !method.IsStatic 
                    || !method.Name.StartsWith("Load")
                    // Ignore methods with [LoaderRoute] attribute
                    || method.HasWindowsRoutingAttribute(KnownNames.LoaderRouteAttributeName))
                    continue;
                if (!method.ReturnType.IsTaskOf(vmType))
                {
                    _log.IncorrectLoaderSignature(method);
                    continue;
                }
                var loader = new LoaderViewModel()
                {
                    Type = vmType,
                    Method = method,
                    MethodParams = GetMethodParameters(factory, method.Parameters, out var loaderServices),
                };
                viewModels.Add((loader, loaderServices));
            }
        }
        
        tree = new FactoryDependencyTree()
        {
            FactoryType = factory,
            ViewModels = viewModels.Select(f => f.ViewModel).ToList(),
            Services = viewModels.SelectMany(f => f.Services).Distinct<ITypeSymbol>(SymbolEqualityComparer.Default).ToList(),
        };
        return true;
    }

    private bool GetConstructor(ITypeSymbol factory, ITypeSymbol viewModel, out IMethodSymbol constructor)
    {
        //TODO: Support [ActivatorUtilitiesConstructor] attribute
        
        constructor = null!;
        var constructors = viewModel.GetMembers()
            .OfType<IMethodSymbol>()
            .Where(c => c.MethodKind == MethodKind.Constructor && c.IsPublicOrInternal())
            .ToList();
        switch (constructors.Count)
        {
            case 1:
                constructor = constructors[0];
                return true;
            case 0:
                return false;
            default:
                _log.MultipleConstructorsDefined(factory, viewModel);
                return false;
        }
    }

    /// <summary>
    /// Splits a constructor or loader's parameters into the services the factory injects
    /// (<c>[FromServices]</c>) and the factory method's parameters
    /// </summary>
    private static IParameterSymbol[] GetMethodParameters(
        ITypeSymbol factory,
        IReadOnlyList<IParameterSymbol> parameters,
        out List<ITypeSymbol> services)
    {
        //TODO: check services are reference types
        services = parameters
            .Where(p => p.HasWindowsRoutingAttribute(KnownNames.FromServicesAttribute))
            .Select(p => p.Type)
            .ToList();

        //The factory itself is passed as 'this', and the cancellation token as 'ct'
        return parameters
            .Where(p => !p.HasWindowsRoutingAttribute(KnownNames.FromServicesAttribute)
                        && !SymbolEqualityComparer.Default.Equals(p.Type, factory)
                        && !p.Type.IsCancellationToken())
            .ToArray();
    }
}
