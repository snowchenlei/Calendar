param(
    [string]$Version = "1.0.0",
    [ValidateSet("win-x64", "win-x86", "win-arm64")]
    [string]$Runtime = "win-x64",
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",
    [bool]$SelfContained = $true,
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot "aspnet-core\Snow.Calendar.Desktop\Snow.Calendar.Desktop.csproj"
$publishDir = Join-Path $repoRoot "artifacts\publish\$Runtime"
$installerOutputDir = Join-Path $repoRoot "artifacts\installer"
$issPath = Join-Path $PSScriptRoot "Snow.Calendar.Desktop.iss"

$platform = switch ($Runtime) {
    "win-x64"   { "x64" }
    "win-x86"   { "x86" }
    "win-arm64" { "ARM64" }
}

Write-Host "==> 正在发布 Snow.Calendar.Desktop ($Configuration | $Runtime | SelfContained=$SelfContained)..." -ForegroundColor Cyan

if (Test-Path $publishDir) {
    Remove-Item -Path $publishDir -Recurse -Force
}

$publishArgs = @(
    "publish", $projectPath,
    "-c", $Configuration,
    "-r", $Runtime,
    "-p:Platform=$platform",
    "-p:Version=$Version",
    "-p:SelfContained=$($SelfContained.ToString().ToLowerInvariant())",
    "-p:WindowsAppSDKSelfContained=$($SelfContained.ToString().ToLowerInvariant())",
    "-p:PublishSingleFile=false",
    "-o", $publishDir
)

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish 失败，退出码：$LASTEXITCODE"
}

Write-Host "==> 发布完成：$publishDir" -ForegroundColor Green

if ($SkipInstaller) {
    exit 0
}

function Find-Iscc {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) {
        return $cmd.Source
    }

    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) {
            return $candidate
        }
    }

    return $null
}

$iscc = Find-Iscc
if (-not $iscc) {
    Write-Warning "未检测到 Inno Setup 6 (ISCC.exe)，已跳过 .exe 安装包编译。"
    Write-Host "可通过以下命令安装 Inno Setup 6 后重新运行本脚本：" -ForegroundColor Yellow
    Write-Host "  winget install JRSoftware.InnoSetup" -ForegroundColor White
    Write-Host "  pwsh -File installer\build-installer.ps1 -Version $Version -Runtime $Runtime" -ForegroundColor White
    exit 0
}

New-Item -ItemType Directory -Path $installerOutputDir -Force | Out-Null

Write-Host "==> 正在使用 Inno Setup 编译安装包..." -ForegroundColor Cyan
& $iscc `
    "/DAppVersion=$Version" `
    "/DRuntimeId=$Runtime" `
    "/DPublishDir=$publishDir" `
    "/DOutputDir=$installerOutputDir" `
    $issPath

if ($LASTEXITCODE -ne 0) {
    throw "ISCC 编译失败，退出码：$LASTEXITCODE"
}

$setupExe = Join-Path $installerOutputDir "Snow.Calendar-Setup-$Version-$Runtime.exe"
Write-Host "==> 安装包已生成：$setupExe" -ForegroundColor Green
