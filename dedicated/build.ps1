param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!(Test-Path -LiteralPath $Unity)) { throw "Set -Unity to your Unity.exe path." }
$log = Join-Path $PSScriptRoot 'build.log'
$arguments = "-batchmode -nographics -quit -projectPath `"$root`" -executeMethod LighthouseBuilds.Dedicated -logFile `"$log`""
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Unity build failed. See $log" }
Write-Output "Build ready in $root\Builds\dedicated"
