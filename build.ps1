param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe')
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'dedicated\build.ps1') -Unity $Unity
