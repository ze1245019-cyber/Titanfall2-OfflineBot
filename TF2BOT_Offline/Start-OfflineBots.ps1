param(
    [string]$Map = 'mp_forwardbase_kodai',
    [switch]$SkipPatch,
    [switch]$NoCleanupWatcher,
    [switch]$ManualLobby
)

$ErrorActionPreference = 'Stop'

if ($env:TF2_LAUNCHER -eq '1') {
    try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false) } catch {}
}

$PkgDir = $PSScriptRoot
$GameDir = Split-Path -Parent $PkgDir
$ToolsDir = Join-Path $PkgDir 'tools'
$BackupDir = Join-Path $PkgDir 'backup'
$LogsDir = Join-Path $PkgDir 'logs'
$FakeDir = Join-Path $PkgDir 'fake'
$FakeExe = Join-Path $FakeDir 'EADesktop.exe'
$Utf8NoBom = [System.Text.UTF8Encoding]::new($false)

function Enable-NorthstarMod([string]$ModName, [string]$ModVersion) {
    $enabledPath = Join-Path $GameDir 'R2Northstar\enabledmods.json'
    if (Test-Path -LiteralPath $enabledPath) {
        $json = Get-Content -Raw -LiteralPath $enabledPath | ConvertFrom-Json
    } else {
        $json = [pscustomobject]@{ Version = 1 }
    }
    if (-not $json.PSObject.Properties['Version']) {
        $json | Add-Member -NotePropertyName 'Version' -NotePropertyValue 1 -Force
    }
    if (-not $json.PSObject.Properties[$ModName]) {
        $json | Add-Member -NotePropertyName $ModName -NotePropertyValue ([pscustomobject]@{}) -Force
    }
    $modEntry = $json.PSObject.Properties[$ModName].Value
    if ($modEntry.PSObject.Properties[$ModVersion]) {
        $modEntry.PSObject.Properties[$ModVersion].Value = $true
    } else {
        $modEntry | Add-Member -NotePropertyName $ModVersion -NotePropertyValue $true -Force
    }
    $jsonText = $json | ConvertTo-Json -Depth 10
    [System.IO.File]::WriteAllText($enabledPath, $jsonText, $Utf8NoBom)
}

if (-not (Test-Path -LiteralPath (Join-Path $GameDir 'NorthstarLauncher.exe'))) {
    throw "NorthstarLauncher.exe was not found in $GameDir"
}
if ($Map -notmatch '^[A-Za-z0-9_]+$') {
    throw "Invalid map name: $Map"
}

New-Item -ItemType Directory -Path $LogsDir -Force | Out-Null
New-Item -ItemType Directory -Path $FakeDir -Force | Out-Null
$env:PYTHONPATH = Join-Path $PkgDir 'pylibs'

$script:LsxProc = $null
$script:MockProc = $null
$script:FakeProc = $null
$script:Game = $null

function Write-Info([string]$Message) {
    Write-Host ("[*] " + $Message)
}

function Find-Python {
    $candidates = @()
    if ($env:USERPROFILE) {
        $candidates += (Join-Path $env:USERPROFILE '.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe')
    }
    $cmd = Get-Command python.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($cmd) { $candidates += $cmd.Source }
    $cmd = Get-Command py.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($cmd) { $candidates += $cmd.Source }

    foreach ($candidate in ($candidates | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $candidate)) { continue }
        try {
            & $candidate -c "import Crypto, pefile" 2>$null | Out-Null
            if ($LASTEXITCODE -eq 0) { return $candidate }
        } catch {
        }
    }
    throw 'Python 3 with Crypto and pefile was not found. Set the Python path in Start-OfflineBots.ps1.'
}

function Get-OwnedTcpConnection([int]$Port) {
    return (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1)
}

function Wait-PortFree([int]$Port, [int]$TimeoutSeconds = 5) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $c = Get-OwnedTcpConnection $Port
        if (-not $c) { return }
        Start-Sleep -Milliseconds 300
    }
    $c = Get-OwnedTcpConnection $Port
    if ($c) {
        $owner = Get-Process -Id $c.OwningProcess -ErrorAction SilentlyContinue
        $name = if ($owner) { $owner.ProcessName } else { 'unknown' }
        throw "Port $Port is still in use by PID $($c.OwningProcess) ($name)."
    }
}

function Wait-PortOwned([int]$Port, [int]$ExpectedPid, [int]$TimeoutSeconds = 10) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $c = Get-OwnedTcpConnection $Port
        if ($c -and [int]$c.OwningProcess -eq $ExpectedPid) { return $true }
        Start-Sleep -Milliseconds 300
    }
    return $false
}

function Stop-OurServices {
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
}

function Get-RealEaProcesses {
    $result = @()
    try {
        $result = Get-CimInstance Win32_Process -Filter "Name='EADesktop.exe'" -ErrorAction SilentlyContinue |
            Where-Object {
                if ($script:FakeProc -and $_.ProcessId -eq $script:FakeProc.Id) { return $false }
                if ($_.ExecutablePath -and ($_.ExecutablePath -ieq $FakeExe)) { return $false }
                return $true
            }
    } catch {
    }
    return $result
}

function Stop-RealEaApp {
    foreach ($p in @(Get-RealEaProcesses)) {
        try {
            Write-Info ("Stopping real EA Desktop process PID " + $p.ProcessId)
            Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
        } catch {
        }
    }
}

function Replace-HostnameLine([string]$Path) {
    $text = [System.IO.File]::ReadAllText($Path)
    $line = 'ns_masterserver_hostname "http://127.0.0.1:8765"'
    if ($text -match '(?m)^\s*ns_masterserver_hostname\s+"[^"]*"') {
        $text = [regex]::Replace($text, '(?m)^\s*ns_masterserver_hostname\s+"[^"]*"[^\r\n]*', $line)
    } else {
        $text = $text.TrimEnd() + "`r`n" + $line + "`r`n"
    }
    return $text
}

function Get-LocalUid {
    $logs = Get-ChildItem -LiteralPath (Join-Path $GameDir 'R2Northstar\logs') -Filter 'nslog*.txt' -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 20
    foreach ($log in $logs) {
        $hit = Select-String -LiteralPath $log.FullName -Pattern '---UID:([1-9][0-9]+)' -ErrorAction SilentlyContinue | Select-Object -Last 1
        if ($hit) { return $hit.Matches[0].Groups[1].Value }
    }
    return '1024358061474'
}

function Start-LocalService([string]$ScriptPath, [string]$Name, [int]$Port) {
    $outLog = Join-Path $LogsDir ($Name + '.stdout.log')
    $errLog = Join-Path $LogsDir ($Name + '.stderr.log')
    [System.IO.File]::WriteAllText($outLog, '')
    [System.IO.File]::WriteAllText($errLog, '')
    $proc = Start-Process -FilePath $Python -ArgumentList @($ScriptPath) -WorkingDirectory $PkgDir -WindowStyle Hidden -PassThru -RedirectStandardOutput $outLog -RedirectStandardError $errLog
    if (-not (Wait-PortOwned $Port $proc.Id 12)) {
        $err = ''
        try { $err = (Get-Content -LiteralPath $errLog -Tail 20 -ErrorAction SilentlyContinue) -join "`n" } catch {}
        if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
        throw "$Name did not listen on 127.0.0.1:$Port. $err"
    }
    return $proc
}

$Python = $null

try {
    $Python = Find-Python
    Write-Info "Python: $Python"

    Write-Info 'Stopping any running game, EA Desktop and previous local services...'
    foreach ($name in @('NorthstarLauncher', 'Titanfall2', 'EADesktop', 'EABackgroundService')) {
        Get-Process -Name $name -ErrorAction SilentlyContinue | ForEach-Object {
            Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
        }
    }
    Stop-OurServices
    Start-Sleep -Seconds 2
    Wait-PortFree 3216 6
    Wait-PortFree 8765 6

    # Install the bundled bp-ort AI build; keep the previous plugin for restore.
    $bundledPlugin = Join-Path $PkgDir 'plugins\bp_ort.dll'
    if (Test-Path -LiteralPath $bundledPlugin) {
        $pluginDir = Join-Path $GameDir 'R2Northstar\plugins'
        $pluginDst = Join-Path $pluginDir 'bp_ort.dll'
        $pluginBackup = Join-Path $BackupDir 'bp_ort.dll.original'
        New-Item -ItemType Directory -Path $BackupDir -Force | Out-Null
        if ((Test-Path -LiteralPath $pluginDst) -and -not (Test-Path -LiteralPath $pluginBackup)) {
            Copy-Item -LiteralPath $pluginDst -Destination $pluginBackup -Force
        }
        New-Item -ItemType Directory -Path $pluginDir -Force | Out-Null
        Copy-Item -LiteralPath $bundledPlugin -Destination $pluginDst -Force
        Write-Info 'Installed bundled bp-ort AI plugin.'
    }

    if (-not $SkipPatch) {
        Write-Info 'Checking engine.dll and Northstar.dll patches...'
        & $Python (Join-Path $ToolsDir 'patch_engine.py') patch
        if ($LASTEXITCODE -ne 0) { throw 'engine.dll patch failed' }
        & $Python (Join-Path $ToolsDir 'patch_northstar.py') patch
        if ($LASTEXITCODE -ne 0) { throw 'Northstar.dll patch failed' }
    }

    Write-Info 'Preparing local configuration...'
    $clientCfg = Join-Path $GameDir 'R2Northstar\mods\Northstar.Client\mod\cfg\autoexec_ns_client.cfg'
    $serverCfg = Join-Path $GameDir 'R2Northstar\mods\Northstar.CustomServers\mod\cfg\autoexec_ns_server.cfg'
    [System.IO.File]::WriteAllText($clientCfg, (Replace-HostnameLine $clientCfg), $Utf8NoBom)

    $serverText = Replace-HostnameLine $serverCfg
    $marker = '// TF2BOT offline overrides'
    # Remove an older block appended by this launcher, then append a fresh one.
    $serverText = [regex]::Replace($serverText, '(?s)\r?\n?// TF2BOT offline overrides.*$', '')
    $serverText = $serverText.TrimEnd() + @"

$marker
ns_auth_allow_insecure 1
ns_report_server_to_masterserver 0
ns_report_sp_server_to_masterserver 0
bot_manager_enabled 0
bot_manager_target 12
bot_manager_max 16
bot_manager_min 2

"@
    [System.IO.File]::WriteAllText($serverCfg, $serverText, $Utf8NoBom)

    $modSrc = Join-Path $PkgDir 'mods\TF2BOT.OfflineDelayedBots'
    $modDst = Join-Path $GameDir 'R2Northstar\mods\TF2BOT.OfflineDelayedBots'
    $lobbyModSrc = Join-Path $PkgDir 'mods\TF2BOT.OfflineLobbyBots'
    $lobbyModDst = Join-Path $GameDir 'R2Northstar\mods\TF2BOT.OfflineLobbyBots'
    $introModSrc = Join-Path $PkgDir 'mods\TF2BOT.OfflineIntroBots'
    $introModDst = Join-Path $GameDir 'R2Northstar\mods\TF2BOT.OfflineIntroBots'
    if (-not $ManualLobby) {
        Write-Info 'Installing delayed bot manager and dropship intro bot mods...'
        if (-not (Test-Path -LiteralPath $modSrc)) { throw 'Delayed bot manager mod is missing from the offline package.' }
        if (Test-Path -LiteralPath $modDst) {
            Remove-Item -LiteralPath $modDst -Recurse -Force
        }
        Copy-Item -LiteralPath $modSrc -Destination $modDst -Recurse -Force
        if (Test-Path -LiteralPath $lobbyModDst) {
            Remove-Item -LiteralPath $lobbyModDst -Recurse -Force
        }
        if (-not (Test-Path -LiteralPath $introModSrc)) { throw 'Pre-intro bot mod is missing from the offline package.' }
        if (Test-Path -LiteralPath $introModDst) {
            Remove-Item -LiteralPath $introModDst -Recurse -Force
        }
        Copy-Item -LiteralPath $introModSrc -Destination $introModDst -Recurse -Force
        Enable-NorthstarMod 'TF2BOT.OfflineDelayedBots' '1.0.0'
        Enable-NorthstarMod 'TF2BOT.OfflineIntroBots' '1.0.0'
    } else {
        Write-Info 'Manual lobby mode: installing room bots, pre-intro match bots, and post-intro bot manager...'
        if (-not (Test-Path -LiteralPath $modSrc)) { throw 'Delayed bot manager mod is missing from the offline package.' }
        if (Test-Path -LiteralPath $modDst) {
            Remove-Item -LiteralPath $modDst -Recurse -Force
        }
        Copy-Item -LiteralPath $modSrc -Destination $modDst -Recurse -Force
        if (-not (Test-Path -LiteralPath $lobbyModSrc)) { throw 'Manual lobby bot mod is missing from the offline package.' }
        if (Test-Path -LiteralPath $lobbyModDst) {
            Remove-Item -LiteralPath $lobbyModDst -Recurse -Force
        }
        Copy-Item -LiteralPath $lobbyModSrc -Destination $lobbyModDst -Recurse -Force
        if (-not (Test-Path -LiteralPath $introModSrc)) { throw 'Pre-intro bot mod is missing from the offline package.' }
        if (Test-Path -LiteralPath $introModDst) {
            Remove-Item -LiteralPath $introModDst -Recurse -Force
        }
        Copy-Item -LiteralPath $introModSrc -Destination $introModDst -Recurse -Force
        Enable-NorthstarMod 'TF2BOT.OfflineDelayedBots' '1.0.0'
        Enable-NorthstarMod 'TF2BOT.OfflineLobbyBots' '1.0.0'
        Enable-NorthstarMod 'TF2BOT.OfflineIntroBots' '1.0.0'
    }

    $uid = Get-LocalUid
    $matchArgs = ''
    if (-not $ManualLobby) {
        $matchArgs = " +map $Map +setplaylist tdm"
    }
    $argsText = "-multiple -enablechathooks +ns_has_agreed_to_send_token 2 +grant_admin $uid,1004329002322 +ns_auth_allow_insecure 1 +ns_masterserver_hostname http://127.0.0.1:8765 +name mocx330" + $matchArgs
    [System.IO.File]::WriteAllText((Join-Path $GameDir 'ns_startup_args.txt'), $argsText, $Utf8NoBom)
    Write-Info "Startup args: $argsText"

    Write-Info 'Starting local LSX server on 3216...'
    $script:LsxProc = Start-LocalService (Join-Path $PkgDir 'lsx_server.py') 'lsx_server' 3216

    Write-Info 'Starting local mock master server on 8765...'
    $script:MockProc = Start-LocalService (Join-Path $PkgDir 'mock_master.py') 'mock_master' 8765

    Write-Info 'Starting EADesktop placeholder so OriginSDK does not start real EA App...'
    if (-not (Test-Path -LiteralPath $FakeExe)) {
        Copy-Item -LiteralPath (Join-Path $env:WINDIR 'System32\ping.exe') -Destination $FakeExe -Force
    }
    $script:FakeProc = Start-Process -FilePath $FakeExe -ArgumentList @('-n', '100000', '127.0.0.1') -PassThru -WindowStyle Hidden
    Start-Sleep -Milliseconds 800
    if ($script:FakeProc.HasExited) { throw 'The EADesktop placeholder exited unexpectedly.' }
    Write-Info ("EADesktop placeholder PID: " + $script:FakeProc.Id)

    Write-Info 'Launching Northstar with -noOriginStartup...'
    $launchCmd = Join-Path $PkgDir 'launch_offline.cmd'
    $launchTime = Get-Date
    & cmd.exe /c $launchCmd

    for ($i = 0; $i -lt 60; $i++) {
        $script:Game = Get-Process -Name 'NorthstarLauncher' -ErrorAction SilentlyContinue |
            Where-Object { $_.MainWindowHandle -ne 0 } |
            Sort-Object StartTime -Descending | Select-Object -First 1
        if ($script:Game) { break }
        Start-Sleep -Seconds 1
    }
    if (-not $script:Game) { throw 'Titanfall 2 did not start.' }
    Write-Info ("Game PID: " + $script:Game.Id)

    if ($ManualLobby) {
        Write-Info 'Manual lobby mode: waiting for the game to reach the main menu...'
        $logDir = Join-Path $GameDir 'R2Northstar\logs'
        $gameLog = $null
        $menuSeen = $false
        $deadline = (Get-Date).AddSeconds(90)
        while ((Get-Date) -lt $deadline) {
            if (-not (Get-Process -Id $script:Game.Id -ErrorAction SilentlyContinue)) {
                throw 'Titanfall 2 exited before reaching the main menu.'
            }
            Stop-RealEaApp
            $logs = Get-ChildItem -LiteralPath $logDir -Filter 'nslog*.txt' -File -ErrorAction SilentlyContinue |
                Where-Object { $_.LastWriteTime -ge $launchTime.AddSeconds(-3) } |
                Sort-Object LastWriteTime -Descending
            if ($logs) {
                $gameLog = $logs[0]
                try {
                    $content = Get-Content -Raw -LiteralPath $gameLog.FullName -ErrorAction Stop
                    if ($content -match 'menu_MainMenu menu opened') { $menuSeen = $true; break }
                } catch {}
            }
            Start-Sleep -Milliseconds 500
        }
        if (-not $menuSeen) {
            $elapsed = ((Get-Date) - $launchTime).TotalSeconds
            if ($elapsed -lt 60) {
                Start-Sleep -Seconds ([int](60 - $elapsed))
            }
            Write-Info 'Main menu marker was not found in the log; the game is left running at the menu.'
        } else {
            Write-Info 'Main menu is ready.'
        }

        if (-not $NoCleanupWatcher) {
            $watchScript = Join-Path $ToolsDir 'watch_cleanup.ps1'
            $watchArgs = "-NoProfile -ExecutionPolicy Bypass -File `"$watchScript`" -GamePid $($script:Game.Id) -LsxPid $($script:LsxProc.Id) -MockPid $($script:MockProc.Id) -FakePid $($script:FakeProc.Id)"
            Start-Process -FilePath 'powershell.exe' -ArgumentList $watchArgs -WindowStyle Hidden
            Write-Info 'Cleanup watcher started; closing the game will stop the local services and placeholder.'
        }

        Write-Host ''
        Write-Host '============================================================'
        Write-Host '  Offline services are running. Titanfall 2 is at the main menu.'
        Write-Host '  Next steps in game:'
        Write-Host '    1. Go to Multiplayer and press Launch Northstar.'
        Write-Host '    2. Choose Private Match and create the room.'
        Write-Host '    3. Select the mode/map and start the match.'
        Write-Host '  The real EA App was not used; only the placeholder EADesktop exists.'
        Write-Host '  Close the game to stop the local services automatically.'
        Write-Host '============================================================'
        exit 0
    }

    Write-Info "Waiting for map $Map and bots (up to 150 seconds)..."
    $gameLog = $null
    $success = $false
    $logDir = Join-Path $GameDir 'R2Northstar\logs'
    $deadline = (Get-Date).AddSeconds(150)
    while ((Get-Date) -lt $deadline) {
        $current = Get-Process -Id $script:Game.Id -ErrorAction SilentlyContinue
        if (-not $current) { break }

        Stop-RealEaApp

        $logs = Get-ChildItem -LiteralPath $logDir -Filter 'nslog*.txt' -File -ErrorAction SilentlyContinue |
            Where-Object { $_.LastWriteTime -ge $launchTime.AddSeconds(-3) } |
            Sort-Object LastWriteTime -Descending
        if ($logs) {
            $gameLog = $logs[0]
            try {
                $content = Get-Content -Raw -LiteralPath $gameLog.FullName -ErrorAction Stop
                if ($content -match 'spawned a bot') { $success = $true; break }
            } catch {
            }
        }
        Start-Sleep -Seconds 1
    }

    if (-not $success) {
        $tail = ''
        if ($gameLog) {
            try { $tail = (Get-Content -LiteralPath $gameLog.FullName -Tail 30 -ErrorAction SilentlyContinue) -join "`n" } catch {}
        }
        throw "Map/bots did not start within 150 seconds.`n$tail"
    }

    Stop-RealEaApp

    if ($gameLog) {
        $introStarted = $false
        try {
            $content = Get-Content -Raw -LiteralPath $gameLog.FullName -ErrorAction Stop
            $introStarted = $content -match 'starting dropship intro'
        } catch {}
        if ($introStarted) {
            Write-Info 'Dropship intro detected; waiting for the intro to finish...'
            $introDeadline = (Get-Date).AddSeconds(45)
            while ((Get-Date) -lt $introDeadline) {
                if (-not (Get-Process -Id $script:Game.Id -ErrorAction SilentlyContinue)) { break }
                try {
                    $content = Get-Content -Raw -LiteralPath $gameLog.FullName -ErrorAction Stop
                    if ($content -match 'intro finished!') {
                        Write-Info 'Dropship intro finished.'
                        break
                    }
                } catch {}
                Start-Sleep -Milliseconds 500
            }
        }
    }

    if ($gameLog) { Write-Info ("Game log: " + $gameLog.FullName) }

    if (-not $NoCleanupWatcher) {
        $watchScript = Join-Path $ToolsDir 'watch_cleanup.ps1'
        $watchArgs = "-NoProfile -ExecutionPolicy Bypass -File `"$watchScript`" -GamePid $($script:Game.Id) -LsxPid $($script:LsxProc.Id) -MockPid $($script:MockProc.Id) -FakePid $($script:FakeProc.Id)"
        Start-Process -FilePath 'powershell.exe' -ArgumentList $watchArgs -WindowStyle Hidden
        Write-Info 'Cleanup watcher started; closing the game will stop the local services and placeholder.'
    }

    Write-Host ''
    Write-Host '============================================================'
    Write-Host ("  Offline bot match started: " + $Map)
    Write-Host ("  Game PID:  " + $script:Game.Id)
    Write-Host ("  Placeholder EADesktop PID: " + $script:FakeProc.Id)
    Write-Host '  Real EA App was not used; only the placeholder process exists.'
    Write-Host '  Close the game to stop the local services automatically.'
    Write-Host '============================================================'
    exit 0
} catch {
    Write-Host ''
    Write-Host ("ERROR: " + $_.Exception.Message) -ForegroundColor Red

    try {
        if ($script:Game) { Stop-Process -Id $script:Game.Id -Force -ErrorAction SilentlyContinue }
    } catch {}
    try {
        if ($script:LsxProc -and -not $script:LsxProc.HasExited) { Stop-Process -Id $script:LsxProc.Id -Force -ErrorAction SilentlyContinue }
    } catch {}
    try {
        if ($script:MockProc -and -not $script:MockProc.HasExited) { Stop-Process -Id $script:MockProc.Id -Force -ErrorAction SilentlyContinue }
    } catch {}
    try {
        if ($script:FakeProc -and -not $script:FakeProc.HasExited) { Stop-Process -Id $script:FakeProc.Id -Force -ErrorAction SilentlyContinue }
    } catch {}
    exit 1
}
