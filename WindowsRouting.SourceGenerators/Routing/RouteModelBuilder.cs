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

        var methodName = kind == RouteMemberKind.Constructor ? null : _member.Name;
        var memberParameterTypes = _member.Parameters.Select(p => p.Type.ToFullyQualifiedName()).ToEquatableArray();
        var obsoleteDiagnosticIds = GetObsoleteDiagnosticIds();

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
                methodName,
                _member.DeclaredAccessibility == Accessibility.Public,
                memberParameterTypes,
                argumentTypes,
                segments.Select(s => s.ToModel()).ToEquatableArray(),
                arguments.ToEquatableArray(),
                obsoleteDiagnosticIds), location));
        }
        return routes;
    }

    /// <summary>
    /// The custom diagnostic IDs (<c>[Obsolete(DiagnosticId = ...)]</c>) of the obsolete symbols the generated code uses:
    /// the member, the types containing it and its parameter types. The plain obsolete warnings (CS0612, CS0618) are
    /// disabled for every generated file.
    /// </summary>
    private EquatableArray<string> GetObsoleteDiagnosticIds()
    {
        var symbols = new List<ISymbol>();
        for (ISymbol? s = _member; s != null; s = s.ContainingType)
            symbols.Add(s);
        foreach (var p in _member.Parameters)
        {
            var type = p.Type.IsNullableValueType(out var underlying) ? underlying : p.Type;
            for (ISymbol? s = type; s != null; s = s.ContainingType)
                symbols.Add(s);
        }

        return symbols
            .SelectMany(s => s.GetAttributes())
            .Where(a => a.AttributeClass?.ToDisplayString() == KnownNames.ObsoleteAttribute)
            .SelectMany(a => a.NamedArguments)
            .Where(a => a.Key == "DiagnosticId" && a.Value.Value is string { Length: > 0 })
            .Select(a => (string)a.Value.Value!)
            .Distinct()
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToEquatableArray();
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
            if (TryParseParameter(text, out var name, out var optional, out var constraints))
            {
                if (optional && i != split.Length - 1)
                {
                    Report(Descriptors.OptionalRouteParameterNotLast, location, name, template);
                    valid = false;
                }
                var segment = new Segment(name, isParameter: true, optional);
                foreach (var (constraintName, arguments) in constraints)
                {
                    if (!KnownConstraints.ByName.TryGetValue(constraintName, out var known))
                    {
                        Report(Descriptors.UnknownRouteConstraint, location, name, template, constraintName, KnownConstraints.Names);
                        valid = false;
                    }
                    else if (!KnownConstraints.TryParseArguments(known, arguments, out var normalized, out var error))
                    {
                        Report(Descriptors.InvalidRouteConstraintArguments, location, known.Name, name, template, error);
                        valid = false;
                    }
                    else
                    {
                        segment.Constraints.Add(new ConstraintModel(known.Name, known.Method, known.Type, normalized.ToEquatableArray()));
                    }
                }
                segments.Add(segment);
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

    /// <summary>
    /// Parses a parameter segment as ASP.NET Core does: <c>{name}</c>, <c>{name?}</c>, <c>{name:constraint}</c>,
    /// <c>{name:constraint(arguments):constraint?}</c>
    /// </summary>
    /// <remarks>
    /// A constraint's arguments end at the first <c>)</c> followed by <c>:</c>, or by <c>?</c> or nothing at the end,
    /// so a regular expression may contain parentheses. Braces in arguments may be doubled, as ASP.NET Core requires:
    /// <c>{code:regex(^\d{{3}}$)}</c>.
    /// </remarks>
    internal static bool TryParseParameter(string text,
        out string name,
        out bool optional,
        out List<(string Name, string? Arguments)> constraints)
    {
        name = "";
        optional = false;
        constraints = [];
        if (text.Length < 3 || text[0] != '{' || text[text.Length - 1] != '}')
            return false;

        var inner = text.Substring(1, text.Length - 2);
        var i = 0;
        while (i < inner.Length && (char.IsLetterOrDigit(inner[i]) || inner[i] == '_'))
            i++;
        if (i == 0)
            return false;
        name = inner.Substring(0, i);

        while (i < inner.Length && inner[i] == ':')
        {
            var start = ++i;
            while (i < inner.Length && char.IsLetterOrDigit(inner[i]))
                i++;
            if (i == start)
                return false;
            var constraint = inner.Substring(start, i - start);

            string? arguments = null;
            if (i < inner.Length && inner[i] == '(')
            {
                var close = -1;
                for (var j = i + 1; j < inner.Length && close < 0; j++)
                {
                    if (inner[j] != ')')
                        continue;
                    var remaining = inner.Length - j - 1;
                    if (remaining == 0 || inner[j + 1] == ':' || (remaining == 1 && inner[j + 1] == '?'))
                        close = j;
                }
                if (close < 0)
                    return false;
                arguments = inner.Substring(i + 1, close - i - 1).Replace("{{", "{").Replace("}}", "}");
                i = close + 1;
            }
            constraints.Add((constraint, arguments));
        }

        if (i < inner.Length && inner[i] == '?')
        {
            optional = true;
            i++;
        }
        return i == inner.Length;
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
                //A nullable class or interface is optional. Value types (e.g. int?) are not: GetService needs a class.
                var optional = p.Type is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.Annotated };
                arguments.Add(new ArgumentModel(optional ? ArgumentKind.OptionalService : ArgumentKind.Service, type, p.Name));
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
            if (!TryBindSegment(p, segments[index], template))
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

    private bool TryBindSegment(IParameterSymbol p, Segment segment, string template)
    {
        if (!TryBindSegmentType(p, segment))
            return false;

        //A type constraint (e.g. :int) may narrow a string or another IParsable type, but on a parameter that is
        //itself one of the constraint types it must be that type: {id:guid} on an int could never match
        if (segment.ParseType != null && KnownConstraints.Types.Contains(segment.ParseType))
        {
            foreach (var c in segment.Constraints.Where(c => c.Type != null && c.Type != segment.ParseType))
            {
                Report(Descriptors.RouteConstraintTypeMismatch, Location(p), c.Name, p.Name, template, p.Type.ToDisplayString());
                return false;
            }
        }
        return true;
    }

    private bool TryBindSegmentType(IParameterSymbol p, Segment segment)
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
        else if (ImplementsParsable(type, "IParsable") || IsStronglyTypedId(type))
        {
            segment.Kind = SegmentKind.Parsable;
            //A StronglyTypedId type's interfaces are generated, so cannot be seen here: parse those from a string
            segment.SpanParsable = ImplementsParsable(type, "ISpanParsable");
        }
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

    /// <summary>
    /// Whether the type implements <c>System.IParsable&lt;T&gt;</c> or <c>System.ISpanParsable&lt;T&gt;</c> of itself
    /// </summary>
    private static bool ImplementsParsable(ITypeSymbol type, string name) =>
        type.AllInterfaces.Any(i => i.Name == name && i is
            {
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

        public bool SpanParsable { get; set; }

        public List<ConstraintModel> Constraints { get; } = [];

        public SegmentModel ToModel() => new(Name, Kind, ParseType, Optional, Constraints.ToEquatableArray(), SpanParsable);
    }
}
