using WindowsRouting.SourceGenerators.Symbols;

namespace WindowsRouting.SourceGenerators.Framework;

internal static class AttributeHelpers
{
    private static bool IsType(IAttribute attribute, string name)
    {
        //Only the WindowsRouting attributes: a same-named attribute from another library is not ours
        return attribute.Type.Name.Equals(name, StringComparison.Ordinal)
               && attribute.Type.Namespace == KnownNames.Namespace;
    }
    
    private static bool IsFromServicesAttribute(IAttribute a) => 
        IsType(a, "FromServicesAttribute");

    public static bool IsReactiveFactoryAttribute(IAttribute attribute) => 
        IsType(attribute, "ReactiveFactoryAttribute");
    
    public static bool IsLoaderRouteAttribute(IAttribute attribute) => 
        IsType(attribute, "LoaderRouteAttribute");

    public static bool HasFromServicesAttribute(IParameter parameter) =>
        parameter.Attributes.Any(IsFromServicesAttribute);
}