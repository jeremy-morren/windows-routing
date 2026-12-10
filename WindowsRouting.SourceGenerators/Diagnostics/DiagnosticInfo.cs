using Microsoft.CodeAnalysis;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.Diagnostics;

/// <summary>
/// A diagnostic that can be held in a pipeline model, and reported when the model reaches the output stage
/// </summary>
internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo? Location, EquatableArray<string> MessageArgs)
{
    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, LocationInfo? location, params object?[] messageArgs) =>
        new(descriptor, location, messageArgs.Select(a => a?.ToString() ?? string.Empty).ToEquatableArray());

    // ReSharper disable once CoVariantArrayConversion
    public Diagnostic ToDiagnostic() =>
        Diagnostic.Create(Descriptor, Location?.ToLocation() ?? Microsoft.CodeAnalysis.Location.None, MessageArgs.ToArray());
}
