using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// Marks that a <see cref="string"/> parameter is optional, and should be loaded from the query string
/// </summary>
[PublicAPI, MeansImplicitUse(ImplicitUseTargetFlags.Itself)]
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FromLoaderQueryAttribute : Attribute
{
    /// <summary>
    /// The query string key; the parameter name when <c>null</c>
    /// </summary>
    public string? Name { get; }

    /// <summary>
    /// Loads the parameter from the query string key with the parameter's name
    /// </summary>
    public FromLoaderQueryAttribute() { }

    /// <summary>
    /// Loads the parameter from the given query string key
    /// </summary>
    public FromLoaderQueryAttribute(string? name)
    {
        Name = name;
    }
}
