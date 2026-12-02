@echo off
rem =====================================================================================
rem  Prepare le zip a joindre a une release GitHub (https://github.com/AviX3D/AviX/releases)
rem  1. Compile AviX\AviX.csproj en Release dans Visual Studio
rem  2. Double-clique sur ce fichier : il cree release\AviX_<version>.zip
rem =====================================================================================
setlocal
cd /d "%~dp0"
set "DLL=AviX\bin\Release\net48\AviX.dll"
if not exist "%DLL%" (
  echo ERREUR : %DLL% introuvable. Compile d'abord en Release dans Visual Studio.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$v = (Get-Item '%DLL%').VersionInfo.ProductVersion; if (-not $v) { $v = 'x' }; $v = ($v -split '\+')[0];" ^
  "$tmp = Join-Path $env:TEMP ('AviX_release_' + [guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null;" ^
  "Copy-Item '%DLL%' $tmp; Copy-Item 'Installer dans SimHub.bat','Mettre a jour les profils SimHub.bat','GUIDE.md' $tmp;" ^
  "Copy-Item 'outils','donnees' $tmp -Recurse;" ^
  "New-Item -ItemType Directory 'release' -Force | Out-Null; $zip = Join-Path (Resolve-Path 'release') ('AviX_' + $v + '.zip');" ^
  "if (Test-Path $zip) { Remove-Item $zip }; Compress-Archive -Path (Join-Path $tmp '*') -DestinationPath $zip; Remove-Item $tmp -Recurse -Force;" ^
  "Write-Host ('Cree : ' + $zip)"
echo.
echo Joins ce zip a la release GitHub (tag v^<version^>), avec les nouveautes dans la description.
pause
