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
            if (a.AttributeClass is { } c && c.Name == name && c.ContainingNamespace is
                {
                    Name: KnownNames.Namespace,
                    ContainingNamespace.IsGlobalNamespace: true
                })
                return a;
        }
        return null;
    }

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
