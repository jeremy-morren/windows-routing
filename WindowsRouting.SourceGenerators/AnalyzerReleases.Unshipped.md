; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
WR0001 | WindowsRouting.Generator | Error | Unexpected error generating view model factory
WR0002 | WindowsRouting.Generator | Error | Unexpected error generating routes
WR1001 | WindowsRouting.Factory | Error | View model factory must be partial
WR1002 | WindowsRouting.Factory | Error | View model factory cannot be generic
WR1003 | WindowsRouting.Factory | Error | Duplicate view model type
WR1004 | WindowsRouting.Factory | Error | View model must be a reference type
WR1005 | WindowsRouting.Factory | Error | View model cannot be abstract
WR1006 | WindowsRouting.Factory | Error | Multiple constructors defined on view model
WR1007 | WindowsRouting.Factory | Error | Shared state must be a reference type
WR1008 | WindowsRouting.Factory | Error | Shared state cannot be abstract
WR1009 | WindowsRouting.Factory | Error | Shared state must have a parameterless constructor
WR1010 | WindowsRouting.Factory | Error | Incorrect loader method signature
WR2001 | WindowsRouting.Routing | Error | Routing context must be partial
WR2002 | WindowsRouting.Routing | Error | Routing context must be a non-generic, top-level class
WR2003 | WindowsRouting.Routing | Error | Multiple routing contexts in one project
WR2004 | WindowsRouting.Routing | Warning | Routes declared without a routing context
WR3001 | WindowsRouting.Routing | Error | Route must be declared on a constructor or static method
WR3002 | WindowsRouting.Routing | Error | Incorrect route method signature
WR3003 | WindowsRouting.Routing | Error | Route member must be accessible
WR3004 | WindowsRouting.Routing | Error | Route member cannot be generic
WR3005 | WindowsRouting.Routing | Error | Route constructor cannot be on an abstract type
WR3006 | WindowsRouting.Routing | Error | Unsupported route parameter
WR3007 | WindowsRouting.Routing | Error | Duplicate route parameter
WR3008 | WindowsRouting.Routing | Error | Optional parameter is not last segment
WR3009 | WindowsRouting.Routing | Error | Unsupported route parameter type
WR3010 | WindowsRouting.Routing | Error | Optional route parameter must be nullable
WR3011 | WindowsRouting.Routing | Error | Required route parameter cannot be nullable
WR3012 | WindowsRouting.Routing | Error | Parameter not provided by route
WR3013 | WindowsRouting.Routing | Error | Route segment parameter not found on member
WR3014 | WindowsRouting.Routing | Error | Query parameter must be a string
WR3015 | WindowsRouting.Routing | Error | Duplicate [FromParameters] type
WR3016 | WindowsRouting.Routing | Error | Too many [FromParameters] parameters
WR3017 | WindowsRouting.Routing | Error | Duplicate route
WR3018 | WindowsRouting.Routing | Error | Invalid route segment
WR3019 | WindowsRouting.Routing | Error | Unknown route constraint
WR3020 | WindowsRouting.Routing | Error | Invalid route constraint arguments
WR3021 | WindowsRouting.Routing | Error | Route constraint does not match parameter type
