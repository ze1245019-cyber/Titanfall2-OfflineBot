$ErrorActionPreference = 'Stop'
$PkgDir = Split-Path -Parent $PSScriptRoot
$GameDir = Split-Path -Parent $PkgDir
$BackupDir = Join-Path $PkgDir 'backup'
$FakeExe = Join-Path (Join-Path $PkgDir 'fake') 'EADesktop.exe'

Write-Host 'Stopping the offline game and local services...'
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

Start-Sleep -Seconds 2

$copies = @(
    @{ Src = (Join-Path $BackupDir 'engine.dll.original'); Dst = (Join-Path $GameDir 'bin\x64_retail\engine.dll') },
    @{ Src = (Join-Path $BackupDir 'Northstar.dll.original'); Dst = (Join-Path $GameDir 'R2Northstar\Northstar.dll') },
    @{ Src = (Join-Path $BackupDir 'autoexec_ns_client.original.cfg'); Dst = (Join-Path $GameDir 'R2Northstar\mods\Northstar.Client\mod\cfg\autoexec_ns_client.cfg') },
    @{ Src = (Join-Path $BackupDir 'autoexec_ns_server.original.cfg'); Dst = (Join-Path $GameDir 'R2Northstar\mods\Northstar.CustomServers\mod\cfg\autoexec_ns_server.cfg') },
    @{ Src = (Join-Path $BackupDir 'ns_startup_args.stable.txt'); Dst = (Join-Path $GameDir 'ns_startup_args.txt') }
)

foreach ($item in $copies) {
    if (-not (Test-Path -LiteralPath $item.Src)) { throw ("Missing backup: " + $item.Src) }
    Copy-Item -LiteralPath $item.Src -Destination $item.Dst -Force
    Write-Host ("Restored " + $item.Dst)
}

$pluginBackup = Join-Path $BackupDir 'bp_ort.dll.original'
$pluginDst = Join-Path $GameDir 'R2Northstar\plugins\bp_ort.dll'
$bundledPlugin = Join-Path $PkgDir 'plugins\bp_ort.dll'
if (Test-Path -LiteralPath $pluginBackup) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $pluginDst) -Force | Out-Null
    Copy-Item -LiteralPath $pluginBackup -Destination $pluginDst -Force
    Write-Host ("Restored " + $pluginDst)
} elseif ((Test-Path -LiteralPath $bundledPlugin) -and (Test-Path -LiteralPath $pluginDst)) {
    $bundledHash = (Get-FileHash -LiteralPath $bundledPlugin -Algorithm SHA256).Hash
    $currentHash = (Get-FileHash -LiteralPath $pluginDst -Algorithm SHA256).Hash
    if ($bundledHash -eq $currentHash) {
        Remove-Item -LiteralPath $pluginDst -Force
        Write-Host ("Removed bundled bp-ort plugin (no original backup): " + $pluginDst)
    }
}

foreach ($modName in @('TF2BOT.OfflineDelayedBots', 'TF2BOT.OfflineLobbyBots', 'TF2BOT.OfflineIntroBots')) {
    $modDir = Join-Path $GameDir ("R2Northstar\mods\" + $modName)
    if (Test-Path -LiteralPath $modDir) {
        Remove-Item -LiteralPath $modDir -Recurse -Force
        Write-Host ("Removed " + $modDir)
    }
}

$enabledPath = Join-Path $GameDir 'R2Northstar\enabledmods.json'
if (Test-Path -LiteralPath $enabledPath) {
    try {
        $json = Get-Content -Raw -LiteralPath $enabledPath | ConvertFrom-Json
        foreach ($modName in @('TF2BOT.OfflineDelayedBots', 'TF2BOT.OfflineLobbyBots', 'TF2BOT.OfflineIntroBots')) {
            if ($json.PSObject.Properties[$modName]) {
                $json.PSObject.Properties.Remove($modName)
            }
        }
        $text = $json | ConvertTo-Json -Depth 10
        [System.IO.File]::WriteAllText($enabledPath, $text, [System.Text.UTF8Encoding]::new($false))
        Write-Host ("Cleaned offline mod entries from " + $enabledPath)
    } catch {
        Write-Host ("Could not clean enabledmods.json: " + $_.Exception.Message)
    }
}

Write-Host ''
Write-Host 'Stable files restored. You can now start the EA App based local bot mode again.'
