param(
    [int]$GamePid,
    [int]$LsxPid,
    [int]$MockPid,
    [int]$FakePid
)

try {
    Wait-Process -Id $GamePid -ErrorAction SilentlyContinue
} catch {
}

# Give a final pdata write a moment to finish before stopping the local mock master.
Start-Sleep -Seconds 2

foreach ($id in @($LsxPid, $MockPid, $FakePid)) {
    if ($id -gt 0) {
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
}
