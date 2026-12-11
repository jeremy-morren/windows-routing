using WindowsRouting.SourceGenerators.DependencyInjection.Models;
using WindowsRouting.SourceGenerators.Framework;
using WindowsRouting.SourceGenerators.Symbols;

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

    public bool Build(IType factory, out FactoryDependencyTree tree)
    {
        tree = null!;
        
        if (!factory.IsPartial)
        {
            _log.FactoryIsNotPartial(factory);
            return false;
        }
        
        if (factory.IsGenericType)
        {
            _log.FactoryIsGenericType(factory);
            return false;
        }

        var viewModels = new List<(ViewModel ViewModel, List<IType> Services)>();

        var attributes = factory.Attributes.Where(AttributeHelpers.IsReactiveFactoryAttribute).ToArray();

        var duplicates = attributes.Duplicates(a => a.TypeParameter).ToList();

        if (duplicates.Count > 0)
        {
            foreach (var t in duplicates) 
                _log.DuplicateViewModel(factory, t);
            return false;
        }

        //TODO: Error on different types with same name
        
        foreach (var attribute in attributes)
        {
            var vmType = attribute.TypeParameter;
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
                    MethodParams = GetMethodParameters(factory, constructor.Parameters.ToList(), out var services),
                    Constructor = constructor
                };
                viewModels.Add((vm, services));
            }

            //Add Load methods
            foreach (var method in vmType.Methods)
            {
                if (!method.IsPublic 
                    || !method.IsStatic 
                    || !method.Name.StartsWith("Load")
                    // Ignore methods with [LoaderRoute] attribute
                    || method.Attributes.Any(AttributeHelpers.IsLoaderRouteAttribute))
                    continue;
                if (method.ReturnType == null 
                    || !method.ReturnType.IsTask(out var arg) 
                    || !arg.Equals(vmType))
                {
                    _log.IncorrectLoaderSignature(method);
                    continue;
                }
                var loader = new LoaderViewModel()
                {
                    Type = vmType,
                    Method = method,
                    MethodParams = GetMethodParameters(factory, method.Parameters.ToList(), out var loaderServices),
                };
                viewModels.Add((loader, loaderServices));
            }
        }
        
        tree = new FactoryDependencyTree()
        {
            FactoryType = factory,
            ViewModels = viewModels.Select(f => f.ViewModel).ToList(),
            Services = viewModels.SelectMany(f => f.Services).Distinct().ToList(),
        };
        return true;
    }

    private bool GetConstructor(IType factory, IType viewModel, out IConstructor constructor)
    {
        //TODO: Support [ActivatorUtilitiesConstructor] attribute
        
        constructor = null!;
        var constructors = viewModel.Constructors.Where(c => c.IsPublic).ToList();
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
    private static IParameter[] GetMethodParameters(IType factory, List<IParameter> parameters, out List<IType> services)
    {
        //TODO: check services are reference types
        services = parameters
            .Where(AttributeHelpers.HasFromServicesAttribute)
            .Select(p => p.Type)
            .ToList();

        //The factory itself is passed as 'this', and the cancellation token as 'ct'
        return parameters
            .Where(p => !AttributeHelpers.HasFromServicesAttribute(p)
                        && !p.Type.Equals(factory)
                        && !p.Type.IsCancellationToken())
            .ToArray();
    }
}