$artifacts = Join-Path $PSScriptRoot "Artifacts"

function Get-Version()
{
    #Note: Packages sort lexically
    $last = Get-ChildItem (Join-Path $artifacts "WindowsRouting.*.nupkg") `
        | Where-Object { $_.Name -notlike "*.snupkg" } `
        | Sort-Object -Property Name -Descending `
        | Select-Object -First 1

    if ($null -eq $last) {
        [Version]::New(0, 1, 0)
        return
    }

    $fileName = $last.BaseName
    $v = [Version]::New($fileName.Substring("WindowsRouting.".Length))
    [Version]::New($v.Major, $v.Minor, $v.Build + 1)
}

$version = (Get-Version).ToString()

Write-Host "Packing WindowsRouting ${version}" -ForegroundColor Cyan

# One package: the library in lib/, the generator in analyzers/dotnet/cs
dotnet pack (Join-Path $PSScriptRoot "WindowsRouting/WindowsRouting.csproj") `
    -c Release "-p:Version=${version}" `
    -o $artifacts
if ($LASTEXITCODE -ne 0) { throw "dotnet pack failed" }

Copy-Item -Path (Join-Path $artifacts "WindowsRouting.${version}.nupkg") -Destination (Join-Path $artifacts "WindowsRouting.${version}.zip")

$version #Return version
