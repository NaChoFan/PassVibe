# 仅在工作目录中准备便携版编译器。两个输入均固定到同一个上游版本并核对 SHA-256。
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$root = (New-Item -ItemType Directory -Path $Destination -Force).FullName
$compiler = Join-Path $root 'compiler'
$installer = Join-Path $root 'innosetup-6.7.4.exe'
$language = Join-Path $compiler 'Languages\ChineseSimplified.isl'
Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe' -OutFile $installer
if ((Get-FileHash $installer).Hash -ne 'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c') {
    throw 'Inno Setup 编译器摘要不符。'
}
$options = '/PORTABLE=1 /CURRENTUSER /VERYSILENT /SP- /SUPPRESSMSGBOXES /NORESTART /NOICONS /DIR="{0}"' -f $compiler
$process = Start-Process -FilePath $installer -ArgumentList $options -PassThru -Wait -WindowStyle Hidden
if ($process.ExitCode -ne 0) { throw "无法准备 Inno Setup，退出码 $($process.ExitCode)" }
Invoke-WebRequest 'https://raw.githubusercontent.com/jrsoftware/issrc/is-6_7_4/Files/Languages/Unofficial/ChineseSimplified.isl' -OutFile $language
if ((Get-FileHash $language).Hash -ne '7d544b9bb1d142cfa11f2e5d3cc8abe2e55f8e066c5124e3772675aa236e1278') {
    throw 'Inno Setup 简体中文语言文件摘要不符。'
}
