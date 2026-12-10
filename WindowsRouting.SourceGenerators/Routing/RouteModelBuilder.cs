using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using WindowsRouting.SourceGenerators.Diagnostics;
using WindowsRouting.SourceGenerators.Framework;

namespace WindowsRouting.SourceGenerators.Routing;

/// <summary>
/// Builds the routes of one member marked with <c>[LoaderRoute]</c>. Runs in the pipeline transform,
/// the only place symbols are read: everything it returns is an equatable model.
/// </summary>
internal sealed class RouteModelBuilder
{
    /// <summary>
    /// Matches a route parameter in the form of {Name}. An optional ? can be added at the end
    /// </summary>
    private static readonly Regex RouteParameterRegex = new(
        @"^{(?<Name>\w+)(?<Optional>\??)}$",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private readonly IMethodSymbol _member;
    private readonly INamedTypeSymbol _viewModel;
    private readonly string _display;
    private readonly LocationInfo? _location;
    private readonly CancellationToken _cancellationToken;
    private readonly List<DiagnosticInfo> _diagnostics = [];

    private RouteModelBuilder(IMethodSymbol member, CancellationToken cancellationToken)
    {
        _member = member;
        _viewModel = member.ContainingType;
        _display = member.ToDisplayString();
        _location = LocationInfo.From(member.Locations.FirstOrDefault());
        _cancellationToken = cancellationToken;
    }

    public static RouteMemberResult Build(IMethodSymbol member, IEnumerable<AttributeData> attributes, CancellationToken cancellationToken)
    {
        var builder = new RouteModelBuilder(member, cancellationToken);
        var routes = builder.BuildRoutes(attributes);
        return new RouteMemberResult(builder._location, routes.ToEquatableArray(), builder._diagnostics.ToEquatableArray());
    }

    private void Report(DiagnosticDescriptor descriptor, LocationInfo? location, params object?[] args) =>
        _diagnostics.Add(DiagnosticInfo.Create(descriptor, location ?? _location, args));

    private static LocationInfo? Location(ISymbol symbol) => LocationInfo.From(symbol.Locations.FirstOrDefault());

    private List<RouteEntry> BuildRoutes(IEnumerable<AttributeData> attributes)
    {
        var routes = new List<RouteEntry>();
        if (!ValidateMember(out var kind) || !ValidateParameters(out var argumentTypes))
            return routes;

        var memberName = kind == RouteMemberKind.Constructor ? ".ctor" : _member.Name;
        var memberParameterTypes = _member.Parameters.Select(p => p.Type.ToFullyQualifiedName()).ToEquatableArray();

        var ordered = attributes
            .Select(a => (Attribute: a, Syntax: a.ApplicationSyntaxReference))
            .OrderBy(a => a.Syntax?.Span.Start ?? 0);
        foreach (var (attribute, syntax) in ordered)
        {
            _cancellationToken.ThrowIfCancellationRequested();

            if (attribute.ConstructorArguments.Length != 1 || attribute.ConstructorArguments[0].Value is not string template)
                continue; //Invalid attribute usage, reported by the compiler

            var location = LocationInfo.From(syntax, _cancellationToken) ?? _location;
            if (!TryParseTemplate(template, location, out var segments)
                || !TryBindArguments(template, location, segments, out var arguments))
                continue;

            routes.Add(new RouteEntry(new RouteModel(
                template,
                _display,
                _viewModel.ToFullyQualifiedName(),
                kind,
                memberName,
                memberParameterTypes,
                argumentTypes,
                segments.Select(s => s.ToModel()).ToEquatableArray(),
                arguments.ToEquatableArray()), location));
        }
        return routes;
    }

    private bool ValidateMember(out RouteMemberKind kind)
    {
        kind = RouteMemberKind.Constructor;
        switch (_member.MethodKind)
        {
            case MethodKind.Constructor:
                break;
            case MethodKind.Ordinary when _member.IsStatic:
                kind = RouteMemberKind.Method;
                break;
            default:
                Report(Descriptors.InvalidRouteMember, _location, _display);
                return false;
        }

        if (_member.IsGenericMethod || _member.IsInGenericType())
        {
            Report(Descriptors.RouteMemberGeneric, _location, _display);
            return false;
        }

        if (!_member.IsAccessibleWithinAssembly())
        {
            Report(Descriptors.RouteMemberNotAccessible, _location, _display);
            return false;
        }

        if (kind == RouteMemberKind.Constructor)
        {
            if (!_viewModel.IsAbstract) return true;
            Report(Descriptors.RouteViewModelAbstract, _location, _display);
            return false;
        }

        //Static method: must return the view model, or a Task of it
        if (SymbolEqualityComparer.Default.Equals(_member.ReturnType, _viewModel))
            return true;
        if (_member.ReturnType.IsTaskOf(_viewModel))
        {
            kind = RouteMemberKind.AsyncMethod;
            return true;
        }
        Report(Descriptors.IncorrectRouteReturnType, _location, _display);
        return false;
    }

    /// <summary>
    /// Checks that do not depend on the route template
    /// </summary>
    private bool ValidateParameters(out EquatableArray<string> argumentTypes)
    {
        var valid = true;
        var types = new List<string>();
        foreach (var p in _member.Parameters)
        {
            if (p.RefKind != RefKind.None)
            {
                Report(Descriptors.UnsupportedRouteParameter, Location(p), p.Name);
                valid = false;
                continue;
            }

            if (p.HasWindowsRoutingAttribute(KnownNames.FromParametersAttribute))
            {
                var type = p.Type.ToFullyQualifiedName();
                if (types.Contains(type))
                {
                    Report(Descriptors.DuplicateArgumentType, Location(p), p.Name, p.Type.ToDisplayString());
                    valid = false;
                }
                types.Add(type);
            }
            else if (p.HasWindowsRoutingAttribute(KnownNames.FromLoaderQueryAttribute)
                     && p.Type.SpecialType != SpecialType.System_String)
            {
                Report(Descriptors.QueryParameterNotString, Location(p), p.Name);
                valid = false;
            }
        }

        if (types.Count > KnownNames.MaxArguments)
        {
            Report(Descriptors.TooManyArguments, _location, _display, types.Count);
            valid = false;
        }

        argumentTypes = types.ToEquatableArray();
        return valid;
    }

    private bool TryParseTemplate(string template, LocationInfo? location, out List<Segment> segments)
    {
        segments = [];
        var valid = true;
        var split = template.Split('/');
        for (var i = 0; i < split.Length; i++)
        {
            var text = split[i];
            var match = RouteParameterRegex.Match(text);
            if (match.Success)
            {
                var name = match.Groups["Name"].Value;
                var optional = match.Groups["Optional"].Length > 0;
                if (optional && i != split.Length - 1)
                {
                    Report(Descriptors.OptionalRouteParameterNotLast, location, name, template);
                    valid = false;
                }
                segments.Add(new Segment(name, isParameter: true, optional));
            }
            else if (text.IndexOfAny(['{', '}']) >= 0)
            {
                Report(Descriptors.InvalidRouteSegment, location, text, template);
                valid = false;
            }
            else
            {
                segments.Add(new Segment(text, isParameter: false, optional: false));
            }
        }

        var duplicates = segments
            .Where(s => s.IsParameter)
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1);
        foreach (var d in duplicates)
        {
            Report(Descriptors.DuplicateRouteParameter, location, d.Key, template);
            valid = false;
        }
        return valid;
    }

    private bool TryBindArguments(string template, LocationInfo? location, List<Segment> segments, out List<ArgumentModel> arguments)
    {
        arguments = [];
        var valid = true;
        foreach (var p in _member.Parameters)
        {
            var type = p.Type.ToFullyQualifiedName();
            if (p.Type.IsCancellationToken())
            {
                arguments.Add(new ArgumentModel(ArgumentKind.CancellationToken, type, p.Name));
                continue;
            }
            if (p.HasWindowsRoutingAttribute(KnownNames.FromParametersAttribute))
            {
                arguments.Add(new ArgumentModel(ArgumentKind.Parameter, type, p.Name));
                continue;
            }
            if (p.HasWindowsRoutingAttribute(KnownNames.FromServicesAttribute))
            {
                arguments.Add(new ArgumentModel(ArgumentKind.Service, type, p.Name));
                continue;
            }
            if (p.GetWindowsRoutingAttribute(KnownNames.FromLoaderQueryAttribute) is { } query)
            {
                var key = query.ConstructorArguments.Length == 1 && query.ConstructorArguments[0].Value is string name
                    ? name
                    : p.Name;
                arguments.Add(new ArgumentModel(ArgumentKind.Query, type, key));
                continue;
            }

            var index = segments.FindIndex(s => s.IsParameter && s.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                Report(Descriptors.RouteParameterNotProvided, Location(p), p.Name, template);
                valid = false;
                continue;
            }
            segments[index].Matched = true;
            if (!TryBindSegment(p, segments[index]))
            {
                valid = false;
                continue;
            }
            arguments.Add(new ArgumentModel(ArgumentKind.Segment, type, p.Name, index));
        }

        foreach (var s in segments.Where(s => s is { IsParameter: true, Matched: false }))
        {
            Report(Descriptors.RouteSegmentNotOnMember, location, s.Name, template, _display);
            valid = false;
        }
        return valid;
    }

    private bool TryBindSegment(IParameterSymbol p, Segment segment)
    {
        var type = p.Type;
        if (type.SpecialType == SpecialType.System_String)
        {
            //Strings need no parsing; an omitted optional segment is null
            segment.Kind = SegmentKind.String;
            return true;
        }

        if (type.IsReferenceType)
        {
            Report(Descriptors.UnknownRouteParameterType, Location(p), p.Name, type.ToDisplayString());
            return false;
        }

        var isNullable = type.IsNullableValueType(out var underlying);
        if (segment.Optional && !isNullable)
        {
            Report(Descriptors.OptionalRouteParameterNotNullable, Location(p), p.Name);
            return false;
        }
        if (!segment.Optional && isNullable)
        {
            Report(Descriptors.RequiredRouteParameterNullable, Location(p), p.Name);
            return false;
        }
        if (isNullable)
            type = underlying;

        if (IsPrimitive(type))
            segment.Kind = SegmentKind.Primitive;
        else if (ImplementsIParsable(type) || IsStronglyTypedId(type))
            segment.Kind = SegmentKind.Parsable;
        else
        {
            Report(Descriptors.UnknownRouteParameterType, Location(p), p.Name, type.ToDisplayString());
            return false;
        }
        segment.ParseType = type.ToFullyQualifiedName();
        return true;
    }

    private static bool IsPrimitive(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_Boolean or
        SpecialType.System_Byte or
        SpecialType.System_Decimal or
        SpecialType.System_Double or
        SpecialType.System_Int16 or
        SpecialType.System_Int32 or
        SpecialType.System_Int64 or
        SpecialType.System_SByte or
        SpecialType.System_Single or
        SpecialType.System_UInt16 or
        SpecialType.System_UInt32 or
        SpecialType.System_UInt64;

    private static bool ImplementsIParsable(ITypeSymbol type) =>
        type.AllInterfaces.Any(i => i is
            {
                Name: "IParsable",
                TypeArguments.Length: 1,
                ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
            }
            && SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], type));

    /// <summary>
    /// Types generated by the StronglyTypedId library implement IParsable, but source generators cannot
    /// see each other's output: so a type with the attribute is assumed to be IParsable
    /// </summary>
    private static bool IsStronglyTypedId(ITypeSymbol type) =>
        type.GetAttributes().Any(a => a.AttributeClass is
        {
            Name: "StronglyTypedIdAttribute",
            ContainingNamespace: { Name: "StronglyTypedIds", ContainingNamespace.IsGlobalNamespace: true }
        });

    private sealed class Segment(string name, bool isParameter, bool optional)
    {
        public string Name { get; } = name;
        public bool IsParameter { get; } = isParameter;
        public bool Optional { get; } = optional;

        /// <summary>
        /// Whether a member parameter has the segment's name
        /// </summary>
        public bool Matched { get; set; }

        /// <summary>
        /// Literal until a parameter binds to it
        /// </summary>
        public SegmentKind Kind { get; set; }

        public string? ParseType { get; set; }

        public SegmentModel ToModel() => new(Name, Kind, ParseType, Optional);
    }
}
