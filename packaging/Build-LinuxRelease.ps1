param(
    [string]$Version = '0.2.0',
    [ValidateSet('linux-x64', 'linux-arm64')]
    [string[]]$RuntimeIdentifiers = @('linux-x64', 'linux-arm64')
)

$ErrorActionPreference = 'Stop'

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw 'Version must use x.y.z SemVer syntax.'
}

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repositoryRoot 'artifacts'
$releaseRoot = Join-Path $artifactsRoot "linux-$Version"
$projectPath = Join-Path `
    $repositoryRoot `
    'src/Shrink2Post.Desktop/Shrink2Post.Desktop.csproj'

function New-LinuxTarGzip {
    param(
        [Parameter(Mandatory)]
        [string]$SourceDirectory,
        [Parameter(Mandatory)]
        [string]$ArchivePath
    )

    $sourceParent = Split-Path -Parent $SourceDirectory
    $archiveStream = [IO.File]::Create($ArchivePath)
    try {
        $gzipStream = [IO.Compression.GZipStream]::new(
            $archiveStream,
            [IO.Compression.CompressionLevel]::Optimal,
            $true)
        try {
            $tarWriter = [System.Formats.Tar.TarWriter]::new(
                $gzipStream,
                [System.Formats.Tar.TarEntryFormat]::Pax,
                $true)
            try {
                $items = @(
                    Get-Item -LiteralPath $SourceDirectory
                    Get-ChildItem -LiteralPath $SourceDirectory -Recurse -Force |
                        Sort-Object FullName
                )
                foreach ($item in $items) {
                    $entryName = [IO.Path]::GetRelativePath(
                        $sourceParent,
                        $item.FullName).Replace('\', '/')
                    $entryType = if ($item.PSIsContainer) {
                        [System.Formats.Tar.TarEntryType]::Directory
                    }
                    else {
                        [System.Formats.Tar.TarEntryType]::RegularFile
                    }
                    $entry = [System.Formats.Tar.PaxTarEntry]::new(
                        $entryType,
                        $entryName)
                    $entry.Uid = 0
                    $entry.Gid = 0
                    $entry.ModificationTime = $item.LastWriteTimeUtc
                    $entry.Mode = if ($item.PSIsContainer `
                            -or $item.Name -eq 'Shrink2Post' `
                            -or $item.Extension -eq '.sh') {
                        [IO.UnixFileMode]0x1ED
                    }
                    else {
                        [IO.UnixFileMode]0x1A4
                    }

                    if ($item.PSIsContainer) {
                        $tarWriter.WriteEntry($entry)
                        continue
                    }

                    $inputStream = [IO.File]::Open(
                        $item.FullName,
                        [IO.FileMode]::Open,
                        [IO.FileAccess]::Read,
                        [IO.FileShare]::Read)
                    try {
                        $entry.DataStream = $inputStream
                        $tarWriter.WriteEntry($entry)
                    }
                    finally {
                        $entry.DataStream = $null
                        $inputStream.Dispose()
                    }
                }
            }
            finally {
                $tarWriter.Dispose()
            }
        }
        finally {
            $gzipStream.Dispose()
        }
    }
    finally {
        $archiveStream.Dispose()
    }
}

$resolvedArtifactsRoot = [IO.Path]::GetFullPath($artifactsRoot)
$resolvedReleaseRoot = [IO.Path]::GetFullPath($releaseRoot)
$artifactsPrefix = $resolvedArtifactsRoot.TrimEnd(
    [IO.Path]::DirectorySeparatorChar,
    [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (-not $resolvedReleaseRoot.StartsWith(
        $artifactsPrefix,
        [StringComparison]::OrdinalIgnoreCase)) {
    throw "Release path escaped the artifacts directory: $resolvedReleaseRoot"
}

if (Test-Path -LiteralPath $resolvedReleaseRoot) {
    Remove-Item -LiteralPath $resolvedReleaseRoot -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $resolvedReleaseRoot | Out-Null

foreach ($runtimeIdentifier in $RuntimeIdentifiers) {
    $runtimeRoot = Join-Path $resolvedReleaseRoot $runtimeIdentifier
    $publishRoot = Join-Path $runtimeRoot 'Shrink2Post'
    New-Item -ItemType Directory -Force -Path $publishRoot | Out-Null

    dotnet publish $projectPath `
        --configuration Release `
        --runtime $runtimeIdentifier `
        --self-contained true `
        --output $publishRoot `
        -p:Version=$Version `
        -p:DebugType=none `
        -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $runtimeIdentifier."
    }

    Copy-Item `
        (Join-Path $PSScriptRoot 'linux-readme.md') `
        (Join-Path $publishRoot 'README-LINUX.md')
    $installerSource = Join-Path $PSScriptRoot 'linux-install-local.sh'
    $installerDestination = Join-Path $publishRoot 'install-local.sh'
    $installerText = [IO.File]::ReadAllText($installerSource)
    $installerText = $installerText.Replace("`r`n", "`n").Replace("`r", "`n")
    [IO.File]::WriteAllText(
        $installerDestination,
        $installerText,
        [Text.UTF8Encoding]::new($false))
    Copy-Item `
        (Join-Path $repositoryRoot 'LICENSE') `
        (Join-Path $publishRoot 'LICENSE')
    Copy-Item `
        (Join-Path $repositoryRoot 'PRIVACY.md') `
        (Join-Path $publishRoot 'PRIVACY.md')
    Copy-Item `
        (Join-Path $repositoryRoot 'THIRD_PARTY_NOTICES.md') `
        (Join-Path $publishRoot 'THIRD_PARTY_NOTICES.md')
    Copy-Item `
        (Join-Path $repositoryRoot 'assets/shrink2post-icon.png') `
        (Join-Path $publishRoot 'shrink2post.png')

    $archivePath = Join-Path `
        $resolvedReleaseRoot `
        "Shrink2Post-$Version-$runtimeIdentifier.tar.gz"
    New-LinuxTarGzip `
        -SourceDirectory $publishRoot `
        -ArchivePath $archivePath
}

Write-Host "Linux release artifacts: $resolvedReleaseRoot"
