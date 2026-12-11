using JetBrains.Annotations;
using WindowsRouting.SourceGenerators.DependencyInjection.Models;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.DependencyInjection;

/// <summary>
/// Writes a view model factory from its (equatable) model
/// </summary>
internal class FactoryImplementationWriter
{
    private readonly IndentedWriter _writer;
    private readonly FactoryModel _model;

    private FactoryImplementationWriter(IndentedWriter writer, FactoryModel model)
    {
        _writer = writer;
        _model = model;
    }

    public static string GenerateCSharp(FactoryModel model)
    {
        var writer = new IndentedWriter();
        new FactoryImplementationWriter(writer, model).Generate();
        return writer.ToString();
    }

    private void Generate()
    {
        _writer.WriteFileHeader("enable");

        //TODO: Handle generic parameter nullability
        _writer.WriteLine("#nullable disable warnings");

        _writer.OpenNamespace(_model.Namespace);
        foreach (var name in _model.TypeNames)
        {
            _writer.WriteAttributes();
            _writer.OpenBlock($"partial class {name}");
        }

        _writer.WriteLine("private readonly ILogger _logger;");
        _writer.WriteLine();

        //Create readonly fields for services
        for (var i = 0; i < _model.Services.Count; i++)
            _writer.WriteLine($"private readonly {_model.Services[i]} _service{i};");
        _writer.WriteLine();

        //Generate DI constructor
        var parameters = _model.Services
            .Select((t, i) => $"{t} service{i}")
            .Append("ILoggerFactory? loggerFactory = null");
        _writer.WriteAttributes();
        using (_writer.Block($"public {_model.TypeNames[_model.TypeNames.Count - 1]}({string.Join(", ", parameters)})"))
        {
            const string nullLoggerFactory = "global::Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance";
            _writer.WriteLine($"this._logger = (loggerFactory ?? {nullLoggerFactory}).CreateLogger(this.GetType());");
            _writer.WriteLine();

            for (var i = 0; i < _model.Services.Count; i++)
                _writer.WriteLine($"this._service{i} = service{i};");
        }

        //Write view model methods
        foreach (var method in _model.Methods)
        {
            _writer.WriteLine();
            if (method.LoaderMethod == null)
                WriteConstructor(method);
            else
                WriteLoader(method, method.LoaderMethod);
        }

        _writer.CloseAll();
    }

    private void WriteConstructor(FactoryMethodModel vm)
    {
        _writer.WriteAttributes();
        using var _ = _writer.Block($"public {vm.ViewModelType} {vm.ViewModelName}({string.Join(", ", vm.Parameters)})");
        _writer.WriteTryCatch(
            () => _writer.WriteLine($"return new {vm.ViewModelType}({string.Join(", ", vm.Arguments)});"),
            () =>
            {
                LogError("Error constructing {ViewModel}", $"typeof({vm.ViewModelType})");
                _writer.WriteLine("throw;");
            });
    }

    private void WriteLoader(FactoryMethodModel vm, string loaderMethod)
    {
        const string task = "global::System.Threading.Tasks.Task";

        var parameters = vm.Parameters.Append("global::System.Threading.CancellationToken ct");
        _writer.WriteAttributes();
        using var _ = _writer.Block($"public async {task}<{vm.ViewModelType}> Load{vm.ViewModelName}Async({string.Join(", ", parameters)})");
        _writer.WriteTryCatch(
            () => _writer.WriteLine($"return await {vm.ViewModelType}.{loaderMethod}({string.Join(", ", vm.Arguments)});"),
            () =>
            {
                LogError("Error calling loader {LoaderMethod} for {ViewModel}",
                    loaderMethod.ToStringLiteral(), $"typeof({vm.ViewModelType})");
                _writer.WriteLine("throw;");
            });
    }

    private void LogError([StructuredMessageTemplate] string message, params string[] args)
    {
        var argList = string.Join(", ", args);

        _writer.WriteLine($"_logger.LogError(ex, {message.ToStringLiteral()}, args: new object[]{{{argList}}});");
    }
}
