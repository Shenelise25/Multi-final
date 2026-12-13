# Local smoke test only. The course videos still require two physical computers.
$ErrorActionPreference = 'Stop'
$logs = Join-Path $PSScriptRoot 'Logs/NetworkChecks'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
function Start-TestPlayer($binary, $name, $port, $seconds, $mode) {
    $exe = Join-Path $PSScriptRoot "Builds/$binary"
    $log = Join-Path $logs "$name.log"
    $options = "-batchmode -nographics -lighthousePort $port -lighthouseQuit $seconds $mode -logFile `"$log`""
    Start-Process -FilePath $exe -ArgumentList $options -WindowStyle Hidden -PassThru
}
$client = 'dedicated/client/FenerNobeti.exe'
$listen = 'listen/FenerNobeti.exe'
$join = '-lighthouseJoin 127.0.0.1 -lighthouseBot'
$players = @()
$players += Start-TestPlayer 'dedicated/server/FenerNobetiServer.exe' 'server' 48742 37 ''
$players += Start-TestPlayer $listen 'host' 48743 29 '-lighthouseHost -lighthouseBot'
Start-Sleep -Seconds 3
$players += Start-TestPlayer $client 'first' 48742 31 $join
Start-Sleep -Seconds 6
$players += Start-TestPlayer $client 'late' 48742 19 $join
$players += Start-TestPlayer $listen 'guest' 48743 35 $join
foreach ($player in $players) {
    if (!$player.WaitForExit(60000) -or $player.ExitCode -ne 0) { throw "Player failed. Inspect $logs" }
}
function Assert-Log($name, $pattern) {
    if (!(Select-String -LiteralPath "$logs/$name.log" -Pattern $pattern -Quiet)) {
        throw "Missing '$pattern' in $logs/$name.log"
    }
}
foreach ($name in 'server','host') {
    Assert-Log $name 'joined slot 2'
    Assert-Log $name 'rejected an invalid movement request'
}
foreach ($name in 'first','late','guest') {
    Assert-Log $name 'players 2'
    Assert-Log $name 'rejections [1-9]'
    Assert-Log $name 'enabled 150 ms'
}
Assert-Log 'server' 'left slot 2'
Assert-Log 'guest' 'Lighthouse session ended'
Write-Output "Network checks passed. See $logs"
