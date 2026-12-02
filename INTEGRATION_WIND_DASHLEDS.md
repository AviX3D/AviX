# Integration des modules AVIX Wind et AVIX LED Dash

Fichiers livres (rien d'autre n'a ete modifie) :

```
AviX/Modules/Wind/Core/        WindModels.cs  WindEngine.cs  WindProtocol.cs         logique pure (testee)
AviX/Modules/Wind/Plugin/      AvixWind.cs  WindLink.cs  WindAdapter.cs  WindSettingsView.cs  ModuleKit.cs
AviX/Modules/DashLeds/Core/    Layout.cs  Effects.cs                                  logique pure (testee)
AviX/Modules/DashLeds/Plugin/  AvixDashLeds.cs  DashAdapter.cs  DashLedsSettingsView.cs  LedHelp.cs
AvixSuite.Tests.Modules2/           Modules2.Tests.csproj  Program.cs  preview.py  apercu_leds.png
firmware/AVIX_Wind/                 AVIX_Wind.ino  wind_core.h  test/test_core.cpp  compile_check.sh
```

## 1. Ce que l'integrateur doit ajouter

**AviX.CreateModules()** (apres TrackMap, avant le placeholder) :

```csharp
new Avix.Wind.AvixWind(),
new Avix.DashLeds.AvixDashLeds(),
```

**AviX.csproj** : rien (le SDK compile tous les `.cs`). `System.Management` et `System.IO.Ports` sont deja disponibles.
**_verify/AvixSuite.Verify.csproj** : rien (glob `**/*.cs`).

**verify.sh** : ajouter avant l'etape 6 :

```bash
echo "=== 5b. Modules AVIX Wind + LED Dash (logique pure) + firmware AVIX_Wind ==="
dotnet restore AvixSuite.Tests.Modules2/Modules2.Tests.csproj --source "$EMPTY" -v q -p:UseSdkNewtonsoft=true
dotnet build AvixSuite.Tests.Modules2/Modules2.Tests.csproj --no-restore -nologo -v q -p:UseSdkNewtonsoft=true -o "$HERE/_build/tests-modules2"
dotnet "$HERE/_build/tests-modules2/Modules2.Tests.dll"          # code retour 1 si un test echoue (set -e)
dotnet "$HERE/_build/tests-modules2/Modules2.Tests.dll" --preview "$HERE/_build/preview.json" && python3 -I AvixSuite.Tests.Modules2/preview.py "$HERE/_build/preview.json" AvixSuite.Tests.Modules2/apercu_leds.png
if command -v avr-g++ >/dev/null; then ./firmware/AVIX_Wind/compile_check.sh | tail -n 1; else g++ -std=c++11 -Wall -Wextra -Ifirmware/AVIX_Wind firmware/AVIX_Wind/test/test_core.cpp -o "$HERE/_build/wind_fw_test" && "$HERE/_build/wind_fw_test"; fi
```

**Points a savoir pour l'hote**
- Les deux modules ont `LegacyType == null` et `LegacyAssemblyName == null` (produits nouveaux, pas d'ancien plugin) : verifie que `PropertyRegistry` / `ApplyFirstRunDefaults` / `DetectLegacyPlugin` gerent bien null (c'est le cas dans le code actuel : meme convention que le placeholder LMU). Seuls les noms `AviX.Wind.*` et `AviX.DashLeds.*` existent.
- Etat par defaut au premier lancement : desactives (seule la Button Box est activee d'office). C'est voulu (pas de port ni de thread pour un produit absent).
- `AvixDashLeds` declare 64 proprietes `LedNNColor` en une fois (le nombre de LED peut changer sans redemarrer SimHub ; au-dela du preset la valeur est `#000000`).
- Port COM : le module Wind reserve son port dans `PortRegistry` sous le nom `"Wind"` ; il saute tout port deja reserve par `Button Box` ou `Track Map`. La sonde envoie `?` : la Button Box repond `AVIXBB...` -> port referme, pas de conflit. Le texte « deja utilise par le module X » est repris dans l'etat de l'onglet.
- Les vues utilisent `Modules/Wind/Plugin/ModuleKit.cs` (classe `Kit`, namespace `Avix.Modules2`) : couleurs #C1C107 / #0A0A0A, polices Orbitron / Rajdhani / DM Sans avec repli Segoe UI. Pas de `Host/Theme*.cs` au moment de l'ecriture : pour utiliser le theme commun, ne modifier que `Kit` (toutes les vues passent par lui).
- Stubs : AUCUN stub modifie. Les membres de `GameData` absents des stubs (Rpms, Flag_*, AccelerationSway...) sont lus par reflexion dans `WindAdapter` / `DashAdapter`.

## 2. AVIX Wind (v2 : comportement de SimHub ShakeIt Wind)

La v1 (courbe gamma, kick-start, rampe firmware) a ete remplacee a la demande du client : « ca marche moyen » ; il utilise deja ShakeIt Wind avec un profil « AviX Wind ». Detail des reglages et correspondance : `GUIDE.md` section 7b. Semantique : reconstituee d'apres la capture du profil du client (la page ShakeIt Wind n'existe pas dans le wiki SimHub public) ; confirmes par les sources : ventilos PWM 25 kHz sur les broches 9 / 10 d'un Nano / Uno (wiki « Arduino Shake It » et « Migrate SRS Intellibox »), `EngineIgnitionOn` / `EngineStarted` (MQTT Publisher, Car.cs).

### Protocole serie v2 (115200 bauds, lignes `\n`)
| PC -> carte | Reponse | Role |
|---|---|---|
| `?` | `AVIXWIND,2` | detection (le Nano redemarre a l'ouverture : le plugin redemande `?` pendant 4 s) |
| `W,<g 0-255>,<c 0-255>,<d 0-255>[*HH]` | aucune | consigne appliquee telle quelle ; `*HH` = XOR hexa des caracteres avant `*` (le plugin l'ajoute toujours ; `W,0,0,0*4B`) |
| `S` | `S,<g>,<c>,<d>,<ageMs>` | diagnostic |
Plus de commande `C` (config), plus de rampe, de plancher ni de kick-start. Silence > 2 s -> 0 immediat. Firmware v1 detecte -> refuse (« reflasher »).
Sorties : G = D9, D = D10 (Timer1, 25 kHz) ; C = D3 (Timer2, TOP 79, prescaler 8) sur Nano / Uno, D5 (Timer3) sur Pro Micro. Duty 0 = broche a 0 V.

### Mode « Firmware SimHub standard »
Aucun port ouvert ; le module publie `AviX.Wind.Gauche` / `Centre` / `Droite` (0-100). Le plus simple reste ShakeIt Wind natif sur un Arduino flashe avec le firmware SimHub standard (https://github.com/zegreatclan/SimHub/wiki/Arduino-Shake-It#pwm-fans). **[A VERIFIER]** : qu'un effet ShakeIt accepte une propriete arbitraire comme entree.

## 3. AVIX LED Dash : brancher les couleurs dans SimHub

Sortie du module : `AviX.DashLeds.Led01Color` ... `Led64Color` (`#RRGGBB`, index = ordre de cablage physique, 1 = premiere LED de la chaine), `Phase` (0 eteint, 1 repos, 2 demarrage, 3 course, 4 limiteur), `PhaseName`, `ShiftPercent` (0-100), `LedCount`, `Actif`. Actions : `ToggleLeds`, `PlayStartup` (test de l'animation).

**Reglage cote SimHub (commun)** : l'appareil LED du dash (« I2C screen » du VoCore, ou ton Arduino SimHub) doit avoir le **meme nombre de LED** que le preset choisi dans l'onglet LED Dash. Ouvre son onglet **LEDs** (editeur de profil LED).

### Methode retenue (A) : une couleur liee par LED  [A VERIFIER dans ton SimHub]
Pour chaque LED physique n : un effet de **couleur fixe d'une LED** (position de depart n, nombre de LED 1) dont la **couleur est liee a une formule** :
- JavaScript (case « utiliser javascript ») : `return $prop('AviX.DashLeds.Led01Color');`
- NCalc : `[AviX.DashLeds.Led01Color]`
L'onglet LED Dash affiche la liste prete a copier. **Meme type d'effet que tes scripts JavaScript actuels** (comete, sequence de demarrage) : si ton effet script calcule deja une couleur par LED, remplace simplement son contenu par la formule ci-dessus.
Pourquoi cette methode : elle est la seule qui reproduit exactement l'affichage de l'apercu (priorites, clignotements, animation).
Ce qui est **confirme par les sources** : le moteur de formules JavaScript existe dans l'editeur de LED (« Binding editor (found in DashStudio, leds, custom protocol ...) », `$prop('...')`, `return`) -> https://github.com/SHWotever/SimHub/wiki/Javascript-Formula-Engine ; l'editeur de LED (effets, groupes, position de depart, nombre de LED, donnees de test) -> https://github.com/SHWotever/SimHub/wiki/LED-Editor-guide.
Ce qui n'est **pas confirme** : qu'un champ **couleur** accepte une formule dans ta version, et le format de couleur attendu (`#RRGGBB` ici ; si SimHub veut `#AARRGGBB`, il faudra preceder de `FF`, a ajuster dans `Rgb.ToHex()` de `DashLeds/Core/Layout.cs`). Pas de test possible hors Windows.

### Repli documente (B) : par phases, sans couleur par LED
Uniquement avec des fonctions confirmees du guide de l'editeur (groupes conditionnels, effets a valeur) ; moins fidele (pas de comete ni de damier) :
| Groupe (condition « quand la formule est vraie ») | Effet |
|---|---|
| `[AviX.DashLeds.Phase] = 3` | sur les LED du haut : degrade / compte-tours, valeur `[AviX.DashLeds.ShiftPercent]`, minimum 75, maximum 100 |
| `[AviX.DashLeds.Phase] = 4` | LED du haut : couleur fixe orange, clignotement |
| `[DataCorePlugin.GameData.NewData.Flag_Yellow] = 1` | LED des cotes : jaune |
| `[DataCorePlugin.GameData.NewData.Flag_Blue] = 1` | LED des cotes : bleu |
(noms de proprietes de drapeaux : https://github.com/SHWotever/SimHub-MQTT-Publisher/blob/master/Payload/FlagInformation.cs.)

### Fichier de profil LED a importer
**Non fourni** : le format de fichier des profils LED SimHub n'est decrit dans aucune source trouvee (le guide de l'editeur n'en parle pas) ; inventer un format risquerait de corrompre ses profils. A faire une fois dans SimHub : creer le profil (methode A), puis l'exporter depuis l'editeur pour le distribuer.

### Sources des donnees de jeu (lues par `DashAdapter`, par reflexion)
Confirmes (catalogue de proprietes https://github.com/Pitrig/pitrig/blob/HEAD/simhub/plugin/Pitrig.SimHub/TelemetryCatalog.g.cs) : `Rpms`, `MaxRpm`, `Gear`, `PitLimiterOn`, `FuelPercent`, `SessionTimeLeft`, `DataCorePlugin.Computed.Fuel_RemainingLaps`, `Flag_Name`, `AccelerationSway`. Confirmes (MQTT Publisher) : `Flag_Yellow/Blue/Green/Checkered/White/Black/Orange`. **Non confirmes** : `Flag_Red` (le rouge est aussi detecte via `Flag_Name` contenant « red »), `CarSettings_RPMRedLimit` (ligne rouge ; sinon `MaxRpm`), `OrientationYawVelocity` (lacet du module Wind ; sinon G lateral seul), unite et signe de `AccelerationSway` (reglages « unite » et « inverser »).

## 4. Preset et limites
- Presets verifies par le client : Bandeau 32 (8+16+8), Sticks 5" (4+6+4), Sticks 2x6 haut (4+12+4). Dash 4", 4.3", 6.8", 7.8", 10" : valeurs de depart **a verifier** (marquees dans la liste) ; un preset « Personnalise » editable (troncons gauche / haut / droite, ordre de cablage, inverse) reprend le dernier preset choisi.
- Securite photosensibilite : tous les clignotements sont plafonnes a 3 Hz (reglages bornes, test sur 10 s) ; l'animation de demarrage dure au moins 3 s (2 flashs sur 25 % de sa duree = 2,7 Hz).
- Non teste dans un vrai SimHub : serie reelle (Nano / Pro Micro), noms de membres `GameData` lus par reflexion, liaison des couleurs LED, rendu WPF.
