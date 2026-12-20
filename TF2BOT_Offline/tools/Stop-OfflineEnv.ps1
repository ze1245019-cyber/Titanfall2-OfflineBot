$ErrorActionPreference = 'SilentlyContinue'
$PkgDir = Split-Path -Parent $PSScriptRoot
$FakeExe = Join-Path (Join-Path $PkgDir 'fake') 'EADesktop.exe'

foreach ($name in @('NorthstarLauncher', 'Titanfall2')) {
    Get-Process -Name $name -ErrorAction SilentlyContinue |
        ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
}

try {
    Get-CimInstance Win32_Process -ErrorAction SilentlyContinue |
        Where-Object {
            $_.Name -eq 'python.exe' -and
            $_.CommandLine -and
            $_.CommandLine -match 'lsx_server\.py|mock_master\.py'
        } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
} catch {
}

try {
    Get-CimInstance Win32_Process -Filter "Name='EADesktop.exe'" -ErrorAction SilentlyContinue |
        Where-Object {
            $_.ExecutablePath -and ($_.ExecutablePath -ieq $FakeExe)
        } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
} catch {
}

Write-Host 'Offline environment stopped.'
