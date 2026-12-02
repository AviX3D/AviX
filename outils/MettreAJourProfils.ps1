# Mise a jour des noms de proprietes AVIX dans les fichiers SimHub (dashboards, profils LED, liaisons de boutons).
# Lance par "Mettre a jour les profils SimHub.bat". Texte en ASCII expres (PowerShell 5.1).
param(
    [string]$SimHub = "C:\Program Files (x86)\SimHub"
)
$ErrorActionPreference = "Stop"
Add-Type -Path (Join-Path $PSScriptRoot "AvixProfileUpdater.cs")

if ($env:SIMHUB_INSTALL_PATH -and -not $PSBoundParameters.ContainsKey('SimHub')) { $SimHub = $env:SIMHUB_INSTALL_PATH }
$SimHub = $SimHub.TrimEnd('\')
if (-not (Test-Path (Join-Path $SimHub "SimHubWPF.exe"))) {
    Write-Host "SimHub n'est pas dans $SimHub"
    $SimHub = (Read-Host "Colle le dossier d'installation de SimHub puis Entree").Trim('"').TrimEnd('\')
    if (-not (Test-Path (Join-Path $SimHub "SimHubWPF.exe"))) { Write-Host "ERREUR : SimHubWPF.exe introuvable."; exit 1 }
}

while (Get-Process -Name SimHubWPF -ErrorAction SilentlyContinue) {
    Write-Host "SimHub est ouvert : ferme-le completement (aussi l'icone pres de l'horloge), puis appuie sur Entree."
    [void](Read-Host)
}

Write-Host ""
Write-Host "1 = anciens noms -> nouveaux noms   (AvixButtonBoxPlugin.B01_Couleur -> AviX.ButtonBox.B01_Couleur)"
Write-Host "2 = nouveaux noms -> anciens noms   (retour en arriere)"
$choix = Read-Host "Ton choix (1 ou 2)"
$toNew = ($choix -ne "2")

Write-Host "Recherche dans $SimHub ..."
$found = [AvixProfileUpdater]::FindFiles($SimHub, $toNew)
if ($found.Count -eq 0) { Write-Host "Aucun fichier a modifier. Rien a faire."; exit 0 }
foreach ($kv in $found) { Write-Host ("  {0,4} remplacement(s)  {1}" -f $kv.Value, $kv.Key.Substring($SimHub.Length)) }
Write-Host ""
$ok = Read-Host ("Modifier ces " + $found.Count + " fichier(s) ? Une copie de chaque fichier est gardee avant. (O/N)")
if ($ok -notmatch '^[oOyY]') { Write-Host "Annule, aucun fichier modifie."; exit 0 }

$backup = Join-Path $SimHub ("AVIX_sauvegarde_profils\" + (Get-Date -Format "yyyy-MM-dd_HH-mm-ss"))
$total = 0
foreach ($kv in $found) { $total += [AvixProfileUpdater]::UpdateFile($kv.Key, $toNew, $SimHub, $backup) }
Write-Host ""
Write-Host ("OK : " + $total + " nom(s) remplace(s) dans " + $found.Count + " fichier(s).")
Write-Host ("Copies des fichiers d'origine : " + $backup)
if ($toNew) { Write-Host "Dans SimHub > AviX > General, tu peux maintenant choisir 'Nouveaux noms seulement'." }
