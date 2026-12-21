param(
    [Parameter(Mandatory)][string]$BasePackage,
    [Parameter(Mandatory)][string]$Delta,
    [Parameter(Mandatory)][string]$ExpectedPackage
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Repacked ZIPs can have different timestamps and compression. Compare their payloads.
function Get-PackageContents([string]$Path) {
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
    try {
        $files = @{}
        foreach ($entry in $archive.Entries) {
            if (!$entry.Name) { continue }
            $inputStream = $entry.Open()
            try {
                $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($inputStream))
                $files.Add($entry.FullName, $hash)
            } finally { $inputStream.Dispose() }
        }
        return $files
    } finally { $archive.Dispose() }
}

$result = Join-Path $PWD "bin/verified-$([guid]::NewGuid()).nupkg"
try {
    & ./bin/tools/vpk.exe delta patch --base $BasePackage --patch $Delta --output $result
    if ($LASTEXITCODE) { throw 'Could not reconstruct the release from the previous version' }
    $expected = Get-PackageContents $ExpectedPackage
    $actual = Get-PackageContents $result
    if (!$expected.Count -or $actual.Count -ne $expected.Count) { throw 'Patch file count mismatch' }
    foreach ($name in $expected.Keys) {
        if ($expected[$name] -ne $actual[$name]) { throw "Patch mismatch for $name" }
    }
    Write-Host "Verified $($expected.Count) files. Patch size $((Get-Item $Delta).Length) bytes."
} finally {
    if (Test-Path -LiteralPath $result) { Remove-Item -LiteralPath $result }
}
