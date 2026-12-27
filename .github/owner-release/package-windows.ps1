param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$SourceDir,
    [Parameter(Mandatory)][string]$OutputDir
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$source = (Resolve-Path -LiteralPath $SourceDir).Path
$output = (New-Item -ItemType Directory -Path $OutputDir -Force).FullName
$name = "PassVibe-$Version-win-x64"
$setup = Join-Path $output "$name-setup.exe"
$dll = Join-Path $source 'PassVibe.dll'
if ($Version -notmatch '^\d+\.\d+\.\d+$' -or
    [Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString() -ne "$Version.0" -or
    (Get-Item "$source/PassVibe.exe").VersionInfo.FileVersion -ne "$Version.0") {
    throw 'Windows 应用版本与发布版本不符。'
}

# 旧版检查器对每个 ZIP 条目都要求精确的 PassVibe/ 前缀和正斜杠。
python -c @'
from pathlib import Path
import sys, zipfile
root = Path(sys.argv[1])
with zipfile.ZipFile(sys.argv[2], 'x', zipfile.ZIP_DEFLATED) as archive:
    for item in sorted(root.rglob('*')):
        if item.is_file():
            archive.write(item, 'PassVibe/' + item.relative_to(root).as_posix())
'@ $source (Join-Path $output "$name.zip")

& $Compiler /Q "/DAppVersion=$Version" "/DSourceDir=$source" "/DOutputDir=$output" (Join-Path $PSScriptRoot 'PassVibe.iss')
if ($LASTEXITCODE -ne 0 -or !(Test-Path $setup)) { throw '安装程序编译失败。' }
