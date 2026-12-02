@echo off
setlocal EnableDelayedExpansion
title Installer AviX dans SimHub
set "BATFILE=%~f0"
set "BINDIR=%~dp0AviX\bin"
set "DST=C:\Program Files (x86)\SimHub"
if not "%SIMHUB_INSTALL_PATH%"=="" set "DST=%SIMHUB_INSTALL_PATH%"
if "%DST:~-1%"=="\" set "DST=%DST:~0,-1%"
rem Anciens plugins separes remplaces par la suite (noms d'assembly verifies dans leurs .csproj)
rem   AvixLmuDashSwitcher = AVIX LMU Dash Switcher v1.4.0 (src\Plugin\AvixLmuDashSwitcher.csproj)
set "ANCIENS=Avix.ButtonBox AvixBrakeCoach AvixTrackMap AvixLmuDashSwitcher Avix.Suite"
rem Donnees du module LMU Dash Switcher (polices + dashboards a installer), copiees dans SimHub\AvixLmuDash
set "DONNEES=%~dp0donnees\AvixLmuDash"

echo ==========================================
echo   Installation du plugin AviX
echo   (Button Box, Brake Coach, Track Map,
echo    Wind, LED Dash, LMU Dash Switcher)
echo ==========================================
echo.

rem ---------- droits administrateur (Program Files est protege)
net session >nul 2>&1
if errorlevel 1 (
  echo Il faut les droits administrateur. Une fenetre Windows va te les demander...
  powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath $env:ComSpec -ArgumentList ('/k \"' + $env:BATFILE + '\"') -Verb RunAs"
  if errorlevel 1 (
    echo.
    echo Impossible d'obtenir les droits.
    echo Fais : clic droit sur ce fichier ^> Executer en tant qu'administrateur
  ) else (
    echo L'installation continue dans la nouvelle fenetre. Tu peux fermer celle-ci.
  )
  echo.
  pause
  exit /b
)

rem ---------- la DLL existe ? (on prend la plus recente : Debug ou Release)
set "SRC="
for /f "usebackq delims=" %%F in (`powershell -NoProfile -Command "if (Test-Path $env:BINDIR) { Get-ChildItem -Path $env:BINDIR -Recurse -Filter AviX.dll | Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName }"`) do set "SRC=%%F"
rem version telechargee depuis GitHub : AviX.dll pose a cote de ce fichier
if not defined SRC if exist "%~dp0AviX.dll" set "SRC=%~dp0AviX.dll"
if not defined SRC (
  echo ERREUR : AviX.dll introuvable dans
  echo   "%BINDIR%"
  echo Compile le projet AviX\AviX.csproj dans Visual Studio d'abord ^(Generer ^> Generer la solution^),
  echo ou telecharge AviX.zip sur https://github.com/AviX3D/AviX/releases/latest
  goto fin
)
for %%F in ("%SRC%") do echo DLL a installer : %%~fF  ^(du %%~tF^)
echo.

rem ---------- dossier de SimHub
if not exist "%DST%\SimHubWPF.exe" (
  echo SimHub n'est pas dans "%DST%"
  set /p "DST=Colle le dossier d'installation de SimHub puis Entree : "
)
if "%DST:~-1%"=="\" set "DST=%DST:~0,-1%"
if not exist "%DST%\SimHubWPF.exe" (
  echo ERREUR : SimHubWPF.exe introuvable dans "%DST%"
  goto fin
)

rem ---------- SimHub doit etre ferme
:attente
tasklist /FI "IMAGENAME eq SimHubWPF.exe" 2>nul | find /I "SimHubWPF.exe" >nul
if not errorlevel 1 (
  echo SimHub est ouvert : ferme-le completement ^(aussi l'icone pres de l'horloge^), puis appuie sur une touche.
  pause >nul
  goto attente
)

rem ---------- anciens plugins : a ranger pour eviter les doublons (proprietes en double, port USB ouvert deux fois)
set "TROUVES="
for %%A in (%ANCIENS%) do if exist "%DST%\%%A.dll" set "TROUVES=!TROUVES! %%A.dll"
if defined TROUVES (
  echo Anciens plugins AVIX trouves dans SimHub :!TROUVES!
  echo AviX les remplace. S'ils restent, les modules concernes de la suite se mettent en pause.
  echo Ils vont etre DEPLACES ^(pas supprimes^) dans :
  echo   "%DST%\AVIX_anciens_plugins\"   ^(extension .bak, SimHub ne les charge plus^)
  echo Tes reglages ne sont pas perdus : la suite les reprend au premier lancement.
  echo.
  choice /C ON /N /M "Ranger ces anciens plugins maintenant ? [O = oui / N = non] "
  if errorlevel 2 (
    echo.
    echo Anciens plugins laisses en place : les modules concernes resteront en pause dans AviX.
  ) else (
    if not exist "%DST%\AVIX_anciens_plugins" mkdir "%DST%\AVIX_anciens_plugins"
    for %%A in (%ANCIENS%) do (
      if exist "%DST%\%%A.dll" (
        move /Y "%DST%\%%A.dll" "%DST%\AVIX_anciens_plugins\%%A.dll.bak" >nul
        if errorlevel 1 ( echo ERREUR : impossible de deplacer %%A.dll ) else ( echo   %%A.dll range. )
        if exist "%DST%\%%A.pdb" move /Y "%DST%\%%A.pdb" "%DST%\AVIX_anciens_plugins\%%A.pdb.bak" >nul
      )
    )
  )
  echo.
)

rem ---------- copie
copy /Y "%SRC%" "%DST%\AviX.dll" >nul
if errorlevel 1 (
  echo.
  echo ERREUR : la copie a echoue vers "%DST%"
  goto fin
)
echo OK : AviX installe dans %DST%
for %%F in ("%DST%\AviX.dll") do echo     AviX.dll du %%~tF
echo.

rem ---------- LMU Dash Switcher : dossier SimHub\AvixLmuDash (polices + dashboards), comme le faisait AvixInstaller.exe
rem   Les polices sont ensuite copiees dans SimHub\DashFonts et installees dans Windows (pour ton compte, sans admin)
rem   par le module lui-meme au demarrage de SimHub (reglage "installer automatiquement ce qui manque", actif par defaut).
if exist "%DONNEES%" (
  xcopy "%DONNEES%" "%DST%\AvixLmuDash\" /E /I /Y /Q >nul
  if errorlevel 1 ( echo ATTENTION : copie de AvixLmuDash incomplete ) else ( echo OK : polices et dashboards du LMU Dash Switcher copies dans "%DST%\AvixLmuDash" )
  echo     Ils seront installes au demarrage de SimHub ^(redemarre SimHub une fois pour voir toutes les polices^).
  echo.
)
rem ---------- Lap Timer : dossier SimHub\AvixLapTimer (dashboards + polices du Lap Timer), installes par le module au demarrage
if exist "%~dp0donnees\AvixLapTimer" (
  xcopy "%~dp0donnees\AvixLapTimer" "%DST%\AvixLapTimer\" /E /I /Y /Q >nul
  if errorlevel 1 ( echo ATTENTION : copie de AvixLapTimer incomplete ) else ( echo OK : dashboards du Lap Timer copies dans "%DST%\AvixLapTimer" )
  echo.
)
echo Au lancement, SimHub va proposer d'activer le plugin "AviX" : accepte.
echo Lancement de SimHub...
start "" "%DST%\SimHubWPF.exe"

:fin
echo.
pause
