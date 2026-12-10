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

        if (_model.Namespace != null)
        {
            _writer.WriteLine($"namespace {_model.Namespace}");
            _writer.WriteLineThenPush('{');
        }
        foreach (var name in _model.TypeNames)
        {
            _writer.WriteAttributes();
            _writer.WriteLine($"partial class {name}");
            _writer.WriteLineThenPush('{');
        }

        _writer.WriteLine("private readonly ILogger _logger;");
        _writer.WriteLine();

        //Create readonly fields for services
        for (var i = 0; i < _model.Services.Count; i++)
            _writer.WriteLine($"private readonly {_model.Services[i]} _service{i};");

        _writer.WriteLine();

        //Create readonly fields for shared state
        for (var i = 0; i < _model.SharedState.Count; i++)
        {
            var type = _model.SharedState[i];
            _writer.WriteLine($"private readonly {type} _state{i} = new {type}();");
        }

        _writer.WriteLine();

        //Generate DI constructor
        _writer.WriteAttributes();
        _writer.Write($"public {_model.TypeNames[_model.TypeNames.Count - 1]}(");

        _writer.WriteParameters(_model.Services, (t, i) => $"{t} service{i}");

        if (_model.Services.Count > 0)
            _writer.WriteRaw(", ");
        _writer.WriteRawLine("ILoggerFactory? loggerFactory = null)");

        _writer.WriteLineThenPush('{');

        const string nullLoggerFactory = "global::Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance";
        _writer.WriteLine($"this._logger = (loggerFactory ?? {nullLoggerFactory}).CreateLogger(this.GetType());");
        _writer.WriteLine();

        for (var i = 0; i < _model.Services.Count; i++)
            _writer.WriteLine($"this._service{i} = service{i};");
        _writer.PopThenWriteLine('}');

        //Write view model methods
        foreach (var method in _model.Methods)
        {
            _writer.WriteLine();
            if (method.LoaderMethod == null)
                WriteConstructor(method);
            else
                WriteLoader(method, method.LoaderMethod);
        }

        _writer.PopAll();
    }

    private void WriteConstructor(FactoryMethodModel vm)
    {
        _writer.WriteAttributes();

        _writer.Write($"public {vm.ViewModelType} {vm.ViewModelName}(");
        _writer.WriteRaw(string.Join(", ", vm.Parameters));
        _writer.WriteRawLine(')');
        _writer.WriteLineThenPush('{');

        _writer.WriteTryCatch(() =>
            {
                _writer.WriteLine($"return new {vm.ViewModelType}({string.Join(", ", vm.Arguments)});");
            },
            () =>
            {
                LogError("Error constructing {ViewModel}", $"typeof({vm.ViewModelType})");
                _writer.WriteLine("throw;");
            });

        _writer.PopThenWriteLine('}');
    }

    private void WriteLoader(FactoryMethodModel vm, string loaderMethod)
    {
        const string task = "global::System.Threading.Tasks.Task";

        _writer.WriteAttributes();
        _writer.Write($"public async {task}<{vm.ViewModelType}> Load{vm.ViewModelName}Async(");
        _writer.WriteRaw(string.Join(", ", vm.Parameters));
        if (vm.Parameters.Count > 0)
            _writer.WriteRaw(", ");
        _writer.WriteRawLine("global::System.Threading.CancellationToken ct)");
        _writer.WriteLineThenPush('{');

        _writer.WriteTryCatch(() =>
            {
                _writer.WriteLine($"return await {vm.ViewModelType}.{loaderMethod}({string.Join(", ", vm.Arguments)});");
            },
            () =>
            {
                LogError("Error calling loader {LoaderMethod} for {ViewModel}",
                    loaderMethod.ToStringLiteral(), $"typeof({vm.ViewModelType})");

                _writer.WriteLine("throw;");
            });

        _writer.PopThenWriteLine('}');
    }

    private void LogError([StructuredMessageTemplate] string message, params string[] args)
    {
        var argList = string.Join(", ", args);

        _writer.WriteLine($"_logger.LogError(ex, {message.ToStringLiteral()}, args: new object[]{{{argList}}});");
    }
}
