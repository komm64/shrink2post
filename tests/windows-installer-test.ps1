# Installs Setup.exe for the current user, converts one video and uninstalls it.
# Refuses to run where Shrink2Post is already installed or has cached videos.
# The conversion replaces the clipboard content of the signed-in user.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$SetupPath,

    [Parameter(Mandatory)]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$installRoot = Join-Path $env:LOCALAPPDATA 'Shrink2Post'
$appRoot = Join-Path $installRoot 'current'
$appPath = Join-Path $appRoot 'Shrink2Post.exe'
$cacheRoot = Join-Path $env:LOCALAPPDATA 'komm64\Shrink2Post\Cache'
$menuKey = 'HKCU:\Software\Classes\SystemFileAssociations\.mp4\shell\Shrink2Post'
$setup = (Resolve-Path -LiteralPath $SetupPath).Path

foreach ($existing in $installRoot, $cacheRoot, $menuKey) {
    if (Test-Path -LiteralPath $existing) {
        throw "Shrink2Post is already present: $existing"
    }
}

function Assert-That {
    param([bool]$Condition, [string]$Name)

    if (-not $Condition) {
        throw "FAIL $Name"
    }

    Write-Host "PASS $Name"
}

function Invoke-Program {
    param([string]$Path, [string[]]$Arguments, [int]$TimeoutSeconds)

    $process = Start-Process $Path -ArgumentList $Arguments -PassThru
    $null = $process.Handle # Keeps ExitCode readable after the process ends.
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        Stop-Process -Id $process.Id -Force
        throw "FAIL $Path did not finish in $TimeoutSeconds seconds"
    }

    return $process.ExitCode
}

$workRoot = Join-Path ([IO.Path]::GetTempPath()) "shrink2post-test-$PID"
New-Item -ItemType Directory -Path $workRoot | Out-Null
try {
    $log = Join-Path $workRoot 'setup.log'
    $exitCode = Invoke-Program $setup @('--silent', '--log', "`"$log`"") 180
    Get-Content -LiteralPath $log | Write-Host
    Assert-That ($exitCode -eq 0) 'Setup succeeds'
    Assert-That (-not (Select-String -LiteralPath $log -Quiet `
        -Pattern 'Runtime Dependencies: *\S', 'missing')) `
        'Setup needs no other runtime'

    $shellBytes = [IO.File]::ReadAllBytes((Join-Path $appRoot 'Shrink2PostShell.dll'))
    Assert-That ([Text.Encoding]::ASCII.GetString($shellBytes) `
        -notmatch '(?i)(vcruntime|msvcp)\d+') `
        'Explorer extension needs no Visual C++ runtime'
    Assert-That ((Get-Item $appPath).VersionInfo.ProductVersion -eq $Version) `
        "installed version is $Version"
    Assert-That (Test-Path -LiteralPath $menuKey) 'Explorer menu is registered'
    foreach ($notice in 'LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT') {
        Assert-That (Test-Path (Join-Path $appRoot "licenses\dotnet\$notice")) `
            "bundled .NET $notice is installed"
    }

    $app = Start-Process $appPath -ArgumentList '--about' -PassThru
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while (-not $app.HasExited -and $app.MainWindowHandle -eq 0 -and
        [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 200
        $app.Refresh()
    }
    $hasWindow = -not $app.HasExited -and $app.MainWindowHandle -ne 0
    if (-not $app.HasExited) {
        $null = $app.CloseMainWindow()
        if (-not $app.WaitForExit(10000)) {
            Stop-Process -Id $app.Id -Force
        }
    }
    Assert-That $hasWindow 'About window opens'

    $clip = Join-Path $workRoot 'clip.webm'
    & (Join-Path $appRoot 'tools\ffmpeg.exe') -v error `
        -f lavfi -i testsrc2=size=1280x720:rate=60 `
        -f lavfi -i sine=frequency=440 -ac 2 -t 2 `
        -c:v libvpx-vp9 -deadline realtime -b:v 2M -c:a libopus $clip
    Assert-That ($LASTEXITCODE -eq 0) 'test clip is created'
    $exitCode = Invoke-Program $appPath @('--quick', 'x', "`"$clip`"") 120
    $outputs = @(Get-ChildItem -LiteralPath $cacheRoot -Recurse -File -Filter *.mp4)
    Assert-That ($exitCode -eq 0 -and $outputs.Count -eq 1) 'X preset converts a video'
    $codecs = & (Join-Path $appRoot 'tools\ffprobe.exe') -v error `
        -show_entries stream=codec_name -of csv=p=0 $outputs[0].FullName
    Assert-That (($codecs -join ',') -eq 'h264,aac') 'output is H.264 and AAC'
}
finally {
    $updater = Join-Path $installRoot 'Update.exe'
    if (Test-Path -LiteralPath $updater) {
        $exitCode = Invoke-Program $updater @('--uninstall', '--silent') 60
        Write-Host "Uninstall exit code: $exitCode"
    }
    Remove-Item -LiteralPath $workRoot -Recurse -Force
    if (Test-Path -LiteralPath $cacheRoot) {
        Remove-Item -LiteralPath $cacheRoot -Recurse -Force
    }
}

Assert-That (-not (Test-Path -LiteralPath $menuKey)) 'uninstall removes the Explorer menu'
Assert-That (-not (Test-Path -LiteralPath $appPath)) 'uninstall removes the app'
