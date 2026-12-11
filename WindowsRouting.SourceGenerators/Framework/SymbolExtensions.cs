using Microsoft.CodeAnalysis;

namespace WindowsRouting.SourceGenerators.Framework;

internal static class SymbolExtensions
{
    /// <summary>
    /// Fully qualified name with <c>global::</c>, usable in <c>typeof</c> and as a generic argument
    /// </summary>
    public static string ToFullyQualifiedName(this ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>
    /// Checks for an attribute declared in the WindowsRouting namespace
    /// </summary>
    public static bool HasWindowsRoutingAttribute(this ISymbol symbol, string name) =>
        symbol.GetWindowsRoutingAttribute(name) != null;

    public static AttributeData? GetWindowsRoutingAttribute(this ISymbol symbol, string name)
    {
        foreach (var a in symbol.GetAttributes())
        {
            if (a.IsWindowsRoutingAttribute(name))
                return a;
        }
        return null;
    }

    /// <summary>
    /// Checks the attribute is the one named <paramref name="name"/> in the WindowsRouting namespace:
    /// a same-named attribute from another library is not ours
    /// </summary>
    public static bool IsWindowsRoutingAttribute(this AttributeData attribute, string name) =>
        attribute.AttributeClass is { } c
        && c.Name == name
        && c.ContainingNamespace is { Name: KnownNames.Namespace, ContainingNamespace.IsGlobalNamespace: true };

    /// <summary>
    /// Where to report a diagnostic for the symbol: its first location in source
    /// </summary>
    public static Location GetLocation(this ISymbol symbol) =>
        symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? symbol.Locations.FirstOrDefault() ?? Location.None;

    /// <summary>
    /// Whether the type is annotated as nullable (<c>T?</c>)
    /// </summary>
    public static bool IsNullable(this ITypeSymbol type) => type.NullableAnnotation == NullableAnnotation.Annotated;

    /// <summary>
    /// Whether the symbol is declared public or internal, i.e. accessible within its assembly if its containing types are
    /// </summary>
    public static bool IsPublicOrInternal(this ISymbol symbol) =>
        symbol.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

    public static bool IsCancellationToken(this ITypeSymbol type) =>
        type is
        {
            Name: "CancellationToken",
            ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
        };

    /// <summary>
    /// Checks if <paramref name="type"/> is <c>Task&lt;<paramref name="result"/>&gt;</c>
    /// </summary>
    public static bool IsTaskOf(this ITypeSymbol type, ITypeSymbol result) =>
        type is INamedTypeSymbol
        {
            Name: "Task",
            TypeArguments.Length: 1,
            ContainingNamespace:
            {
                Name: "Tasks",
                ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
            }
        } task
        && SymbolEqualityComparer.Default.Equals(task.TypeArguments[0], result);

    /// <summary>
    /// Checks if <paramref name="type"/> is <c>Nullable&lt;T&gt;</c>
    /// </summary>
    public static bool IsNullableValueType(this ITypeSymbol type, out ITypeSymbol underlying)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } named)
        {
            underlying = named.TypeArguments[0];
            return true;
        }
        underlying = null!;
        return false;
    }

    /// <summary>
    /// Whether code elsewhere in the assembly can access the symbol (and every type containing it)
    /// </summary>
    public static bool IsAccessibleWithinAssembly(this ISymbol symbol)
    {
        for (var s = symbol; s != null && s is not INamespaceSymbol; s = s.ContainingSymbol)
        {
            if (s.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal))
                return false;
        }
        return true;
    }

    public static bool IsInGenericType(this ISymbol symbol)
    {
        for (var t = symbol.ContainingType; t != null; t = t.ContainingType)
        {
            if (t.IsGenericType) return true;
        }
        return false;
    }
}
