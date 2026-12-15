<#
Builds Khameleon's FFmpeg DLLs from the pinned upstream source on Windows x64 with MSVC.

    powershell -ExecutionPolicy Bypass -File scripts\ffmpeg\build-ffmpeg.ps1 [-Clean]

Output: artifacts\ffmpeg\windows-x64\install\bin, which Khameleon's FFmpeg loader probes automatically.
Prebuilt DLLs are committed there, so this is only needed when changing configure-options.txt or the
pinned source in source.env.

Configure and make run through a free drive letter substituted for the repository root (subst), so the DLLs
record paths such as K:\artifacts\ffmpeg\... rather than the folder the repository is in.

Requirements (each is looked up on PATH first, then in its usual install location):
  - Visual Studio 2022 or later with the "Desktop development with C++" workload
  - Git for Windows (provides bash, perl and tar)
  - NASM               https://www.nasm.us  (or: winget install NASM.NASM)
  - GNU make           winget install ezwinports.make, or MSYS2 (C:\msys64\usr\bin\make.exe)
#>
param(
    [switch]$Clean
)

$ErrorActionPreference = "Stop"

function Find-Tool
{
    param(
        [Parameter(Mandatory = $true)]
        [string]$CommandName,
        [string[]]$Candidates = @()
    )

    $command = Get-Command $CommandName -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $command)
    {
        return $command.Source
    }

    foreach ($candidate in $Candidates)
    {
        if (Test-Path -LiteralPath $candidate)
        {
            return $candidate
        }
    }

    return $null
}

function Convert-ToMsysPath
{
    param(
        [Parameter(Mandatory = $true)]
        [string]$WindowsPath
    )

    [string]$fullPath = [System.IO.Path]::GetFullPath($WindowsPath)
    return "/" + $fullPath.Substring(0, 1).ToLowerInvariant() + $fullPath.Substring(2).Replace("\", "/")
}

function Invoke-CmdChecked
{
    param(
        [Parameter(Mandatory = $true)]
        [string]$Command
    )

    Write-Host $Command
    & cmd.exe /V:ON /c $Command
    if ($LASTEXITCODE -ne 0)
    {
        throw "Command failed with exit code ${LASTEXITCODE}: $Command"
    }
}

# MSVC under MSYS: drop dependency generation (it emits paths make can't parse) and build each DLL's
# .def from an object-list file, since the full object list overflows lib.exe's command line.
function Update-ConfigMak
{
    param(
        [Parameter(Mandatory = $true)]
        [string]$ConfigMakPath
    )

    [string[]]$lines = Get-Content -LiteralPath $ConfigMakPath
    for ($index = 0; $index -lt $lines.Length; $index++)
    {
        switch -Regex ($lines[$index])
        {
            '^CCDEP=' { $lines[$index] = 'CCDEP=' }
            '^CXXDEP=' { $lines[$index] = 'CXXDEP=' }
            '^ASDEP=' { $lines[$index] = 'ASDEP=' }
            '^HOSTCCDEP=' { $lines[$index] = 'HOSTCCDEP=' }
            '^SLIB_CREATE_DEF_CMD='
            {
                $lines[$index] = 'SLIB_CREATE_DEF_CMD=echo $(OBJS) > $$@.objs && EXTERN_PREFIX="$(EXTERN_PREFIX)" $(SRC_PATH)/compat/windows/makedef_from_file $(SUBDIR)lib$(NAME).ver $$@.objs > $$(@:$(SLIBSUF)=.def)'
            }
        }
    }

    Set-Content -LiteralPath $ConfigMakPath -Value $lines
}

# Substitutes the first free drive letter from K on for $Path (subst) and returns it, such as "K:".
function New-BuildDrive
{
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    [string[]]$inUse = @([System.IO.DriveInfo]::GetDrives() | ForEach-Object { $_.Name.Substring(0, 1).ToUpperInvariant() })
    foreach ($letter in "KLMNOPQRSTUVWXYZ".ToCharArray())
    {
        if ($inUse -contains [string]$letter)
        {
            continue
        }

        [string]$drive = "${letter}:"
        & subst.exe $drive $Path | Out-Null
        if ($LASTEXITCODE -eq 0)
        {
            return $drive
        }
    }

    throw "No free drive letter (K to Z) to substitute for $Path."
}

if ($env:PROCESSOR_ARCHITECTURE -ne "AMD64")
{
    throw "This script builds windows-x64 FFmpeg only (this machine reports $env:PROCESSOR_ARCHITECTURE)."
}

[string]$scriptDirectory = $PSScriptRoot
[string]$repoRoot = (Resolve-Path (Join-Path $scriptDirectory "..\..")).Path

[hashtable]$pin = @{}
foreach ($line in Get-Content -LiteralPath (Join-Path $scriptDirectory "source.env"))
{
    if ($line -match '^\s*([A-Z0-9_]+)=(\S+)\s*$')
    {
        $pin[$Matches[1]] = $Matches[2]
    }
}

[string]$commit = $pin["FFMPEG_COMMIT"]
[string]$expectedSha256 = $pin["FFMPEG_SHA256"]
[string]$ffmpegRoot = Join-Path $repoRoot "artifacts\ffmpeg"
[string]$sourceCache = Join-Path $ffmpegRoot "source"
[string]$tarball = Join-Path $sourceCache "ffmpeg-$commit.tar.gz"
[string]$sourceDirectory = Join-Path $sourceCache "FFmpeg-$commit"
[string]$installDirectory = Join-Path $ffmpegRoot "windows-x64\install"

[string]$vswherePath = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
[string]$vsDevCmdPath = $null
if (Test-Path -LiteralPath $vswherePath)
{
    [string]$vsInstall = & $vswherePath -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (-not [string]::IsNullOrWhiteSpace($vsInstall))
    {
        $vsDevCmdPath = Join-Path $vsInstall.Trim() "Common7\Tools\VsDevCmd.bat"
    }
}

if ([string]::IsNullOrWhiteSpace($vsDevCmdPath) -or -not (Test-Path -LiteralPath $vsDevCmdPath))
{
    throw "Visual Studio with the C++ build tools was not found (install the 'Desktop development with C++' workload)."
}

[string]$bashPath = Find-Tool -CommandName "bash.exe" -Candidates @("C:\Program Files\Git\bin\bash.exe", "C:\Program Files\Git\usr\bin\bash.exe")
if ($null -ne $bashPath -and $bashPath -like "*\System32\bash.exe")
{
    # That is the WSL launcher, not Git Bash.
    $bashPath = $null
    foreach ($candidate in @("C:\Program Files\Git\bin\bash.exe", "C:\Program Files\Git\usr\bin\bash.exe"))
    {
        if (Test-Path -LiteralPath $candidate)
        {
            $bashPath = $candidate
            break
        }
    }
}

if ($null -eq $bashPath)
{
    throw "Git Bash was not found. Install Git for Windows."
}

[string]$perlPath = Find-Tool -CommandName "perl.exe" -Candidates @("C:\Program Files\Git\usr\bin\perl.exe")
if ($null -eq $perlPath)
{
    throw "Perl was not found (Git for Windows ships one in C:\Program Files\Git\usr\bin)."
}

[string]$nasmPath = Find-Tool -CommandName "nasm.exe" -Candidates @(
    "C:\Program Files\NASM\nasm.exe",
    "C:\Program Files (x86)\NASM\nasm.exe",
    (Join-Path $env:LOCALAPPDATA "bin\NASM\nasm.exe"))
if ($null -eq $nasmPath)
{
    throw "NASM was not found. Install it (winget install NASM.NASM) or put nasm.exe on PATH."
}

[string]$makePath = Find-Tool -CommandName "make.exe" -Candidates @(
    (Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages\ezwinports.make_Microsoft.Winget.Source_8wekyb3d8bbwe\bin\make.exe"),
    "C:\msys64\usr\bin\make.exe",
    "C:\Program Files\Git\usr\bin\make.exe")
if ($null -eq $makePath)
{
    throw "GNU make was not found. Install MSYS2 (pacman -S make) or another GNU make and put make.exe on PATH."
}

New-Item -ItemType Directory -Force -Path $sourceCache | Out-Null
if (-not (Test-Path -LiteralPath $tarball))
{
    [string]$url = "https://github.com/FFmpeg/FFmpeg/archive/$commit.tar.gz"
    Write-Host "Downloading $url"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri $url -OutFile "$tarball.partial" -UseBasicParsing
    Move-Item -LiteralPath "$tarball.partial" -Destination $tarball
}

[string]$actualSha256 = (Get-FileHash -LiteralPath $tarball -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualSha256 -ne $expectedSha256)
{
    throw "SHA-256 mismatch for ${tarball}: expected $expectedSha256, got $actualSha256. Delete the file and rerun."
}

[string]$toolPath = "$([System.IO.Path]::GetDirectoryName($makePath));$([System.IO.Path]::GetDirectoryName($nasmPath));$([System.IO.Path]::GetDirectoryName($perlPath));!PATH!"
[string]$environmentPrefix = "call `"$vsDevCmdPath`" -arch=x64 -host_arch=x64 && set PATH=$toolPath && "

# The build runs inside the extracted source tree: FFmpeg's configure records an out-of-tree source location as
# an absolute MSYS path (/c/...), which a native Windows make cannot open. -Clean starts from a fresh extract.
if ($Clean)
{
    foreach ($directory in @($sourceDirectory, $installDirectory))
    {
        if (Test-Path -LiteralPath $directory)
        {
            Remove-Item -LiteralPath $directory -Recurse -Force
        }
    }
}

if (-not (Test-Path -LiteralPath (Join-Path $sourceDirectory "configure")))
{
    Write-Host "Extracting $tarball"
    Invoke-CmdChecked -Command ($environmentPrefix + "`"$bashPath`" -lc `"tar -xzf '$(Convert-ToMsysPath $tarball)' -C '$(Convert-ToMsysPath $sourceCache)'`"")
}

Copy-Item -LiteralPath (Join-Path $scriptDirectory "makedef_from_file") -Destination (Join-Path $sourceDirectory "compat\windows\makedef_from_file") -Force

[string[]]$configureOptions = @(Get-Content -LiteralPath (Join-Path $scriptDirectory "configure-options.txt") |
    ForEach-Object { $_.Trim() } |
    Where-Object { $_.Length -gt 0 -and -not $_.StartsWith("#") })

# FFmpeg records where it was built: MSVC expands __FILE__ (in FFmpeg's assert and log messages) to an absolute path
# for included files, and each DLL keeps its whole configure line, install paths included (avcodec_configuration()).
# Configuring and building through a drive letter substituted for the repository root keeps the folder the
# repository is in (such as C:\Users\<name>\source\repos) out of the DLLs.
[string]$buildDrive = New-BuildDrive -Path $repoRoot
Write-Host "Building through $buildDrive (substituted for the repository root)"
try
{
    [int]$rootLength = $repoRoot.TrimEnd("\").Length
    [string]$sourceMsys = Convert-ToMsysPath ($buildDrive + $sourceDirectory.Substring($rootLength))
    [string]$installMsys = Convert-ToMsysPath ($buildDrive + $installDirectory.Substring($rootLength))
    [string]$configureCommand =
        "cd '$sourceMsys' && ./configure " +
        "--toolchain=msvc --arch=x86_64 --target-os=win64 " +
        "--prefix='$installMsys' --shlibdir='$installMsys/bin' --libdir='$installMsys/lib' --incdir='$installMsys/include' " +
        ($configureOptions -join " ")

    Invoke-CmdChecked -Command ($environmentPrefix + "`"$bashPath`" -lc `"$configureCommand`"")
    Update-ConfigMak -ConfigMakPath (Join-Path $sourceDirectory "ffbuild\config.mak")

    [int]$jobCount = [Math]::Max(1, [Environment]::ProcessorCount)
    Invoke-CmdChecked -Command ($environmentPrefix + "`"$bashPath`" -lc `"cd '$sourceMsys' && make -j$jobCount && make install`"")
}
finally
{
    & subst.exe $buildDrive /d | Out-Null
}

Copy-Item -LiteralPath (Join-Path $sourceDirectory "COPYING.LGPLv2.1") -Destination (Join-Path $installDirectory "LICENSE.LGPLv2.1.txt") -Force
Set-Content -LiteralPath (Join-Path $installDirectory "FFMPEG_SOURCE.txt") -Value @(
    "FFmpeg (LGPL v2.1 or later) built for Khameleon.",
    "Source: https://github.com/FFmpeg/FFmpeg/tree/$commit",
    "Archive SHA-256: $expectedSha256",
    "Configure options: --toolchain=msvc --arch=x86_64 --target-os=win64 $($configureOptions -join ' ')")

Write-Host ""
Write-Host "FFmpeg DLLs for windows-x64 are in $(Join-Path $installDirectory 'bin')"
