#Requires -Version 7.6
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PortableZip,
    [string]$Output = (Join-Path $PSScriptRoot 'build'),
    [switch]$RebuildRenderer,
    [string]$VS
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64') {
    throw 'Use PowerShell x64 on Windows.'
}
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
$source = Join-Path $PSScriptRoot 'src'
if ($Output.StartsWith("$source\", [StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $Output)) {
    throw 'Choose a new output directory outside src.'
}

# Read the runtime and reserved artwork from the exact public release.
$expected = '1189803f1aa23dec2216086e6ed2605ae55aa52847f6e8865fc6eba36f6e27f7'
$inputFile = [IO.File]::OpenRead((Get-Item -LiteralPath $PortableZip).FullName)
$app = Join-Path $Output 'app'
$work = Join-Path $Output 'work'
try {
    if ((Get-FileHash -InputStream $inputFile -Algorithm SHA256).Hash -ine $expected) {
        throw 'Wrong archive. Supply the original MIU AI PET V0.9.1 portable ZIP for Windows x64.'
    }
    $inputFile.Position = 0
    $archive = [IO.Compression.ZipArchive]::new($inputFile, [IO.Compression.ZipArchiveMode]::Read)
    $prefix = 'MIU-AI-PET-V0.9.1-Portable/'
    $null = New-Item -ItemType Directory -Path $Output
    $null = [IO.Directory]::CreateDirectory($work)
    foreach ($entry in $archive.Entries) {
        if (!$entry.FullName.StartsWith($prefix)) { throw 'Unexpected portable archive layout.' }
        $relative = $entry.FullName.Substring($prefix.Length)
        if (!$entry.Name) { continue }
        if ($relative -eq 'MIU-AI-PET.dll') {
            $bytes = [IO.MemoryStream]::new()
            $stream = $entry.Open()
            try {
                $stream.CopyTo($bytes)
                $resources = [Reflection.Assembly]::Load($bytes.ToArray())
            } finally { $stream.Dispose(); $bytes.Dispose() }
            continue
        }
        if ($relative -eq 'MIU.Renderer.dll' -and $RebuildRenderer) { continue }
        $destination = [IO.Path]::GetFullPath($relative, $app)
        if (!$destination.StartsWith("$app\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid archive path.' }
        $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destination)
    }
} finally {
    if ($archive) { $archive.Dispose() }
    $inputFile.Dispose()
}

# Keep the managed identity aligned when reusing the V0.9.1 runtime.
$deps = Join-Path $app 'MIU-AI-PET.deps.json'
[IO.File]::WriteAllText($deps, [IO.File]::ReadAllText($deps).Replace('MIU-AI-PET/0.9.1','MIU-AI-PET/0.9.2'))

# Fill just two fixed title paths and the static fallback, leaving the checkout untouched.
Copy-Item -LiteralPath $source -Destination $work -Recurse
$ui = Join-Path $work 'src/UI'
$reader = [IO.StreamReader]::new($resources.GetManifestResourceStream('Styles.xaml'))
try { $styles = $reader.ReadToEnd() } finally { $reader.Dispose() }
$art = [regex]::Match($styles, '(?m)^<PathGeometry x:Key="filmMake" [^\r\n]+/>\r?\n<PathGeometry x:Key="filmWish" [^\r\n]+/>')
if (!$art.Success) { throw 'Missing title artwork.' }
$xaml = Join-Path $ui 'Styles.xaml'
[IO.File]::WriteAllText($xaml, [IO.File]::ReadAllText($xaml).Replace('<!-- MIU_TITLE_GEOMETRY -->', $art.Value))
$rest = [IO.Directory]::CreateDirectory((Join-Path $work 'assets/appearance/rest'))
Copy-Item -LiteralPath (Join-Path $app 'assets/appearance/rest/idle.png') -Destination $rest.FullName

foreach ($path in 'version.json','assets/animation-config.json','assets/native-pet/miu-ai-pet/pet.json','scripts/ffmpeg326-lock.json') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $path) -Destination (Join-Path $app $path)
}
foreach ($script in Get-ChildItem -LiteralPath "$app/scripts" -Filter '*.ps1') {
    Copy-Item -LiteralPath "$PSScriptRoot/scripts/$($script.Name)" -Destination $script.FullName
}
Copy-Item -LiteralPath "$PSScriptRoot/LICENSE" -Destination "$app/MIU-LICENSE.txt"
Copy-Item -LiteralPath "$PSScriptRoot/THIRD-PARTY-NOTICES.txt" -Destination "$app/MIU-NOTICES.txt"

if ($RebuildRenderer) {
    $null = [IO.Directory]::CreateDirectory("$work/scripts")
    Copy-Item -LiteralPath "$PSScriptRoot/scripts/Build-Renderer.ps1" -Destination "$work/scripts"
    & "$work/scripts/Build-Renderer.ps1" -VS $VS
    Copy-Item -LiteralPath "$work/src/Rendering/MIU.Renderer.dll" -Destination $app
}
& "$PSScriptRoot/scripts/Compile-Living328.ps1" -Project $work -App $app
