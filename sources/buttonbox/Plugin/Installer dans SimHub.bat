@echo off
setlocal
title Installer le plugin AVIX Button Box
set "BATFILE=%~f0"
set "SRC=%~dp0bin\Debug\net48\Avix.ButtonBox.dll"
set "DST=C:\Program Files (x86)\SimHub"

echo ==========================================
echo   Installation du plugin AVIX Button Box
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

rem ---------- la DLL existe ?
if not exist "%SRC%" (
  echo ERREUR : DLL introuvable :
  echo   "%SRC%"
  echo Compile le projet dans Visual Studio d'abord ^(Generer ^> Generer la solution^).
  goto fin
)

rem ---------- dossier de SimHub
if not exist "%DST%\SimHubWPF.exe" (
  echo SimHub n'est pas dans "%DST%"
  set /p "DST=Colle le dossier d'installation de SimHub puis Entree : "
)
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

rem ---------- copie
copy /Y "%SRC%" "%DST%\" 
if errorlevel 1 (
  echo.
  echo ERREUR : la copie a echoue vers "%DST%"
  goto fin
)
echo.
echo OK : plugin installe dans %DST%
for %%F in ("%DST%\Avix.ButtonBox.dll") do echo     Avix.ButtonBox.dll du %%~tF
echo.
echo Lancement de SimHub...
start "" "%DST%\SimHubWPF.exe"

:fin
echo.
pause
