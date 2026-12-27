# 仅供发布工作流的一次性虚拟机使用。所有操作均在当前用户范围内进行。
param(
    [Parameter(Mandatory)][string]$Setup,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$SourceDir
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or
    $env:RUNNER_OS -ne 'Windows' -or $env:RUNNER_ARCH -ne 'X64' -or
    (Get-CimInstance Win32_OperatingSystem).Caption -notlike '*Windows Server 2025*') {
    throw '安装测试只能在 GitHub 托管的 Windows Server 2025 x64 虚拟机运行。'
}

$root = Join-Path $env:LOCALAPPDATA 'Programs\PassVibe'
$settings = Join-Path $env:LOCALAPPDATA 'PassVibe\settings.json'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs', 'DoNotVerify')) 'PassVibe.lnk'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\NaChoFan.PassVibe_is1'
foreach ($path in $root, $settings, $shortcut, $uninstallKey) {
    if (Test-Path -LiteralPath $path) { throw "测试环境已有 PassVibe 数据，停止运行 $path" }
}

# 测试版单独构建到 runner 临时目录，不能进入正式资产。两个版本使用同一安装脚本。
$scratch = Join-Path $env:RUNNER_TEMP ('installer-test-' + [guid]::NewGuid().ToString('N'))
$previous = Join-Path $scratch 'previous'
$previousSetup = Join-Path $scratch 'PassVibe-0.0.1-win-x64-setup.exe'
dotnet publish src/PassVibe/PassVibe.csproj -c Release -r win-x64 --self-contained true -m:1 -p:Version=0.0.1 -p:DebugType=None -o $previous
& $Compiler /Q /DSmokeTest /DAppVersion=0.0.1 "/DSourceDir=$previous" "/DOutputDir=$scratch" (Join-Path $PSScriptRoot 'PassVibe.iss')

function Invoke-InstallerCheck([string]$Step, [string]$File, [int]$ExpectedExit = 0) {
    Write-Host "测试 $Step"
    $log = Join-Path $scratch "$Step.log"
    # Inno 的引导进程与实际安装、卸载进程可能不同，等待整个进程树并限制最长耗时。
    # 不传 /UPDATEPID，静默安装时不启动应用，不触发音频设备访问。
    $job = Start-Job -ArgumentList $File, $log -ScriptBlock {
        param($File, $LogFile)
        $ErrorActionPreference = 'Stop'
        $options = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /LOG="{0}"' -f $LogFile
        $process = Start-Process -FilePath $File -ArgumentList $options -PassThru -Wait -WindowStyle Hidden
        $process.ExitCode
    }
    try {
        if (-not (Wait-Job $job -Timeout 300)) { throw "$Step 超时" }
        $code = Receive-Job $job
        if ($code -ne $ExpectedExit) { throw "$Step 退出码为 $code，预期 $ExpectedExit" }
    } catch {
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 30 }
        throw
    } finally {
        Remove-Job -Job $job -Force
    }
}

function Assert-SettingsPreserved {
    if ((Get-FileHash -LiteralPath $settings).Hash -ne $settingsHash) {
        throw '用户设置未保留。'
    }
}

function Assert-InstalledVersion([string]$Expected, [string]$BuildDir) {
    $assembly = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $root 'PassVibe.dll'))
    if ($assembly.Version.ToString() -ne "$Expected.0" -or
        (Get-ItemPropertyValue -LiteralPath $uninstallKey -Name DisplayVersion) -ne $Expected) {
        throw "程序集或卸载登记的版本与 $Expected 不符。"
    }
    foreach ($item in 'PassVibe.exe', 'PassVibe.dll', 'coreclr.dll', 'silero_vad.onnx', 'sherpa-onnx-c-api.dll') {
        if ((Get-FileHash -LiteralPath (Join-Path $root $item)).Hash -ne
            (Get-FileHash -LiteralPath (Join-Path $BuildDir $item)).Hash) {
            throw "已安装的 $item 与 $Expected 自包含程序不一致。"
        }
    }
    foreach ($item in 'PassVibe.installed', 'unins000.exe', 'unins000.dat') {
        if (!(Test-Path -LiteralPath (Join-Path $root $item) -PathType Leaf)) { throw "缺少 $item" }
    }
    $shell = New-Object -ComObject WScript.Shell
    $target = if (Test-Path -LiteralPath $shortcut) { $shell.CreateShortcut($shortcut).TargetPath }
    if ($target -ne (Join-Path $root 'PassVibe.exe')) {
        Get-ChildItem -LiteralPath $scratch -Filter '*.log' | Select-String -Pattern 'shortcut|\.lnk|icon'
        throw "开始菜单快捷方式 $shortcut 实际指向 '$target'，预期 $root\PassVibe.exe。"
    }
    Assert-SettingsPreserved
}

# 在首装前模拟既有便携版的用户偏好，检查每一步都没有改写或删除配置。
New-Item -ItemType Directory -Force -Path (Split-Path $settings) | Out-Null
Set-Content -LiteralPath $settings -Value '{"AutoCheckUpdates":false}' -Encoding utf8NoBOM
$settingsHash = (Get-FileHash -LiteralPath $settings).Hash
Invoke-InstallerCheck 'install' $previousSetup
Assert-InstalledVersion '0.0.1' $previous
Invoke-InstallerCheck 'upgrade' $Setup
Assert-InstalledVersion $Version $SourceDir
# PrepareToInstall 主动阻止降级应返回 7，其他失败也不能算验证通过。
Invoke-InstallerCheck 'downgrade' $previousSetup 7
Assert-InstalledVersion $Version $SourceDir
Invoke-InstallerCheck 'uninstall' (Join-Path $root 'unins000.exe')
foreach ($path in $shortcut, $uninstallKey, "$root\PassVibe.exe", "$root\PassVibe.dll", "$root\PassVibe.installed", "$root\unins000.exe") {
    if (Test-Path -LiteralPath $path) { throw "卸载后残留 $path" }
}
Assert-SettingsPreserved
Write-Host "安装、升级到 $Version、拒绝降级、设置保留和卸载验证通过。"
