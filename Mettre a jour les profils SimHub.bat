@echo off
setlocal
title Mettre a jour les profils SimHub (noms AVIX)
set "BATFILE=%~f0"
echo ==========================================================
echo   Noms des proprietes AVIX dans tes profils SimHub
echo   (dashboards, profils LED, liaisons de boutons)
echo ==========================================================
echo A utiliser seulement si les anciens noms (AvixButtonBoxPlugin.xxx)
echo ne marchent pas avec AviX, ou pour passer aux nouveaux noms.
echo Chaque fichier modifie est d'abord copie dans SimHub\AVIX_sauvegarde_profils\
echo.

net session >nul 2>&1
if errorlevel 1 (
  echo Il faut les droits administrateur. Une fenetre Windows va te les demander...
  powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath $env:ComSpec -ArgumentList ('/k \"' + $env:BATFILE + '\"') -Verb RunAs"
  echo L'operation continue dans la nouvelle fenetre. Tu peux fermer celle-ci.
  pause
  exit /b
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0outils\MettreAJourProfils.ps1"
echo.
pause
