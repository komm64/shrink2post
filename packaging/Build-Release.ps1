[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [string]$OutputDirectory,

    [string]$PreviousReleasesDirectory,

    [switch]$IncludeFfmpegSource,

    [switch]$SkipVelopack
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$artifactsRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot 'artifacts'))
$releaseNotesPath = Join-Path $repoRoot 'docs\release-notes.md'
$releaseNotes = Get-Content -LiteralPath $releaseNotesPath -Raw
if ($releaseNotes -notmatch "^# Shrink2Post $([regex]::Escape($Version))(\r?\n|$)") {
    throw "docs/release-notes.md must start with '# Shrink2Post $Version'."
}

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $artifactsRoot "release-$Version"
}

$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
$allowedPrefix = $artifactsRoot.TrimEnd(
    [IO.Path]::DirectorySeparatorChar,
    [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (-not $outputRoot.StartsWith(
        $allowedPrefix,
        [StringComparison]::OrdinalIgnoreCase)) {
    throw "Release output must stay under $artifactsRoot"
}

function Invoke-Native {
    param(
        [Parameter(Mandatory)]
        [string]$FilePath,

        [Parameter(Mandatory)]
        [string[]]$Arguments
    )

    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$FilePath failed with exit code $LASTEXITCODE."
    }
}

function Get-SingleFile {
    param(
        [Parameter(Mandatory)]
        [string]$Root,

        [Parameter(Mandatory)]
        [string]$Filter
    )

    $matches = @(
        Get-ChildItem -LiteralPath $Root -Recurse -File -Filter $Filter
    )
    if ($matches.Count -ne 1) {
        throw "Expected one $Filter under $Root; found $($matches.Count)."
    }

    return $matches[0]
}

function Assert-ReleaseMetadata {
    param(
        [Parameter(Mandatory)]
        [string]$Path
    )

    $metadata = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
    if ($metadata.ProductName -ne 'Shrink2Post') {
        throw "$Path has ProductName '$($metadata.ProductName)'; expected Shrink2Post."
    }

    if ($metadata.ProductVersion -ne $Version) {
        throw "$Path has ProductVersion '$($metadata.ProductVersion)'; expected $Version."
    }
}

if (Test-Path -LiteralPath $outputRoot) {
    Remove-Item -LiteralPath $outputRoot -Recurse -Force
}

$workRoot = Join-Path $outputRoot 'work'
$publishRoot = Join-Path $outputRoot 'publish'
$releasesRoot = Join-Path $outputRoot 'releases'
$releaseAssetsRoot = Join-Path $outputRoot 'release-assets'
New-Item -ItemType Directory -Force -Path @(
    $workRoot,
    $publishRoot,
    $releasesRoot,
    $releaseAssetsRoot
) | Out-Null

if (-not [string]::IsNullOrWhiteSpace($PreviousReleasesDirectory)) {
    $previousRoot = [IO.Path]::GetFullPath($PreviousReleasesDirectory)
    if (-not (Test-Path -LiteralPath $previousRoot -PathType Container)) {
        throw "Previous releases directory does not exist: $previousRoot"
    }

    Copy-Item -Path (Join-Path $previousRoot '*') -Destination $releasesRoot `
        -Recurse -Force
}

Invoke-Native 'dotnet' @(
    'restore',
    (Join-Path $repoRoot 'tests\Shrink2Post.SmokeTests\Shrink2Post.SmokeTests.csproj')
)
Invoke-Native 'dotnet' @(
    'restore',
    (Join-Path $repoRoot 'src\Shrink2Post\Shrink2Post.csproj')
)
Invoke-Native 'dotnet' @(
    'build',
    (Join-Path $repoRoot 'src\Shrink2Post\Shrink2Post.csproj'),
    '--configuration',
    'Release',
    '--no-restore',
    "-p:Version=$Version"
)
Invoke-Native 'dotnet' @(
    'run',
    '--project',
    (Join-Path $repoRoot 'tests\Shrink2Post.SmokeTests\Shrink2Post.SmokeTests.csproj'),
    '--configuration',
    'Release',
    '--no-restore',
    "--property:Version=$Version"
)

$nativeBuildRoot = Join-Path $workRoot 'native'
Invoke-Native 'cmake' @(
    '-S',
    (Join-Path $repoRoot 'src\Shrink2PostShell'),
    '-B',
    $nativeBuildRoot,
    '-A',
    'x64',
    "-DSHRINK2POST_VERSION=$Version"
)
Invoke-Native 'cmake' @(
    '--build',
    $nativeBuildRoot,
    '--config',
    'Release'
)
Invoke-Native (
    Join-Path $nativeBuildRoot 'Release\Shrink2PostShellSmokeTest.exe'
) @(
    (Join-Path $nativeBuildRoot 'Release\Shrink2PostShell.dll')
)

Invoke-Native 'dotnet' @(
    'publish',
    (Join-Path $repoRoot 'src\Shrink2Post\Shrink2Post.csproj'),
    '--configuration',
    'Release',
    '--runtime',
    'win-x64',
    '--self-contained',
    'true',
    '--output',
    $publishRoot,
    "-p:Version=$Version"
)

Copy-Item -LiteralPath (
    Join-Path $nativeBuildRoot 'Release\Shrink2PostShell.dll'
) -Destination $publishRoot
Assert-ReleaseMetadata (Join-Path $publishRoot 'Shrink2Post.exe')
Assert-ReleaseMetadata (Join-Path $publishRoot 'Shrink2PostShell.dll')

$packageRoot = Join-Path $publishRoot 'package'
$packageAssetsRoot = Join-Path $packageRoot 'Assets'
New-Item -ItemType Directory -Force -Path $packageAssetsRoot | Out-Null

$versionParts = $Version.Split('.')
$packageVersion = "$($versionParts[0]).$($versionParts[1]).$($versionParts[2]).0"
$manifest = Get-Content -LiteralPath (
    Join-Path $repoRoot 'packaging\AppxManifest.xml'
) -Raw
$manifest = $manifest -replace (
    '(<Identity[\s\S]*?Version=")[^"]+(")'
), "`${1}$packageVersion`${2}"
Set-Content -LiteralPath (
    Join-Path $packageRoot 'AppxManifest.xml'
) -Value $manifest -Encoding utf8NoBOM
Copy-Item -Path (
    Join-Path $repoRoot 'packaging\Assets\*.png'
) -Destination $packageAssetsRoot

$ffmpegConfig = Get-Content -LiteralPath (
    Join-Path $repoRoot 'packaging\ffmpeg-release.json'
) -Raw | ConvertFrom-Json
$localFfmpegArchive = Join-Path $repoRoot 'tools\ffmpeg-release-essentials.zip'
$cacheRoot = Join-Path $artifactsRoot 'cache'
$cachedFfmpegArchive = Join-Path $cacheRoot (
    "ffmpeg-$($ffmpegConfig.version)-essentials.zip"
)
New-Item -ItemType Directory -Force -Path $cacheRoot | Out-Null

$ffmpegArchive = if (Test-Path -LiteralPath $localFfmpegArchive) {
    $localFfmpegArchive
}
else {
    if (-not (Test-Path -LiteralPath $cachedFfmpegArchive)) {
        Invoke-WebRequest -Uri $ffmpegConfig.archive_url -OutFile $cachedFfmpegArchive
    }

    $cachedFfmpegArchive
}

$actualFfmpegHash = (
    Get-FileHash -LiteralPath $ffmpegArchive -Algorithm SHA256
).Hash.ToLowerInvariant()
if ($actualFfmpegHash -ne $ffmpegConfig.archive_sha256) {
    throw "FFmpeg archive SHA-256 did not match packaging/ffmpeg-release.json."
}

$ffmpegExtractRoot = Join-Path $workRoot 'ffmpeg'
Expand-Archive -LiteralPath $ffmpegArchive -DestinationPath $ffmpegExtractRoot
$ffmpegExe = Get-SingleFile $ffmpegExtractRoot 'ffmpeg.exe'
$ffprobeExe = Get-SingleFile $ffmpegExtractRoot 'ffprobe.exe'
$ffmpegLicense = Get-SingleFile $ffmpegExtractRoot 'LICENSE'
$ffmpegReadme = Get-SingleFile $ffmpegExtractRoot 'README.txt'

$publishToolsRoot = Join-Path $publishRoot 'tools'
$ffmpegNoticesRoot = Join-Path $publishRoot 'licenses\ffmpeg'
New-Item -ItemType Directory -Force -Path @(
    $publishToolsRoot,
    $ffmpegNoticesRoot
) | Out-Null
Copy-Item -LiteralPath $ffmpegExe.FullName -Destination $publishToolsRoot
Copy-Item -LiteralPath $ffprobeExe.FullName -Destination $publishToolsRoot
Copy-Item -LiteralPath $ffmpegLicense.FullName -Destination $ffmpegNoticesRoot
Copy-Item -LiteralPath $ffmpegReadme.FullName -Destination $ffmpegNoticesRoot
Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $publishRoot
Copy-Item -LiteralPath (
    Join-Path $repoRoot 'THIRD_PARTY_NOTICES.md'
) -Destination $publishRoot

if ($IncludeFfmpegSource) {
    $sourceArchiveName = (
        "ffmpeg-$($ffmpegConfig.version)-source-$(
            $ffmpegConfig.source_commit.Substring(0, 10)
        ).zip"
    )
    Invoke-WebRequest -Uri $ffmpegConfig.source_archive_url -OutFile (
        Join-Path $releaseAssetsRoot $sourceArchiveName
    )
}

# Velopack 1.2.0 cannot apply a delta update to a file larger than 128 MiB.
$oversized = @(
    Get-ChildItem -LiteralPath $publishRoot -Recurse -File |
        Where-Object Length -gt 128MB
)
if ($oversized.Count -gt 0) {
    throw "Too large for delta updates: $(
        ($oversized | ForEach-Object { "$($_.Name) ($($_.Length) bytes)" }) -join ', '
    )"
}

if (-not $SkipVelopack) {
    Invoke-Native 'dotnet' @('tool', 'restore')
    Invoke-Native 'dotnet' @(
        'tool',
        'run',
        'vpk',
        '--',
        'pack',
        '--packId',
        'Shrink2Post',
        '--packVersion',
        $Version,
        '--packDir',
        $publishRoot,
        '--mainExe',
        'Shrink2Post.exe',
        '--packTitle',
        'Shrink2Post',
        '--packAuthors',
        'komm64',
        '--runtime',
        'win-x64',
        '--icon',
        (Join-Path $repoRoot 'assets\Shrink2Post.ico'),
        '--releaseNotes',
        $releaseNotesPath,
        '--instLicense',
        (Join-Path $repoRoot 'LICENSE'),
        '--instReadme',
        (Join-Path $repoRoot 'packaging\installer-readme.md'),
        '--instLocation',
        'PerUser',
        '--shortcuts',
        'StartMenuRoot',
        '--delta',
        'BestSize',
        '--noPortable',
        'true',
        '--outputDir',
        $releasesRoot
    )
    Assert-ReleaseMetadata (
        Join-Path $releasesRoot 'Shrink2Post-win-Setup.exe'
    )
}

$checksumTargets = @(
    Get-ChildItem -LiteralPath $releasesRoot -File -ErrorAction SilentlyContinue |
        Where-Object {
            $_.Name -eq 'Shrink2Post-win-Setup.exe' -or
            $_.Name -like "Shrink2Post-$Version-*.nupkg"
        }
    Get-ChildItem -LiteralPath (
        Join-Path $artifactsRoot "linux-$Version"
    ) -File -Filter '*.tar.gz' -ErrorAction SilentlyContinue
    Get-ChildItem -LiteralPath $releaseAssetsRoot -File -ErrorAction SilentlyContinue |
        Where-Object Name -ne 'SHA256SUMS.txt'
)
if ($checksumTargets.Count -gt 0) {
    $checksumLines = $checksumTargets |
        Sort-Object Name |
        ForEach-Object {
            $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
            "$($hash.ToLowerInvariant())  $($_.Name)"
        }
    # LF only: "sha256sum -c" on Linux takes a CR as part of the file name.
    Set-Content -LiteralPath (
        Join-Path $releaseAssetsRoot 'SHA256SUMS.txt'
    ) -Value (($checksumLines -join "`n") + "`n") -NoNewline -Encoding ascii
}

[pscustomobject]@{
    Version = $Version
    PublishDirectory = $publishRoot
    ReleasesDirectory = $releasesRoot
    ReleaseAssetsDirectory = $releaseAssetsRoot
}
