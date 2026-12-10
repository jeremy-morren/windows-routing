using Microsoft.CodeAnalysis;

namespace WindowsRouting.SourceGenerators.Symbols;

internal interface IToken
{
    public Location Location { get; }
}