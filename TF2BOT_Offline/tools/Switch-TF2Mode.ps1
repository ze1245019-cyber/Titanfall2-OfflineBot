param(
    [ValidateSet('GUI', 'Status', 'Official', 'Offline', 'Manual', 'FrontierDefense')]
    [string]$Mode = 'GUI',
    [switch]$NoLaunch,
    [switch]$NoPause
)

$ErrorActionPreference = 'Stop'

if ($env:TF2_LAUNCHER -eq '1') {
    try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false) } catch {}
}

$ToolsDir = $PSScriptRoot
$PkgDir = Split-Path -Parent $ToolsDir
$GameDir = Split-Path -Parent $PkgDir
$StartScript = Join-Path $PkgDir 'Start-OfflineBots.ps1'
$RestoreScript = Join-Path $ToolsDir 'Restore-StableMode.ps1'
$StopScript = Join-Path $ToolsDir 'Stop-OfflineEnv.ps1'
$BackupDir = Join-Path $PkgDir 'backup'
$EnginePath = Join-Path $GameDir 'bin\x64_retail\engine.dll'
$NorthstarPath = Join-Path $GameDir 'R2Northstar\Northstar.dll'

# Hashes for the supported Titanfall 2 v2_0_11_0 and Northstar v1.31.16 builds.
$EngineOriginal = '58eb1a1b44b30275bdd21368de264d856bc310d37d93a0f76f111f0026913487'
$EnginePatched = 'b6bb9bb0374c88b290cafe4fd58008f5e496d963172f87f937155706df55bea1'
$NorthstarOriginal = '3670757506c9f83cc2cc165b00db1c224df05e29334d0ab721a1c638f617b8f4'
$NorthstarPatched = '7bd3334b53153248dc2660f1bd9ef94a2473f20a8d04bdea4d6bfebec7bd2091'

$OfflineModNames = @(
    'TF2BOT.OfflineDelayedBots',
    'TF2BOT.OfflineLobbyBots',
    'TF2BOT.OfflineIntroBots'
)
$BackupNames = @(
    'engine.dll.original',
    'Northstar.dll.original',
    'autoexec_ns_client.original.cfg',
    'autoexec_ns_server.original.cfg',
    'ns_startup_args.stable.txt'
)

function Get-FileHashLower([string]$Path) {
    if (Test-Path -LiteralPath $Path) {
        return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    return $null
}

function Get-ModeInfo {
    $engineHash = Get-FileHashLower $EnginePath
    $northstarHash = Get-FileHashLower $NorthstarPath
    $modsFound = @($OfflineModNames | Where-Object {
        Test-Path -LiteralPath (Join-Path $GameDir ('R2Northstar\mods\' + $_))
    })

    $hasBackups = $true
    foreach ($name in $BackupNames) {
        if (-not (Test-Path -LiteralPath (Join-Path $BackupDir $name))) {
            $hasBackups = $false
            break
        }
    }

    $hashesKnown = ($null -ne $engineHash) -and ($null -ne $northstarHash) -and
        ($engineHash -eq $EngineOriginal -or $engineHash -eq $EnginePatched) -and
        ($northstarHash -eq $NorthstarOriginal -or $northstarHash -eq $NorthstarPatched)

    if (($engineHash -eq $EnginePatched) -or ($northstarHash -eq $NorthstarPatched) -or ($modsFound.Count -gt 0)) {
        $state = 'Offline'
        $label = '离线 Bot'
    } elseif (($engineHash -eq $EngineOriginal) -and ($northstarHash -eq $NorthstarOriginal)) {
        $state = 'Official'
        $label = '正版'
    } else {
        $state = 'Unknown'
        $label = '未知版本 / 文件已被修改'
    }

    [pscustomobject]@{
        State = $state
        Label = $label
        EngineHash = $engineHash
        NorthstarHash = $northstarHash
        OfflineMods = $modsFound.Count
        HasBackups = $hasBackups
        HashesKnown = $hashesKnown
    }
}

function Get-SteamExe {
    $candidates = @()
    try {
        $key = Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction Stop
        if ($key.SteamPath) {
            $candidates += (Join-Path ($key.SteamPath -replace '/', '\') 'steam.exe')
        }
    } catch {
    }
    try {
        $key = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam' -ErrorAction Stop
        if ($key.InstallPath) {
            $candidates += (Join-Path ($key.InstallPath -replace '/', '\') 'steam.exe')
        }
    } catch {
    }
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) {
            return $candidate
        }
    }
    return $null
}

function Start-OfficialGame {
    Write-Host '正在通过 Steam 启动正版 Titanfall 2...'
    Write-Host '正版模式需要真实的 Steam 和 EA App，不会启动本地离线认证服务。'
    $steam = Get-SteamExe
    if ($steam) {
        Start-Process -FilePath $steam -ArgumentList '-applaunch 1237970' | Out-Null
    } else {
        Start-Process 'steam://rungameid/1237970' | Out-Null
    }
}

function Invoke-OfficialMode {
    $info = Get-ModeInfo
    Write-Host ('当前状态: ' + $info.Label)

    if ($info.State -eq 'Offline') {
        if (-not $info.HashesKnown) {
            throw '检测到未识别的游戏版本或文件内容，未覆盖任何文件。请先在 Steam 中对 Titanfall 2 验证文件完整性。'
        }
        if (-not $info.HasBackups) {
            throw '缺少原版文件备份，无法自动切回正版。请先在 Steam 中对 Titanfall 2 验证文件完整性，再重新启动离线模式以重建备份。'
        }
        & $RestoreScript
    } else {
        & $StopScript
    }

    if ($NoLaunch) {
        Write-Host '正版文件切换完成（未启动游戏）。'
        return
    }
    Start-OfficialGame
}

function Invoke-OfflineMode([bool]$Manual) {
    if (-not (Test-Path -LiteralPath $StartScript)) {
        throw '缺少 Start-OfflineBots.ps1。'
    }
    $params = @{}
    if ($Manual) {
        $params['ManualLobby'] = $true
    }
    if ($NoLaunch) {
        $params['NoLaunch'] = $true
    }
    & $StartScript @params
}

function Invoke-FrontierDefenseMode {
    if (-not (Test-Path -LiteralPath $StartScript)) {
        throw '缺少 Start-OfflineBots.ps1。'
    }
    $params = @{
        Map = 'mp_forwardbase_kodai'
        Playlist = 'fd_easy'
        GameMode = 'fd'
    }
    if ($NoLaunch) {
        $params['NoLaunch'] = $true
    }
    & $StartScript @params
}

if ($Mode -eq 'Status') {
    $info = Get-ModeInfo
    Write-Host ('State=' + $info.State)
    Write-Host ('Label=' + $info.Label)
    Write-Host ('EngineHash=' + $info.EngineHash)
    Write-Host ('NorthstarHash=' + $info.NorthstarHash)
    Write-Host ('OfflineMods=' + $info.OfflineMods)
    Write-Host ('HasBackups=' + $info.HasBackups)
    Write-Host ('HashesKnown=' + $info.HashesKnown)
    exit 0
}

if ($Mode -in @('Official', 'Offline', 'Manual', 'FrontierDefense')) {
    try {
        if ($Mode -eq 'Official') {
            Invoke-OfficialMode
        } elseif ($Mode -eq 'Offline') {
            Invoke-OfflineMode $false
        } elseif ($Mode -eq 'Manual') {
            Invoke-OfflineMode $true
        } else {
            Invoke-FrontierDefenseMode
        }
        exit 0
    } catch {
        Write-Host ('[错误] ' + $_.Exception.Message) -ForegroundColor Red
        if (-not $NoPause) { Read-Host '按 Enter 关闭' }
        exit 1
    }
}

# GUI mode
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

try {
    [System.Windows.Forms.Application]::EnableVisualStyles()
    $script:SwitcherPath = $PSCommandPath

    function Start-SwitchChild([string]$TargetMode) {
        $arguments = @(
            '-NoProfile',
            '-ExecutionPolicy',
            'Bypass',
            '-File',
            ('"' + $script:SwitcherPath + '"'),
            '-Mode',
            $TargetMode
        )
        Start-Process -FilePath 'powershell.exe' -ArgumentList $arguments -WindowStyle Normal | Out-Null
    }

    $info = Get-ModeInfo
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'Titanfall 2 模式切换'
    $form.ClientSize = New-Object System.Drawing.Size(520, 330)
    $form.StartPosition = 'CenterScreen'
    $form.FormBorderStyle = 'FixedSingle'
    $form.MaximizeBox = $false
    $form.BackColor = [System.Drawing.Color]::FromArgb(21, 24, 30)
    $form.ForeColor = [System.Drawing.Color]::White
    $form.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 10)
    $form.ShowIcon = $false

    $title = New-Object System.Windows.Forms.Label
    $title.Text = 'TITANFALL 2'
    $title.Location = New-Object System.Drawing.Point(28, 18)
    $title.Size = New-Object System.Drawing.Size(460, 34)
    $title.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 18, [System.Drawing.FontStyle]::Bold)
    $title.ForeColor = [System.Drawing.Color]::FromArgb(240, 244, 251)
    $form.Controls.Add($title)

    $subtitle = New-Object System.Windows.Forms.Label
    $subtitle.Text = '正版 / 离线 Bot 一键切换'
    $subtitle.Location = New-Object System.Drawing.Point(30, 56)
    $subtitle.Size = New-Object System.Drawing.Size(460, 22)
    $subtitle.ForeColor = [System.Drawing.Color]::FromArgb(163, 174, 194)
    $form.Controls.Add($subtitle)

    $status = New-Object System.Windows.Forms.Label
    $statusText = '当前状态：' + $info.Label
    if ($info.State -eq 'Offline' -and -not $info.HasBackups) {
        $statusText = $statusText + '（缺少原版备份）'
    }
    $status.Text = $statusText
    $status.Location = New-Object System.Drawing.Point(30, 95)
    $status.Size = New-Object System.Drawing.Size(460, 28)
    $status.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 12, [System.Drawing.FontStyle]::Bold)
    if ($info.State -eq 'Official') {
        $status.ForeColor = [System.Drawing.Color]::FromArgb(100, 172, 255)
    } elseif ($info.State -eq 'Offline') {
        $status.ForeColor = [System.Drawing.Color]::FromArgb(255, 173, 82)
    } else {
        $status.ForeColor = [System.Drawing.Color]::FromArgb(255, 210, 100)
    }
    $form.Controls.Add($status)

    $hint = New-Object System.Windows.Forms.Label
    $hint.Text = '切换会自动还原或应用游戏文件，请先退出正在运行的游戏。'
    $hint.Location = New-Object System.Drawing.Point(30, 125)
    $hint.Size = New-Object System.Drawing.Size(460, 22)
    $hint.ForeColor = [System.Drawing.Color]::FromArgb(135, 145, 164)
    $hint.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 9)
    $form.Controls.Add($hint)

    function New-Button([string]$Text, [System.Drawing.Point]$Location, [System.Drawing.Color]$Color) {
        $button = New-Object System.Windows.Forms.Button
        $button.Text = $Text
        $button.Location = $Location
        $button.Size = New-Object System.Drawing.Size(220, 76)
        $button.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
        $button.FlatAppearance.BorderSize = 0
        $button.BackColor = $Color
        $button.ForeColor = [System.Drawing.Color]::White
        $button.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 11, [System.Drawing.FontStyle]::Bold)
        $button.UseVisualStyleBackColor = $false
        return $button
    }

    $officialButton = New-Button "启动正版`r`nSteam / EA App" (New-Object System.Drawing.Point(30, 158)) ([System.Drawing.Color]::FromArgb(48, 101, 171))
    $offlineButton = New-Button "启动离线 Bot`r`n本地 TDM 6v6" (New-Object System.Drawing.Point(270, 158)) ([System.Drawing.Color]::FromArgb(207, 100, 38))
    $form.Controls.Add($officialButton)
    $form.Controls.Add($offlineButton)

    $officialButton.Add_Click({
        Start-SwitchChild 'Official'
        $form.Close()
    })
    $offlineButton.Add_Click({
        Start-SwitchChild 'Offline'
        $form.Close()
    })

    $footer = New-Object System.Windows.Forms.Label
    $footer.Text = '离线模式会重新应用补丁并启动本地认证；正版模式会恢复原版文件后启动 Steam/EA App。'
    $footer.Location = New-Object System.Drawing.Point(30, 246)
    $footer.Size = New-Object System.Drawing.Size(460, 22)
    $footer.ForeColor = [System.Drawing.Color]::FromArgb(135, 145, 164)
    $footer.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 8.5)
    $form.Controls.Add($footer)

    $manualLink = New-Object System.Windows.Forms.LinkLabel
    $manualLink.Text = '离线 Bot：手动选图 / 建房'
    $manualLink.Location = New-Object System.Drawing.Point(30, 282)
    $manualLink.AutoSize = $true
    $manualLink.LinkColor = [System.Drawing.Color]::FromArgb(255, 173, 82)
    $manualLink.ActiveLinkColor = [System.Drawing.Color]::FromArgb(255, 210, 130)
    $form.Controls.Add($manualLink)
    $manualLink.Add_Click({
        Start-SwitchChild 'Manual'
        $form.Close()
    })

    $closeButton = New-Object System.Windows.Forms.Button
    $closeButton.Text = '关闭'
    $closeButton.Location = New-Object System.Drawing.Point(400, 276)
    $closeButton.Size = New-Object System.Drawing.Size(90, 28)
    $closeButton.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
    $closeButton.FlatAppearance.BorderSize = 0
    $closeButton.BackColor = [System.Drawing.Color]::FromArgb(48, 54, 66)
    $closeButton.ForeColor = [System.Drawing.Color]::FromArgb(210, 218, 232)
    $closeButton.UseVisualStyleBackColor = $false
    $form.Controls.Add($closeButton)
    $closeButton.Add_Click({ $form.Close() })

    [void]$form.ShowDialog()
} catch {
    [System.Windows.Forms.MessageBox]::Show(
        [string]$_.Exception.Message,
        'Titanfall 2 模式切换',
        [System.Windows.Forms.MessageBoxButtons]::OK,
        [System.Windows.Forms.MessageBoxIcon]::Error
    ) | Out-Null
}
