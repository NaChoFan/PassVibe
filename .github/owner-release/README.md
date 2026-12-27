# PassVibe 发布

正式版本为三段数字，例如 `1.2.0`。更新源固定为 `https://api.github.com/repos/NaChoFan/PassVibe/releases/latest`，只认规范的 `vX.Y.Z` 正式标签。安装版和便携版共用版本号和设置文件。

## 本地验证 Windows 发布物

在 Windows x64 的项目根目录使用 PowerShell 7、.NET 10 SDK 和 Python 3.11 或更高版本。使用空输出目录，避免混入旧文件。编译器准备脚本从 [Inno Setup 6.7.4](https://github.com/jrsoftware/issrc/releases/tag/is-6_7_4) 获取便携编译器和同版本简体中文翻译，分别校验 SHA-256。

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$version = ([xml](Get-Content -Raw src/PassVibe/PassVibe.csproj)).Project.PropertyGroup.Version
$tools = '.github/owner-release'
dotnet publish src/PassVibe/PassVibe.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -o publish/delivery
python "$tools/collect-licenses.py" publish/delivery
& "$tools/get-compiler.ps1" -Destination publish/toolchain
& "$tools/package-windows.ps1" -Version $version -SourceDir publish/delivery -OutputDir publish/dist-release -Compiler ./publish/toolchain/compiler/ISCC.exe
$env:PASSVIBE_PACKAGES = (Resolve-Path publish/dist-release).Path
dotnet test tests/PassVibe.Tests/PassVibe.Tests.csproj -c Release
python -B "$tools/test_control.py" -v
python -B "$tools/test_macos.py" -v
```

- 保持 `PassVibe-X.Y.Z-win-x64.zip` 内所有文件以 `PassVibe/` 开头，兼容 v1.1.0 及 v1.1.1。不要放入安装器或卸载记录。
- `PassVibe-X.Y.Z-win-x64-setup.exe` 使用固定 AppId 和当前用户安装路径。保持安装标记、卸载器名称、PE 版本信息与应用内校验一致。应用确认下载后传递原进程 ID 并正常退出，向导等待进程释放后升级和重启。单独运行安装包前先从托盘退出。
- `test-installer.ps1` 只在一次性的 GitHub 托管 Windows 机器上执行。用当前源码构建版本号为 0.0.1 的测试安装包，再验证正式包升级、降级拦截、卸载和设置保留。该测试包不会上传。
- macOS 在对应工作流任务中构建自包含的 `PassVibe.app`，为原生文件做临时签名，检查归档还原后的权限与签名。两个架构分别输出 `PassVibe-X.Y.Z-osx-arm64.zip` 和 `PassVibe-X.Y.Z-osx-x64.zip`。

## 正式发布

1. 核对远端稳定标签，更新项目版本并提交 PR。维护者在同仓库提交发布流程变更会触发只读打包预演。手动运行主分支工作流也只预演，不会发布。
2. 维护者使用 **Create a merge commit** 合入 `main`。把合并提交的扩展说明完整设为一行 `/codex 发布 1.2.0`（替换为目标版本），不要在 PR 标题或正文中写此指令。工作流核对操作者、两个父提交和 PR。只写 `/codex 发布` 会递增已有最高稳定标签的修订号。
3. 等待三个打包任务通过。发布任务要求四个文件名与目标版本完全一致，生成 `SHA256SUMS.txt`，核对草稿目标提交、字节数和 GitHub 摘要后再公开为最新正式版。构建阶段如需重跑，选择重跑全部任务，避免混用不同轮次的资产。
4. 核对 `releases/latest` 的标签、提交、五个资产和校验值。若中途失败，先检查已存在的标签或草稿，避免覆盖已发布的正式版。
