using JetBrains.Annotations;

namespace WindowsRouting;

/// <summary>
/// Marks the class that registers this project's routes
/// </summary>
/// <remarks>
/// The class must be a non-generic, top-level <c>partial class</c>, and a project may have only one.
/// The source generator implements <see cref="IWindowsRoutingContext"/> on it with every
/// <see cref="LoaderRouteAttribute"/> in the project. Pass an instance to <see cref="WindowsRouter"/>.
/// </remarks>
[PublicAPI]
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class WindowsRoutingContextAttribute : Attribute;
