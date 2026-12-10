using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace WindowsRouting.SourceGenerators.Diagnostics;

/// <summary>
/// A <see cref="Location"/> that can be held in a pipeline model: it has value equality,
/// and does not keep the syntax tree (and with it the compilation) alive
/// </summary>
internal sealed record LocationInfo(string FilePath, TextSpan TextSpan, LinePositionSpan LineSpan)
{
    public Location ToLocation() => Location.Create(FilePath, TextSpan, LineSpan);

    public static LocationInfo? From(Location? location)
    {
        if (location?.SourceTree is null) return null;
        return new LocationInfo(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
    }

    public static LocationInfo? From(SyntaxReference? reference, CancellationToken cancellationToken) =>
        reference == null ? null : From(reference.GetSyntax(cancellationToken).GetLocation());
}
