# Called only by WindowsInstaller. All paths are data, never shell expressions.
$ErrorActionPreference = 'Stop'
$owner = [Diagnostics.Process]::GetProcessById([int]$env:PASSVIBE_PARENT)
$root = $env:PASSVIBE_INSTALL
$stage = $env:PASSVIBE_STAGE
$exe = [IO.Path]::Combine($root, 'PassVibe.exe')
$next = [IO.Path]::Combine($stage, 'PassVibe')
$backup = $root + '.backup-' + [DateTime]::Now.ToString('yyyyMMdd-HHmmss')
if ($owner.MainModule.FileName -ne $exe -or ![IO.File]::Exists([IO.Path]::Combine($next, 'PassVibe.exe'))) { exit 1 }
[Console]::WriteLine('ready')
if ([Console]::ReadLine() -ne 'install' -or !$owner.WaitForExit(60000)) { exit 1 }

# Keep the previous folder intact, including any files added by the user.
$saved = $false
$swapped = $false
try {
    [IO.Directory]::Move($root, $backup)
    $saved = $true
    [IO.Directory]::Move($next, $root)
    $swapped = $true
    $app = [Diagnostics.Process]::Start($exe)
    if ($app.WaitForExit(5000)) { throw 'Startup failed' }
} catch {
    if ($swapped) { [IO.Directory]::Move($root, $next) }
    if ($saved) { [IO.Directory]::Move($backup, $root) }
    [void][Diagnostics.Process]::Start($exe, '--update-failed')
    exit 1
}
[IO.Directory]::Delete($stage)
