param([Parameter(Mandatory)][string]$Folder, [Parameter(Mandatory)][version]$Version)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$folder = (Resolve-Path $Folder).Path
$portable = [IO.Compression.ZipFile]::Open("$folder/SplitPlay-win-Portable.zip", 'Update')
$full = [IO.Compression.ZipFile]::OpenRead("$folder/SplitPlay-$Version-full.nupkg")
try {
    $stream = $portable.CreateEntry("SplitPlay-$Version.seed").Open()
    $seed = [IO.Compression.ZipArchive]::new($stream, 'Create')
    try {
        foreach ($file in $full.Entries) {
            $name = $file.FullName
            $entry = $seed.CreateEntry($name)
            if ($name.StartsWith('lib/app/')) {
                $relative = switch ($name) {
                    'lib/app/Squirrel.exe' { 'Update.exe' }
                    'lib/app/SplitPlay_ExecutionStub.exe' { 'SplitPlay.exe' }
                    default { 'current/' + $name.Substring(8) }
                }
                $match = $portable.GetEntry($relative)
                if (!$match -or $match.Length -ne $file.Length -or $match.Crc32 -ne $file.Crc32) {
                    throw "Different contents in portable archive for $name"
                }
            } else {
                $src = $file.Open()
                $dst = $entry.Open()
                try { $src.CopyTo($dst) } finally { $dst.Dispose(); $src.Dispose() }
            }
        }
    } finally { $seed.Dispose(); $stream.Dispose() }
} finally { $full.Dispose(); $portable.Dispose() }
