using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// Marks that a parameter is an argument passed to <c>WindowsRouter.CreateViewModel&lt;T1, ...&gt;</c>
/// </summary>
/// <remarks>
/// Arguments are matched by their declared type exactly: a parameter of type <c>IWindow</c> is bound from a
/// <c>CreateViewModel&lt;IWindow&gt;</c> argument, never from <c>CreateViewModel&lt;Window&gt;</c>.
/// A route may take at most 8 such parameters, each of a different type.
/// This is mainly used for objects that cannot be converted to/from a string.
/// </remarks>
[PublicAPI, MeansImplicitUse(ImplicitUseTargetFlags.Itself)]
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FromParametersAttribute : Attribute;
