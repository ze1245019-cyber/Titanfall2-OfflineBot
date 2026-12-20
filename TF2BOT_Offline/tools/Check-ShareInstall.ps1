param([string]$GameDirOverride = '')

$ErrorActionPreference = 'Stop'

$PkgDir = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($GameDirOverride)) {
    $GameDir = Split-Path -Parent $PkgDir
} else {
    $GameDir = $GameDirOverride
}
$script:issues = 0
$script:warnings = 0

function Write-Ok([string]$Message) {
    Write-Host ('[OK]   ' + $Message) -ForegroundColor Green
}
function Write-Warn([string]$Message) {
    Write-Host ('[WARN] ' + $Message) -ForegroundColor Yellow
    $script:warnings++
}
function Write-Fail([string]$Message) {
    Write-Host ('[FAIL] ' + $Message) -ForegroundColor Red
    $script:issues++
}

Write-Host '=== Titanfall 2 离线 Bot 分享版 - 安装检查 ==='
Write-Host ('游戏目录: ' + $GameDir)
Write-Host ''

$exe = Join-Path $GameDir 'Titanfall2.exe'
if (Test-Path -LiteralPath $exe) {
    Write-Ok '找到 Titanfall2.exe'
} else {
    Write-Fail '没有找到 Titanfall2.exe。请把压缩包里的 TF2BOT_Offline 文件夹和 bat 文件放到 Titanfall 2 根目录（与 Titanfall2.exe 同级）。'
}

$buildFile = Join-Path $GameDir 'build.txt'
if (Test-Path -LiteralPath $buildFile) {
    $buildVersion = (Get-Content -Raw -LiteralPath $buildFile).Trim()
    if ($buildVersion -eq 'Titanfall2_v2_0_11_0') {
        Write-Ok ('游戏版本正确: ' + $buildVersion)
    } else {
        Write-Fail ('游戏版本为 ' + $buildVersion + '；本分享版只适配 Titanfall2_v2_0_11_0。补丁偏移和哈希不兼容时请勿使用。')
    }
} else {
    Write-Fail '缺少 build.txt，无法确认 Titanfall 2 版本。'
}

$bundledPlugin = Join-Path $PkgDir 'plugins\bp_ort.dll'
foreach ($item in @(
    @{ Path = 'R2Northstar\Northstar.dll'; Desc = 'Northstar' },
    @{ Path = 'R2Northstar\plugins\bp_ort.dll'; Desc = 'bp-ort 插件' },
    @{ Path = 'R2Northstar\mods\Northstar.Client'; Desc = 'Northstar.Client' },
    @{ Path = 'R2Northstar\mods\Northstar.CustomServers'; Desc = 'Northstar.CustomServers' },
    @{ Path = 'R2Northstar\mods\Northstar.Custom'; Desc = 'Northstar.Custom' }
)) {
    $full = Join-Path $GameDir $item.Path
    if ($item.Path -eq 'R2Northstar\plugins\bp_ort.dll' -and -not (Test-Path -LiteralPath $full) -and (Test-Path -LiteralPath $bundledPlugin)) {
        Write-Ok 'bp-ort 插件已随包附带，首次启动时会自动安装。'
    } elseif (Test-Path -LiteralPath $full) {
        Write-Ok ('找到 ' + $item.Desc + ': ' + $item.Path)
    } else {
        Write-Fail ('缺少 ' + $item.Desc + ': ' + $item.Path + '。请先安装 Northstar v1.31.16；bp-ort 请使用随包版本或放到 R2Northstar\plugins。')
    }
}

$engineOriginal = '58eb1a1b44b30275bdd21368de264d856bc310d37d93a0f76f111f0026913487'
$enginePatched = 'b6bb9bb0374c88b290cafe4fd58008f5e496d963172f87f937155706df55bea1'
$enginePath = Join-Path $GameDir 'bin\x64_retail\engine.dll'
if (Test-Path -LiteralPath $enginePath) {
    $h = (Get-FileHash -LiteralPath $enginePath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($h -eq $engineOriginal) {
        Write-Ok 'engine.dll 是原版；首次启动会创建备份并自动打补丁。'
    } elseif ($h -eq $enginePatched) {
        Write-Ok 'engine.dll 已经是本分享版对应的补丁版本。'
    } else {
        Write-Warn ('engine.dll 哈希不在支持的“原版 / 本分享版已打补丁”列表中。若之前装过旧版补丁，请先用旧备份或 Steam 校验文件完整性恢复原版，再使用本包。')
    }
} else {
    Write-Fail '缺少 bin\x64_retail\engine.dll'
}

$nsOriginal = '3670757506c9f83cc2cc165b00db1c224df05e29334d0ab721a1c638f617b8f4'
$nsPatched = '7bd3334b53153248dc2660f1bd9ef94a2473f20a8d04bdea4d6bfebec7bd2091'
$nsPath = Join-Path $GameDir 'R2Northstar\Northstar.dll'
if (Test-Path -LiteralPath $nsPath) {
    $h = (Get-FileHash -LiteralPath $nsPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($h -eq $nsOriginal) {
        Write-Ok 'Northstar.dll 是原版 v1.31.16；首次启动会创建备份并自动打补丁。'
    } elseif ($h -eq $nsPatched) {
        Write-Ok 'Northstar.dll 已经是本分享版对应的补丁版本。'
    } else {
        Write-Warn 'Northstar.dll 哈希不在支持的“原版 v1.31.16 / 本分享版已打补丁”列表中。请确认 Northstar 版本和文件完整性。'
    }
} else {
    Write-Fail '缺少 R2Northstar\Northstar.dll'
}

$rootBat = Join-Path (Split-Path -Parent $PkgDir) '一键切换正版与离线.bat'
if (-not (Test-Path -LiteralPath $rootBat)) {
    Write-Fail '分享包缺少一键切换入口: 一键切换正版与离线.bat'
}

foreach ($rel in @(
    'Start-OfflineBots.ps1',
    'lsx_server.py',
    'mock_master.py',
    'launch_offline.cmd',
    'tools\patch_engine.py',
    'tools\patch_northstar.py',
    'tools\Restore-StableMode.ps1',
    'tools\Switch-TF2Mode.ps1',
    'mods\TF2BOT.OfflineDelayedBots\mod.json',
    'mods\TF2BOT.OfflineLobbyBots\mod.json',
    'mods\TF2BOT.OfflineIntroBots\mod.json',
    'python\python.exe',
    'python\python312._pth',
    'pylibs\Crypto\__init__.py',
    'pylibs\pefile.py'
)) {
    $full = Join-Path $PkgDir $rel
    if (-not (Test-Path -LiteralPath $full)) {
        Write-Fail ('分享包文件不完整: ' + $rel)
    }
}

$py = Join-Path $PkgDir 'python\python.exe'
if (Test-Path -LiteralPath $py) {
    $oldPythonPath = $env:PYTHONPATH
    try {
        $env:PYTHONPATH = Join-Path $PkgDir 'pylibs'
        & $py -c "import Crypto, pefile" 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) {
            Write-Ok '内置 Python 3.12 运行时可以正常导入 Crypto 和 pefile。'
        } else {
            Write-Fail '内置 Python 无法导入 Crypto/pefile。请检查压缩包是否完整解压，以及杀毒软件是否隔离了 pylibs 或 python 目录。'
        }
    } catch {
        Write-Fail ('内置 Python 运行失败: ' + $_.Exception.Message)
    } finally {
        if ($null -eq $oldPythonPath) { Remove-Item Env:PYTHONPATH -ErrorAction SilentlyContinue } else { $env:PYTHONPATH = $oldPythonPath }
    }
}

if (Get-Process -Name 'steam' -ErrorAction SilentlyContinue) {
    Write-Ok 'Steam 正在运行。'
} else {
    Write-Warn 'Steam 当前没有运行。启动游戏前请先打开 Steam（离线模式也可以）。'
}

Write-Host ''
if ($script:issues -eq 0) {
    Write-Host '检查通过，可以双击启动器。' -ForegroundColor Green
    if ($script:warnings -gt 0) {
        Write-Host ('有 ' + $script:warnings + ' 条警告；如果启动器报告补丁字节不匹配，请按上面的提示恢复原版文件。') -ForegroundColor Yellow
    }
    exit 0
} else {
    Write-Host ('检查未通过：' + $script:issues + ' 项关键问题。请先按上面的提示处理。') -ForegroundColor Red
    exit 1
}
