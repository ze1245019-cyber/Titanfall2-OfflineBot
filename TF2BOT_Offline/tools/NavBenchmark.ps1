param(
    [string[]]$Maps = @('mp_forwardbase_kodai', 'mp_eden'),
    [int]$Seconds = 120,
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
$ToolsDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$PkgDir = Split-Path -Parent $ToolsDir
$GameDir = Split-Path -Parent $PkgDir
$StartScript = Join-Path $PkgDir 'Start-OfflineBots.ps1'
$LogDir = Join-Path $GameDir 'R2Northstar\logs'
$FakeExe = Join-Path (Join-Path $PkgDir 'fake') 'EADesktop.exe'

function Stop-OfflineProcesses {
    Get-Process -Name NorthstarLauncher, Titanfall2 -ErrorAction SilentlyContinue |
        ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
    try {
        Get-CimInstance Win32_Process -ErrorAction SilentlyContinue |
            Where-Object {
                $_.Name -eq 'python.exe' -and
                $_.CommandLine -and
                $_.CommandLine -match 'lsx_server\.py|mock_master\.py'
            } |
            ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    } catch {}
    try {
        Get-CimInstance Win32_Process -Filter "Name='EADesktop.exe'" -ErrorAction SilentlyContinue |
            Where-Object { $_.ExecutablePath -and $_.ExecutablePath -ieq $FakeExe } |
            ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    } catch {}
}

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $PkgDir 'logs'
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
if (-not (Test-Path -LiteralPath $StartScript)) {
    throw "找不到离线启动脚本：$StartScript"
}


# The plugin reads this at load time to enable per-bot nav event logs.
$env:TF2BOT_NAV_DEBUG = '2'

$runStamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$results = @()
$stageLog = Join-Path $OutputDirectory "nav-benchmark-$runStamp.stage.log"
function Write-Stage([string]$Message) {
    Add-Content -LiteralPath $stageLog -Value ((Get-Date).ToString('HH:mm:ss.fff') + ' ' + $Message) -ErrorAction SilentlyContinue
}

foreach ($map in $Maps) {
    Write-Host "[NavBenchmark] 地图 $map，运行 $Seconds 秒..."
    $mapResult = [ordered]@{
        map = $map
        seconds = $Seconds
        startedAt = (Get-Date).ToString('o')
        log = ''
        stats = @()
        eventsByType = @{}
        eventsByBot = @{}
        totalEvents = 0
        error = ''
    }

    try {
        Write-Stage "map=$map begin"
        Start-Sleep -Seconds 1
        $priorLogs = @(Get-ChildItem -LiteralPath $LogDir -File -Filter 'nslog*.txt' -ErrorAction SilentlyContinue |
            ForEach-Object { $_.FullName })
        # Start the launcher without waiting on its stdout pipe. The game and
        # local services inherit handles, so a synchronous pipeline call can
        # hang even after the launcher script itself has finished.
        Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -ArgumentList @(
            '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $StartScript,
            '-Map', $map, '-NoPause'
        ) | Out-Null
        Write-Stage "map=$map start script spawned"

        # Wait for the new session's actual Playing marker. Do not accept an
        # old nslog file from a previous run; it already contains the marker.
        $latest = $null
        $matchDeadline = (Get-Date).AddSeconds(240)
        while ((Get-Date) -lt $matchDeadline) {
            $probe = Get-ChildItem -LiteralPath $LogDir -File -Filter 'nslog*.txt' -ErrorAction SilentlyContinue |
                Where-Object { $priorLogs -notcontains $_.FullName } |
                Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($probe -and (Select-String -LiteralPath $probe.FullName -Pattern 'TF2BOT delayed bots: match playing' -SimpleMatch -Quiet -ErrorAction SilentlyContinue)) {
                $latest = $probe
                break
            }
            Start-Sleep -Seconds 2
        }
        if (-not $latest) {
            throw '等待对局进入 Playing 超时。'
        }

        Write-Stage "map=$map match marker found log=$($latest.FullName)"
        Write-Host "[NavBenchmark] $map 已进入对局，采样 $Seconds 秒..."
        Start-Sleep -Seconds $Seconds
        Write-Stage "map=$map sample sleep done"
        $mapResult.log = $latest.FullName

        $lines = @(Get-Content -LiteralPath $latest.FullName -ErrorAction SilentlyContinue)
        Write-Stage "map=$map log loaded lines=$($lines.Count)"
        $mapResult.stats = @($lines | Where-Object {
            $_ -match 'nav stats:|nav follow:|nav jump types:'
        } | Select-Object -Last 6)

        $typeCounts = @{}
        $botCounts = @{}
        $total = 0
        foreach ($line in $lines) {
            if ($line -notmatch 'nav event: bot=(\d+) event=(\S+)') { continue }
            $bot = $Matches[1]
            $event = $Matches[2]
            $total++
            if (-not $typeCounts.ContainsKey($event)) { $typeCounts[$event] = 0 }
            $typeCounts[$event]++
            if (-not $botCounts.ContainsKey($bot)) { $botCounts[$bot] = 0 }
            $botCounts[$bot]++
        }
        $mapResult.eventsByType = $typeCounts
        $mapResult.eventsByBot = $botCounts
        $mapResult.totalEvents = $total
        Write-Stage "map=$map parsed total=$total"
    }
    catch {
        $mapResult.error = $_.Exception.Message
        Write-Warning "[NavBenchmark] $map 失败：$($_.Exception.Message)"
    }
    finally {
        Write-Stage "map=$map stopping"
        Stop-OfflineProcesses
        Write-Stage "map=$map stopped"
        Start-Sleep -Seconds 2
    }

    $results += [pscustomobject]$mapResult
}

$reportPath = Join-Path $OutputDirectory "nav-benchmark-$runStamp.txt"
Write-Stage "writing report $reportPath"
$reportLines = @()
foreach ($result in $results) {
    $events = @()
    foreach ($key in ($result.eventsByType.Keys | Sort-Object)) {
        $events += ("{0}={1}" -f $key, $result.eventsByType[$key])
    }
    $bots = @()
    foreach ($key in ($result.eventsByBot.Keys | Sort-Object)) {
        $bots += ("{0}={1}" -f $key, $result.eventsByBot[$key])
    }
    $reportLines += ("map={0}" -f $result.map)
    $reportLines += ("seconds={0}" -f $result.seconds)
    $reportLines += ("log={0}" -f $result.log)
    $reportLines += ("total_events={0}" -f $result.totalEvents)
    $reportLines += ("events={0}" -f ($events -join ' '))
    $reportLines += ("bots={0}" -f ($bots -join ' '))
    $reportLines += ("error={0}" -f $result.error)
    foreach ($stat in $result.stats) {
        $reportLines += ("stat={0}" -f $stat)
    }
    $reportLines += ''
}
Set-Content -LiteralPath $reportPath -Value $reportLines -Encoding UTF8
Write-Stage "report written"
$results | ForEach-Object {
    $types = if ($_.eventsByType.Count -gt 0) {
        ($_.eventsByType.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ' '
    } else { '(none)' }
    Write-Host ("[NavBenchmark] {0} events={1} {2}" -f $_.map, $_.totalEvents, $types)
    if ($_.error) { Write-Host ("[NavBenchmark] {0} error={1}" -f $_.map, $_.error) }
}
Write-Host "[NavBenchmark] 报告：$reportPath"
