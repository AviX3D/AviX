# AviX — plugin SimHub d'AVIX 3D

Un seul plugin [SimHub](https://www.simhubdash.com/) pour tous les produits [AVIX 3D](https://avix3d.com) :

| Onglet | Produit |
|---|---|
| Button Box | boîtier de boutons RGB (couleurs, bascules, profils) |
| Brake Coach | barre LED qui montre où et comment freiner |
| Track Map | écran LED 64×64 : circuit, voitures, drapeaux, position |
| Wind | 2 ventilateurs PC pilotés par un Arduino (comme ShakeIt Wind) |
| LED Dash | shift-lights et alertes pour les dashboards à LED |
| LMU Dash Switcher | le bon dashboard pour chaque voiture de Le Mans Ultimate |
| LightBox | matrice LED : rapport, shift lights, drapeaux, spotter, pit limiter (firmware SimHub d'origine ou firmware AviX) |
| Lap Timer | écran VoCore 4" : ses dashboards s'installent tout seuls dans SimHub |
| Drink | box AVIX Drink : boire en roulant avec un bouton du volant (remplace l'appli Windows) |

## Installer

1. Télécharge `AviX_<version>.zip` dans la [dernière release](https://github.com/AviX3D/AviX/releases/latest) et dézippe-le.
2. Ferme SimHub, puis double-clique sur `Installer dans SimHub.bat`.
3. Relance SimHub et accepte d'activer le plugin **AviX**.

Les mises à jour s'affichent directement dans l'onglet **Général** du plugin.

Guide complet (installation, reprise des anciens plugins, réglages de chaque produit) : [GUIDE.md](GUIDE.md).

## Compiler

Visual Studio 2022 (.NET Desktop), ouvrir `AviX/AviX.csproj`, Générer. .NET Framework 4.8, WPF construit en code.
Les DLL de SimHub ne sont pas dans ce dépôt : elles sont lues dans le dossier d'installation de SimHub.

Firmwares : `firmware/` (Arduino Wind, LightBox, Drink ; celui de la Drink est embarqué dans la DLL et s'installe depuis l'onglet Drink). Vérification sous Linux sans SimHub : `verify.sh` (stubs).

© AVIX 3D
