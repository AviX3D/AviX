# AviX : guide

AviX remplace les plugins séparés **AVIX Button Box**, **AVIX Brake Coach**, **AVIX Track Map** et **AVIX LMU Dash Switcher** par **un seul plugin**, et ajoute deux produits nouveaux, **Wind** et **LED Dash** :

- un seul fichier : `AviX.dll` ;
- une seule entrée dans le menu de gauche de SimHub : **AviX** (icône AVIX) ;
- un onglet par produit : **Général**, **Button Box**, **Brake Coach**, **Track Map**, **Wind**, **LED Dash**, **LMU Dash Switcher**, **LightBox**, **Lap Timer**.

Toutes les pages ont le même habillage, au style du site avix3d.com (logo AVIX, jaune `#C1C107`, polices Orbitron / Rajdhani / DM Sans) : voir la section 10 et les maquettes dans `apercu/`. Les réglages et les actions de chaque produit sont les mêmes qu'avant.

> **Maquettes, pas captures** : les images de `apercu/*.png` sont des maquettes HTML qui reprennent les couleurs, polices et dispositions du code WPF (WPF ne tourne pas sous Linux). Le rendu réel dans SimHub n'a pas encore été vu.

---

## 0. Télécharger la version prête à installer (GitHub)

Le plugin est publié sur **https://github.com/AviX3D/AviX**. Chaque version est dans **Releases** :

1. Télécharge `AviX_<version>.zip` dans la dernière release et dézippe-le.
2. **Ferme SimHub**, puis double-clique sur **`Installer dans SimHub.bat`** (il prend le `AviX.dll` posé à côté de lui, voir section 2).

**Mises à jour** : au démarrage de SimHub, AviX regarde sur GitHub s'il existe une version plus récente. Si oui, l'onglet **Général** affiche « Nouvelle version disponible », les nouveautés et un bouton **Télécharger la nouvelle version**. Rien n'est installé tout seul (le DLL est verrouillé tant que SimHub tourne) : télécharge, ferme SimHub, relance l'installateur. La vérification se coupe dans l'onglet Général (« Vérifier les mises à jour au démarrage de SimHub »). Propriétés : `AviX.MiseAJourDisponible`, `AviX.DerniereVersion`, `AviX.Version`.

**Ancien nom** : la première version s'appelait **AVIX Suite** (`Avix.Suite.dll`, propriétés `AvixSuitePlugin.*`). L'installateur range `Avix.Suite.dll` avec les autres anciens plugins, AviX reprend tout seul ses réglages (`AvixSuitePlugin.*.json` copiés en `AviX.*.json`), et `Mettre a jour les profils SimHub.bat` remplace `AvixSuitePlugin.` par `AviX.` dans tes dashboards et profils.

## Publier une nouvelle version (pour AVIX 3D)

1. Change `Version` dans `AviX/AviX.cs` (ex. `"0.2"`) et `<Version>` dans `AviX/AviX.csproj`.
2. Compile en **Release** dans Visual Studio (section 1).
3. Double-clique sur **`Preparer une release.bat`** : il crée `release\AviX_<version>.zip` (`AviX.dll` + les deux `.bat` + `outils\` + `donnees\` + `GUIDE.md`).
4. Sur GitHub : **Releases > Draft a new release**, tag `v0.2`, écris les nouveautés (elles s'affichent dans le plugin), joins le zip, puis **Publish release**.
5. Au prochain démarrage de SimHub, les plugins installés voient la nouvelle version.

---

## 1. Compiler (une seule fois, puis à chaque mise à jour)

1. Installe **Visual Studio 2022** avec la charge de travail « Développement .NET Desktop » (comme pour la Button Box).
2. **Ferme SimHub** (y compris l'icône près de l'horloge).
3. Ouvre `AviX\AviX.csproj`, puis clique sur **Générer > Générer la solution**.
4. Le fichier `AviX.dll` est créé dans `AviX\bin\Debug\net48\`. Il est aussi copié automatiquement dans `C:\Program Files (x86)\SimHub\`.
   - Si SimHub est installé ailleurs, crée la variable d'environnement `SIMHUB_INSTALL_PATH`. C'est la même méthode que pour la Button Box.
   - Si la copie échoue (SimHub encore ouvert, ou droits insuffisants), ce n'est pas grave : l'étape 2 ci-dessous s'en charge.
   - Si Visual Studio affiche **« ANCIEN PLUGIN PRÉSENT »**, c'est normal la première fois : lance l'installateur (étape 2).

## 2. Installer : `Installer dans SimHub.bat`

Double-clique sur **`Installer dans SimHub.bat`** (à la racine du dossier). Il fait tout dans l'ordre :

1. Il demande les droits administrateur, parce que `Program Files` est protégé.
2. Il prend le `AviX.dll` le plus récent (Debug ou Release).
3. Il trouve SimHub. S'il ne le trouve pas, il te demande le dossier.
4. Il attend que SimHub soit fermé.
5. Il cherche les **anciens plugins** (`Avix.ButtonBox.dll`, `AvixBrakeCoach.dll`, `AvixTrackMap.dll`, `AvixLmuDashSwitcher.dll`) et te demande confirmation (**O**/N) avant de les **ranger**. Les fichiers sont déplacés vers `SimHub\AVIX_anciens_plugins\` avec l'extension `.bak`. Ils ne sont pas supprimés.
6. Il copie `AviX.dll` dans SimHub.
7. Il copie le dossier `donnees\AvixLmuDash` (polices et dashboards du LMU Dash Switcher) dans `SimHub\AvixLmuDash`, comme le faisait `AvixInstaller.exe`. Au démarrage de SimHub, le module **LMU Dash Switcher** copie ces polices dans `SimHub\DashFonts`, les installe dans Windows **pour ton compte** (sans droits administrateur) et installe les dashboards `.simhubdash` dans `SimHub\DashTemplates` (réglage « installer automatiquement ce qui manque », actif par défaut, ou bouton « Installer polices + dashboards »). **Redémarre SimHub une fois** pour que toutes les polices s'affichent.
8. Il lance SimHub.

Différence avec `AvixInstaller.exe` du Dash Switcher : le `.bat` **ne ferme pas SimHub tout seul**, il attend que tu le fermes (étape 4).

Au démarrage, SimHub propose d'activer le nouveau plugin **AviX** : **accepte**.

## 3. Pourquoi retirer les anciens plugins ?

Si un ancien DLL reste à côté de la suite, on obtient :

- **les mêmes propriétés publiées deux fois** (`AvixButtonBoxPlugin.B01_Couleur` par l'ancien plugin et par la suite) ;
- **le port USB de la box ouvert deux fois** : l'un des deux plugins ne peut pas parler à la box.

La suite se protège toute seule. Si elle trouve un ancien DLL, le module concerné **se met en pause** : pas de propriété, pas de port, pas de thread. Une carte rouge **« Ancien plugin détecté »** apparaît alors dans l'onglet Général.

**Retirer à la main** (si tu n'utilises pas l'installateur) : SimHub fermé, déplace ces fichiers hors du dossier SimHub, ou renomme-les en `.bak` :

| Ancien plugin | Fichier dans le dossier SimHub |
|---|---|
| AVIX Button Box | `Avix.ButtonBox.dll` |
| AVIX Brake Coach | `AvixBrakeCoach.dll` |
| AVIX Track Map | `AvixTrackMap.dll` |
| AVIX LMU Dash Switcher | `AvixLmuDashSwitcher.dll` (garde le dossier `SimHub\AvixLmuDash` et le dashboard `DashTemplates\AVIX LMU Auto` : la suite s'en sert) |

**Revenir en arrière** : SimHub fermé, supprime `AviX.dll`, puis renomme les fichiers de `AVIX_anciens_plugins\` de `xxx.dll.bak` en `xxx.dll` et remets-les dans le dossier SimHub. Tes anciens réglages sont intacts : la suite ne les modifie jamais.

## 4. Activer les modules (onglet « Général »)

Chaque produit a une case **Activer**. Le changement s'applique **tout de suite** :

- **décochée** : le module ne fait rien. Le port USB est fermé, il n'y a ni thread ni calcul, et ses actions sont ignorées ;
- **cochée** : le module démarre et son onglet affiche sa page de réglages.

État par défaut au **premier lancement** :

- **Button Box** : activée ;
- **Brake Coach**, **Track Map** et **LMU Dash Switcher** : activés seulement si leurs anciens réglages existent sur le PC (tu les utilisais déjà). Sinon, ils sont désactivés : active-les si tu as le produit ;
- **Wind** et **LED Dash** (produits nouveaux) : désactivés.

Même règle quand une **mise à jour** de la suite ajoute un module : s'il n'a pas encore de choix enregistré, il est activé seulement si son ancien fichier de réglages existe. Les choix déjà faits ne sont jamais modifiés.

À côté de chaque module, un état s'affiche : *En marche*, *Désactivé*, *En pause : ancien plugin encore installé*, ou *Erreur : …*. Si un module plante, l'erreur est notée dans le journal de SimHub et les autres modules continuent.

> Si tu actives un module pendant que SimHub tourne et que ses propriétés n'apparaissent pas dans SimHub, redémarre SimHub. On n'a pas pu vérifier ce cas dans un vrai SimHub.

## 5. Ce qui est repris automatiquement (tes anciens réglages)

Au premier lancement, chaque module cherche le fichier de réglages de son ancien plugin et le recopie dans la suite. **Les anciens fichiers ne sont ni modifiés ni supprimés.**

| Produit | Ancien fichier (repris) | Nouveau fichier de la suite |
|---|---|---|
| Button Box : noms, fonctions, couleurs, animations, état des bascules, port COM, seuil d'essence | `PluginsData\Common\AvixButtonBoxPlugin.Reglages.json` | `PluginsData\Common\AviX.ButtonBox_Reglages.json` |
| Brake Coach : seuils, tolérance, couleurs, activé/désactivé | `PluginsData\Common\AvixBrakeCoach.AvixBrakeCoachSettings.json` | `PluginsData\Common\AviX.BrakeCoach_AvixBrakeCoachSettings.json` |
| Track Map : connexion (Wi-Fi/IP/COM), couleurs, rival, table des classes, luminosité | `PluginsData\Common\AvixTrackMap.AvixTrackMapSettings.json` | `PluginsData\Common\AviX.TrackMap_AvixTrackMapSettings.json` |
| LMU Dash Switcher : règles voiture → dashboard, dash de secours, écrans pilotés, format d'écran, dashboard unique, polices | `PluginsData\Common\AvixLmuDashPlugin.AvixLmuDashSettings.json` | `PluginsData\Common\AviX.LmuDashSwitcher_AvixLmuDashSettings.json` |
| Wind, LED Dash (nouveaux) | aucun | `PluginsData\Common\AviX.Wind_….json`, `AviX.DashLeds_….json` |
| Réglages de la suite (modules activés, noms, journal de reprise) | aucun | `PluginsData\Common\AviX.General.json` |

**Rien à reprendre** pour les données suivantes : la suite utilise **les mêmes dossiers** qu'avant.

- Références du Brake Coach : `SimHub\PluginsData\AvixBrakeCoach\`
- Tracés appris par le Track Map : `SimHub\PluginsData\AvixTrackMap\`
- LMU Dash Switcher : polices et dashboards livrés `SimHub\AvixLmuDash\`, dashboard unique `SimHub\DashTemplates\AVIX LMU Auto\` (il n'est pas reconstruit si rien n'a changé), assignations « par voiture » des écrans (dans SimHub)

Dans l'onglet Général, la carte **« Anciens réglages »** :

- liste ce qui a été repris (date et fichier) ;
- propose le bouton **« Reprendre à nouveau les anciens réglages »**, qui recopie l'ancien fichier par-dessus les réglages actuels des modules en marche, après confirmation ;
- propose le bouton **« Ouvrir le dossier des réglages »**.

> Point à vérifier chez toi : l'emplacement `PluginsData\Common\<Classe>.<clé>.json` vient de fichiers SimHub réels observés chez d'autres plugins, mais il n'est pas documenté officiellement. La suite cherche d'abord ce nom exact, puis tout fichier `.json` du dossier qui contient le nom de l'ancienne classe et la clé. Si la carte affiche « Aucun ancien réglage repris » alors que tu avais des réglages, ouvre le dossier et note le nom du fichier.

Le fichier `Boutton_box_led_corrige.json` (configuration du firmware de la box) ne contient **aucun nom de propriété** : il ne change pas.

## 6. Noms des propriétés et des actions (dashboards, profils LED, boutons)

### Ce qui est prévu

Tes dashboards, profils LED et liaisons de boutons utilisent les **anciens noms**, par exemple `[AvixButtonBoxPlugin.B01_Couleur]` ou l'action `AvixButtonBoxPlugin.Bascule01`.

Par défaut, la suite publie **les deux noms** :

- les **anciens noms**, à l'identique, pour que rien ne casse ;
- les **nouveaux noms**, en `AviX.<Produit>.<nom>`.

Les deux noms donnent toujours la même valeur et déclenchent la même action.

Tu peux changer ce comportement dans l'onglet Général, carte **« Noms des propriétés SimHub »** (redémarre SimHub ensuite) :

- **Les deux** (conseillé) ;
- **Anciens noms seulement** ;
- **Nouveaux noms seulement** : à choisir seulement après avoir mis tes profils à jour.

La carte affiche aussi le résultat, par exemple « Publié : 122 ancien(s) nom(s), 122 nouveau(x) nom(s) ».

> **Pourquoi « les deux » par défaut ?** Dans SimHub, le début d'un nom de propriété est le **nom de la classe** qui la déclare. Le plugin Truck Simulator le montre (propriété `TruckSimulatorPlugin.Engine.Starting`), et ta Button Box aussi (`AvixButtonBoxPlugin.…`). La suite garde donc les anciens noms en déclarant les propriétés avec les anciens noms de classe. Il n'est pas confirmé que SimHub accepte ces anciens noms quand ils viennent d'un autre plugin (la suite). Si SimHub en refuse un, la suite publie automatiquement le nouveau nom à la place, et la carte l'affiche en orange (« ancien(s) nom(s) refusé(s) »). Dans ce cas, utilise le script ci-dessous.

### Table de correspondance complète

`xx` = numéro du bouton (`01` à `16`) ou de la LED (`01` à `10`).

| Ancien nom | Nouveau nom | Valeur |
|---|---|---|
| `AvixButtonBoxPlugin.Bxx_Couleur` | `AviX.ButtonBox.Bxx_Couleur` | couleur `#AARRGGBB` |
| `AvixButtonBoxPlugin.Bxx_Actif` | `AviX.ButtonBox.Bxx_Actif` | vrai / faux |
| `AvixButtonBoxPlugin.Bxx_Nom` | `AviX.ButtonBox.Bxx_Nom` | nom du bouton |
| `AvixButtonBoxPlugin.Bxx_Bascule` | `AviX.ButtonBox.Bxx_Bascule` | état de la bascule |
| `AvixButtonBoxPlugin.EnJeu` | `AviX.ButtonBox.EnJeu` | un jeu tourne |
| `AvixButtonBoxPlugin.Connecte` | `AviX.ButtonBox.Connecte` | box connectée |
| `AvixButtonBoxPlugin.Port` | `AviX.ButtonBox.Port` | port COM utilisé |
| action `AvixButtonBoxPlugin.Bascule01` … `Bascule16` | action `AviX.ButtonBox.Bascule01` … `Bascule16` | bascule on/off |
| action `AvixButtonBoxPlugin.ToutesBasculesOff` | action `AviX.ButtonBox.ToutesBasculesOff` | tout à zéro |
| action `AvixButtonBoxPlugin.Reconnecter` | action `AviX.ButtonBox.Reconnecter` | relance la recherche de la box |
| `AvixLmuDashPlugin.CarId`, `Team`, `CarClass`, `VehicleModel`, `VehicleFile`, `Dashboard`, `Status`, `MasterSlot` | `AviX.LmuDashSwitcher.` + même nom | identiques (`MasterSlot` est lu par le dashboard « AVIX LMU Auto ») |
| action `AvixLmuDashPlugin.ReapplyDashboard` | action `AviX.LmuDashSwitcher.ReapplyDashboard` | réapplique le dashboard |
| aucun ancien nom | `AviX.Wind.*`, `AviX.DashLeds.*` | produits nouveaux (sections 7b et 7c) |
| `AvixBrakeCoach.TimeToBrake`, `DistanceToBrake`, `Progress`, `Active`, `NextBrakeIndex`, `ReferenceLoaded`, `ReferenceLapTime`, `LastResult`, `LastErrorMeters`, `Phase`, `PhaseName`, `PointCount`, `Enabled`, `Status` | `AviX.BrakeCoach.` + même nom | identiques |
| `AvixBrakeCoach.Led01Color` … `Led10Color` | `AviX.BrakeCoach.Led01Color` … `Led10Color` | couleurs des 10 LED |
| actions `AvixBrakeCoach.ResetReference`, `AvixBrakeCoach.ToggleEnabled` | `AviX.BrakeCoach.ResetReference`, `…ToggleEnabled` | identiques |
| `AvixTrackMap.Connected`, `DeviceName`, `TrackLoaded`, `TrackPoints`, `LearnState`, `Status`, `FramesSent` | `AviX.TrackMap.` + même nom | identiques |
| actions `AvixTrackMap.RelearnTrack`, `RotateTrack90`, `MirrorTrack`, `TestScreen` | `AviX.TrackMap.` + même nom | identiques |
| aucun ancien nom | `AviX.Version`, `AviX.<Produit>.ModuleActif` | nouveautés de la suite |

Règle simple : remplace `AvixButtonBoxPlugin.` par `AviX.ButtonBox.`, `AvixBrakeCoach.` par `AviX.BrakeCoach.`, `AvixTrackMap.` par `AviX.TrackMap.` et `AvixLmuDashPlugin.` par `AviX.LmuDashSwitcher.`.

**Dashboard « AVIX LMU Auto »** : ses formules lisent le nom **réellement publié**. En mode « Les deux » ou « Anciens noms », c'est `[AvixLmuDashPlugin.MasterSlot]` comme en v1.4.0 (le dashboard existant n'est pas reconstruit). En mode « Nouveaux noms seulement » (ou si SimHub refusait l'ancien nom), le module le reconstruit tout seul avec `[AviX.LmuDashSwitcher.MasterSlot]`.

### Mettre à jour tes profils automatiquement : `Mettre a jour les profils SimHub.bat`

À utiliser si les anciens noms ne marchent pas, ou si tu veux passer aux nouveaux noms.

1. Ferme SimHub et double-clique sur **`Mettre a jour les profils SimHub.bat`**.
2. Choisis **1** pour passer des anciens noms aux nouveaux, ou **2** pour revenir en arrière.
3. Le script cherche dans tout le dossier SimHub : dashboards (`DashTemplates\…\*.djson`), profils LED, liaisons de boutons et tout fichier texte qui contient ces noms. Il affiche la liste des fichiers et le nombre de remplacements, puis demande **O/N**.
4. Avant de modifier un fichier, il le copie dans `SimHub\AVIX_sauvegarde_profils\<date>\`, avec le même chemin.

Le script ne touche jamais aux fichiers de réglages AVIX, aux fichiers binaires (DLL, images, archives `.simhubdash`) ni aux dossiers de sauvegarde. Si tes liaisons de boutons (« Contrôles et événements ») ne sont pas dans un fichier texte, relie à nouveau tes boutons aux actions `AviX.ButtonBox.BasculeXX`.

## 7. LMU Dash Switcher

Le plugin **AVIX LMU Dash Switcher v1.4.0** est maintenant le module **LMU Dash Switcher** de la suite. Il fait exactement la même chose : il lit le vrai modèle de la voiture dans la télémétrie de Le Mans Ultimate, applique tes règles, et pilote le dashboard unique « AVIX LMU Auto » (ou la playlist par voiture de chaque écran).

- Tes **règles, écrans et réglages** sont repris de l'ancien fichier (section 5). Le dossier `SimHub\AvixLmuDash` et le dashboard `DashTemplates\AVIX LMU Auto` existants sont réutilisés.
- L'ancien `AvixLmuDashSwitcher.dll` doit être **rangé** (l'installateur le propose) : tant qu'il est là, le module reste en pause (sinon : propriétés en double et deux plugins qui changent les mêmes écrans).
- Le menu de gauche **« AVIX LMU Dash »** disparaît : tout est dans **AviX > LMU Dash Switcher**. Premier réglage si tu n'utilisais pas encore le dashboard unique : bouton jaune **« Mettre « AVIX LMU Auto » sur mes écrans + activer le tactile »**.
- Tes dashboards voitures (`.simhubdash`) se mettent dans `donnees\AvixLmuDash\Dashboards` avant l'installation (ou directement dans `SimHub\AvixLmuDash\Dashboards`), leurs polices dans `…\Fonts`.

## 7b. Wind (ventilation, comme SimHub ShakeIt Wind)

Le module reproduit les réglages de **SimHub ShakeIt Wind** (mêmes cartes, mêmes libellés) et pilote lui-même un Arduino : **2 ventilos G (D9) / D (D10)**, ventilos **PC 4 fils (PWM 25 kHz)**. Le canal Centre (D3) n'est plus proposé : il reste à 0 (propriété `Centre` conservée pour la compatibilité).

**Réglage à la souris** : chaque valeur se règle avec une jauge à glisser (ou en tapant la valeur dans la case à droite, Entrée pour valider) ; une phrase sous chaque carte explique l'effet. La courbe de correction se modifie directement dans le graphique : glisser un point pour le déplacer, clic dans le graphique pour ajouter un point (16 max), clic droit sur un point pour le supprimer ; le premier et le dernier point ne bougent que verticalement. Les valeurs par défaut sont celles du profil « AviX Wind » du client.

**Firmware AVIX_Wind v2 (à reflasher, même si tu avais la v1)** : ouvre `firmware\AVIX_Wind\AVIX_Wind.ino` dans l'IDE Arduino (les deux fichiers du dossier restent ensemble), carte **Nano** (ATmega328P, « Old Bootloader » pour les clones CH340), **Uno** ou **Pro Micro**, puis **Téléverser**. La carte répond `AVIXWIND,2` (le module la trouve tout seul et attend le redémarrage du Nano ; il saute les ports de la Button Box et du Track Map). Une carte en v1 est refusée avec le message « firmware trop ancien ».

**Câblage** (GND commun avec l'alimentation 12 V des ventilos ; fil PWM de chaque ventilo sur la broche) :

| Canal | Nano / Uno | Pro Micro / Leonardo |
|---|---|---|
| **G** gauche | **D9** (Timer1) | **D9** |
| **D** droite | **D10** (Timer1) | **D10** |
| **C** centre (facultatif) | **D3** (Timer2) | **D5** (Timer3) |
| **ALIM** (relais / MOSFET du + 12 V) | **D4** | **D4** |

Pas de 3e ventilo : laisse la broche libre et coche « envoyer le centre aussi sur G et D ».

**Ventilos éteints quand SimHub n'est pas connecté** : sans consigne valide depuis **1 s** (SimHub fermé, module Wind désactivé, câble USB débranché), les 3 sorties passent à 0 **et la sortie ALIM (D4) coupe le + 12 V des ventilos**. Au démarrage de l'Arduino, D4 est à 0 aussi. Connecté : D4 s'allume dès qu'un canal dépasse 0 et se coupe après 5 s à 0 sur les 3 canaux (pas de claquement à chaque arrêt). Ce module de coupure est **indispensable pour un vrai 0** : un ventilo PWM 4 fils tourne au minimum à 0 %, et part **à fond** quand l'Arduino est éteint ou redémarre (son entrée PWM est alors en l'air, tirée à 1 dans le ventilo). Matériel : un module MOSFET logique actif à l'état haut (type **D4184**, côté GND des ventilos) ou un **module relais 5 V « high level trigger »** (sur le + 12 V). Signal du module sur D4, VCC 5 V, GND commun. Module actif à l'état bas : mets `ALIM_ACTIF_HAUT` à 0 en haut du fichier .ino.

Le firmware est volontairement simple : la consigne est appliquée **telle quelle** (ni rampe, ni plancher, ni coup de démarrage), 0 % = sortie à 0 V. Le plugin envoie la consigne à chaque changement et au moins 30 fois par seconde, et 0 à la fermeture, à la perte de liaison ou si SimHub ne donne plus de données.

**Correspondance avec ShakeIt Wind** (les réglages viennent de la capture du profil du client ; la sémantique détaillée de ShakeIt Wind n'est pas documentée dans le wiki SimHub public, elle est donc reproduite d'après cette capture : à comparer à l'usage) :

| Carte (ShakeIt) | Comportement dans AVIX Wind |
|---|---|
| **Vent au repos** | hors course (jeu arrêté, menu, pause, replay) : puissance fixe (défaut 0 %) sur les canaux cochés |
| **Vent basé sur la vitesse** | en course : à l'arrêt 0 ; en roulant, `min + (max − min) × vitesse / vitesse max` (défaut 0 – 68 %) |
| Vitesse maximale du véhicule | **Automatique** : la vitesse max mesurée (par jeu + voiture, enregistrée) ; valeur de départ 264 km/h = plancher ; l'écran affiche « mesurée / utilisée ». **Manuel** : la valeur saisie |
| Mode cockpit | puissance mini dès que moteur / contact allumé, même à l'arrêt ; sans lui, ventilos arrêtés à l'arrêt ; inutile si min = 0 |
| **Courbure** | virage : le côté extérieur au vent relatif souffle plus, l'autre moins (le centre ne bouge pas), selon le G latéral (sinon le lacet) ; intensité 100 % = un côté double, l'autre tombe à 0 (borné au maximum). Case « inverser » si le côté est mauvais |
| **Effet d'aspiration** | grisé « non disponible avec ce jeu » : aucune donnée exploitable confirmée dans SimHub, rien n'est simulé |
| **Vent forcé** | canaux G / C / D cochés : puissance fixe, ils ignorent la vitesse (aussi par l'action `ToggleForce`) |
| **Correction de vitesse** | courbe entrée % → sortie % éditable (défaut 0→0, 20→35, 40→47, 60→55, 80→72, 100→100), interpolation douce, appliquée au vent vitesse et / ou au repos ; 0 reste 0 |

Propriétés (`AviX.Wind.`) : `Gauche`, `Centre`, `Droite` (%), `Consigne`, `Connecte`, `Port`, `Mode`, `Raison`, `Active`, `Force`, `VitesseMaxMesuree`, `VitesseMaxUtilisee`. Actions : `ToggleWind`, `ToggleForce` (`BoostMaintenu`, `BoostOn`, `BoostOff` : anciens noms, même effet). Mode « Firmware SimHub standard » : aucun port ouvert, seules les propriétés sont publiées. Réglages v1 : repris automatiquement (activé, mode, port, paramètres de virage), le reste repart des valeurs par défaut v2. Protocole série et détails : `INTEGRATION_WIND_DASHLEDS.md`.

## 7c. LED Dash

Calcule la couleur de chaque LED des dashboards AVIX (shift-lights, limiteur de stand, drapeaux, alerte carburant / temps, animation de démarrage ; clignotements limités à 3 Hz) et la publie en `AviX.DashLeds.Led01Color` … `Led64Color` (`#RRGGBB`, 1 = première LED du câblage).

**Préréglages** (onglet LED Dash > Dashboard) : vérifiés par AVIX : **Bandeau 32** (8 + 16 + 8), **Sticks 5"** (4 + 6 + 4), **Sticks 2×6 haut** (4 + 12 + 4). Dash 4", 4.3", 6.8", 7.8", 10" : valeurs de départ **à vérifier** ; **Personnalisé** reprend le dernier préréglage et permet de corriger les tronçons (gauche / haut / droite, ordre de câblage, inversé).

**Liaison des couleurs dans l'éditeur LED de SimHub** : l'appareil LED du dash doit avoir le **même nombre de LED** que le préréglage. Dans son onglet **LEDs**, pour chaque LED physique *n*, un effet **couleur fixe d'une LED** (position *n*, 1 LED) dont la couleur est liée à la formule :
- JavaScript : `return $prop('AviX.DashLeds.Led01Color');`
- NCalc : `[AviX.DashLeds.Led01Color]`

L'onglet LED Dash affiche la liste prête à copier. Point **non vérifié** : qu'un champ couleur accepte une formule dans ta version de SimHub (sinon : méthode « par phases » avec `Phase` et `ShiftPercent`, décrite dans `INTEGRATION_WIND_DASHLEDS.md`).

## 7d. LightBox (matrice LED)

Onglet **LightBox** : aperçu en direct de la matrice 16×8, scènes (rapport + shift lights, drapeaux, spotter, pit limiter, zone rouge), seuils des shift lights, couleurs. Activé par défaut.

Deux modes, au choix :

| Mode | Pour qui | Ce que fait AviX |
|---|---|---|
| **Appareil SimHub** (par défaut) | LightBox déjà vendues, firmware SimHub d'origine | N'ouvre **aucun port**. La LightBox reste pilotée par son appareil Arduino et son profil LED dans SimHub, rien ne change. AviX publie en plus `AviX.LightBox.Scene`, `Rapport`, `ShiftLeds` (0-8), `Drapeau`, `CouleurDrapeau`, `SpotterGauche`, `SpotterDroite`, `PitLimiter`, `ZoneRouge`, utilisables dans ce profil. |
| **Firmware AviX** | nouvelles LightBox, ou après reflash | AviX dessine l'image et l'envoie en USB (≈30 images/s). Flasher `firmware\AVIX_LightBox\AVIX_LightBox.ino` (Arduino IDE, carte Nano, bibliothèque **Adafruit NeoPixel**, DATA sur **D6** à vérifier), puis **désactiver l'appareil Arduino de la LightBox dans SimHub** (sinon le port COM est pris). Câblage réglable dans l'onglet (1 ou 2 matrices, rotation, serpentin, inversion, miroir) avec la **mire de test**. |

Priorité des scènes (par défaut) : spotter > pit limiter > drapeau > zone rouge > rapport + shift lights. Actions : `AviX.LightBox.ToggleLightBox`, `AviX.LightBox.Test`.
À vérifier dans le vrai SimHub : les propriétés spotter (`SpotterCarLeft` / `SpotterCarRight`) ; si elles n'existent pas dans ton jeu, la scène spotter ne s'affiche simplement jamais.

**Personnalisation** (v1.2, carte « Personnalisation » de l'onglet, mode Firmware AviX) :
- hors course : **texte qui défile** (ton texte, sa vitesse de 0 = fixe à 30 colonnes/s, sa couleur), **ton dessin** 16×8 peint à la souris (clic gauche peindre, clic droit effacer, palette, « Partir du texte », option « respire »), ou rien ;
- **ordre de priorité** des scènes en course (▲ ▼), le rapport + shift lights restant en dernier ;
- couleurs de tous les drapeaux, de l'ABS (A) et de l'antipatinage (T).

**Studio** (v1.3, mode Firmware AviX) : mettre vraiment ce qu'on veut sur la LightBox.
- **Mes créations** : dessins **image par image** (animations jusqu'à 120 images, vitesse 0,5-30 img/s, en boucle ou non ; outils pinceau, gomme, pot de peinture, pipette, n'importe quelle couleur #RRGGBB, décaler, miroirs, pelure d'oignon), **images ou GIF animés importés** (PNG, JPG, BMP, GIF : réduits automatiquement en 8×8 ou 16×8, vitesse du GIF reprise), **textes** avec les valeurs du jeu (`{Position}`, `{Tour}`, `{Tours}`, `{ToursRestants}`, `{Vitesse}`, `{Rapport}`, `{Regime}`, `{Essence}`, `{Voitures}`, `{Heure}` ou n'importe quelle propriété SimHub `{DataCorePlugin.GameData.BestLapTime}`, format `{Essence:0.0}`, couleur `{#FF2020}`), petite police 3×5 pour une seule matrice. Export / import d'une création (`.avixlb`) pour la partager. « Voir sur la LightBox » l'affiche 10 s.
- **Scènes perso** : « quand … afficher ma création » — condition sur n'importe quelle propriété SimHub (> ≥ < ≤ = ≠, contient, vrai, faux), **bouton du volant** (actions `AviX.LightBox.Perso1` … `Perso8`, durée réglable ou interrupteur) ou toujours ; en **plein écran** (rangée dans l'ordre de priorité avec les scènes d'origine) ou **par-dessus** la scène en cours (LED éteintes = transparentes) ; aussi hors course ou non. La valeur actuelle de la propriété est affichée pour régler la condition.
- **Apparence des scènes** : chaque scène d'origine (pit limiter, zone rouge, spotter gauche / droite / les deux, chaque drapeau, ABS, TC) peut être remplacée par une création ; **fond** en course derrière le rapport (luminosité réglable) ; une création **hors course**.
- Tout est enregistré dans `AviX.LightBox_Settings.json` (anciens réglages relus sans perte).
## 7e. Lap Timer (écran VoCore 4")

Le Lap Timer reste un écran VoCore piloté par SimHub (Dash Studio). Le module **Lap Timer** (activé par défaut) installe tout seul ses dashboards :

- les `.simhubdash` du Lap Timer et leurs polices sont livrés dans `donnees\AvixLapTimer\Dashboards` et `…\Fonts` ; `Installer dans SimHub.bat` les copie dans `SimHub\AvixLapTimer` ;
- au démarrage de SimHub, chaque dashboard **absent** de `SimHub\DashTemplates` est installé, les polices vont dans `SimHub\DashFonts` (et dans Windows pour ton compte) ;
- après une **mise à jour d'AviX**, les dashboards du pack sont remis à jour (option, active par défaut) ; l'ancienne version est d'abord copiée dans `SimHub\AvixLapTimer\Sauvegardes` ;
- l'onglet liste les dashboards du pack (installé / pas installé) avec les boutons « Installer ce qui manque » et « Réinstaller tout ».

Pour ajouter ou mettre à jour un dashboard du Lap Timer : exporte-le depuis Dash Studio (`.simhubdash`), mets-le dans `donnees\AvixLapTimer\Dashboards`, puis publie une nouvelle version.

## 7f. Drink (box AVIX Drink)

Le module **Drink** remplace l'appli Windows « AVIX Drink System » : SimHub pilote directement la pompe. **Ferme et désinstalle l'appli** (elle garderait le port de la box).

- **Activé d'office** seulement si l'appli a déjà servi sur ce PC (ses réglages `%APPDATA%\AVIX3D\drink_settings.json` existent) ; ils sont **repris tout seuls** : bouton, mode, dose, débit, calibration, rappel, compteur du jour. Sinon : onglet Général > Drink.
- **Box** : trouvée toute seule (elle se présente en « AVIX DRINK SYSTEM »). AviX n'écrit que sur un port qui s'est présenté (pas de commande envoyée aux Arduino des autres produits) et ne touche jamais aux ports des modules Wind / LightBox / Button Box. Firmware V2 (débit, battement) et ancien V1 reconnus. « Port imposé » seulement pour une très vieille box muette.
- **Bouton pour boire** : « Choisir le bouton » puis appuie sur le bouton du volant / button box / pédalier (lu en direct par DirectInput, comme l'appli) ou une touche du clavier ; Échap annule. Fonctionne jeu au premier plan. Ou bien les actions SimHub `AviX.Drink.Boire`, `AviX.Drink.Stop`, `AviX.Drink.Purger`.
- **Modes** : une dose par appui (0,5 à 15 s, un 2e appui coupe) ou tant que j'appuie (20 s max). Débit 25-100 %. Coupure de sécurité 20 s (plugin + box).
- **Pompe** : tester une dose, amorcer (maintenir le clic, 20 s max), purger (3 s à l'envers puis 10 s d'attente), STOP. Le bouton du capot marche toujours.
- **Calibration** : 10 s de pompage dans un verre doseur, puis la quantité en ml → compteurs en ml.
- **Hydratation** : gorgées et ml de la session et du jour ; rappel « pense à boire » après N minutes sans gorgée (son Windows + propriété `AviX.Drink.PenseABoire` 10 s, à afficher sur un dashboard).
- Propriétés `AviX.Drink.*` : `Connecte`, `Port`, `Firmware`, `Pompe` (Arret / Marche / Purge), `Source`, `Mode`, `DoseS`, `Progression`, `GorgeesSession`, `MlSession`, `GorgeesJour`, `MlJour`, `SecondesJour`, `PenseABoire`, `Declencheur`.

## 8. Dépannage

| Problème | Solution |
|---|---|
| « AviX » n'apparaît pas dans SimHub | Vérifie que `AviX.dll` est bien dans le dossier SimHub (relance l'installateur). Dans SimHub, ouvre **Paramètres > Plugins** et active « AviX ». |
| Le menu « AVIX LMU Dash » est encore là, ou le LMU Dash Switcher est « En pause » | L'ancien `AvixLmuDashSwitcher.dll` est encore dans SimHub : relance `Installer dans SimHub.bat` (réponds **O**). |
| Un module affiche « En pause : ancien plugin encore installé » | Ferme SimHub, lance `Installer dans SimHub.bat` et réponds **O**, ou retire l'ancien DLL à la main (section 3). Une case « Démarrer quand même » existe, mais elle est déconseillée (doublons). |
| La box ne se connecte pas / « COMx est déjà utilisé » | Un autre programme a le port : ancien plugin encore présent, carte désactivée dans « Arduino » de SimHub, moniteur série ou IDE Arduino ouvert. Si le message dit « par le module Track Map de la suite », la Button Box et l'écran Track Map sont réglés sur **le même port COM** : corrige le port dans l'un des deux onglets. |
| Mes LEDs ou mon dashboard ne réagissent plus | Onglet Général, carte « Noms des propriétés » : si elle signale des anciens noms refusés, lance `Mettre a jour les profils SimHub.bat` (choix 1). Vérifie aussi que le module est **activé** et **En marche**. |
| Mes réglages ont disparu | Onglet Général, carte « Anciens réglages » : regarde ce qui a été repris, puis clique sur « Reprendre à nouveau les anciens réglages ». Les anciens fichiers sont toujours dans `PluginsData\Common` (section 5). |
| Un module affiche « Erreur : … » | Les autres modules continuent. Le détail est dans le journal de SimHub (`SimHub\Logs\`, lignes commençant par `AviX :`). Décoche puis recoche le module pour le relancer. |
| Visual Studio ne trouve pas `SimHub.Plugins` | SimHub n'est pas dans `C:\Program Files (x86)\SimHub\` : définis `SIMHUB_INSTALL_PATH`, puis rouvre Visual Studio. |
| « Le fichier est utilisé par un autre processus » pendant la compilation | SimHub est ouvert : ferme-le, puis génère à nouveau la solution, ou lance l'installateur. |

---

## 9. Pour la personne qui maintient le code

### Arborescence

```
avix-suite/
  AviX/                    le plugin (projet Windows, Visual Studio 2022, net48, UseWPF)
    AviX.csproj
    AviX.cs          LA classe plugin (IPlugin, IDataPlugin, IWPFSettingsV2), PluginName "AviX"
    Host/                       IAvixModule, AvixModuleBase, ModuleHost (isolation des erreurs), PropertyRegistry (noms),
                                LegacySupport (reprise des réglages, détection des anciens DLL), GeneralSettings + PortRegistry,
                                SuiteSettingsView (onglets, en code, pas de XAML)
    Modules/ButtonBox/          code de la Button Box (page de réglages et réglages strictement identiques à l'original)
    Modules/BrakeCoach/Core/    logique pure, identique à l'original
    Modules/BrakeCoach/Plugin/  classe module + page + SimHubAdapter
    Modules/TrackMap/Core/      logique pure + protocole écran (SPEC.md §3), identique à l'original
    Modules/TrackMap/Plugin/
    Modules/LmuDashSwitcher/    AVIX LMU Dash Switcher v1.4.0 (classe AvixLmuDashPlugin conservée), page refaite au thème commun
    Modules/Wind/  Modules/DashLeds/   produits nouveaux (Core = logique pure testée, Plugin = module + page ; ModuleKit.cs branché sur le thème)
    Host/Theme.cs, Host/ThemeControls.cs   thème commun avix3d.com + composants (section 10)
    Resources/Theme/            logo du client, icône du menu (avix_icon24.png), polices Orbitron / Rajdhani / DM Sans
    Resources/icone_avix.png    ancienne icône (repli)
  donnees/AvixLmuDash/          polices + dashboards du Dash Switcher, copiés par l'installateur dans SimHub\AvixLmuDash
  sources/lmudashswitcher/      sources publiées du Dash Switcher v1.4.0 (référence pour verify.sh)
  firmware/AVIX_Wind/           firmware Arduino du module Wind
  apercu/                       MAQUETTES PNG des onglets (+ source/ : HTML et script de rendu Playwright)
  AvixSuite.Tests/
    BrakeCoach/  TrackMap/      tests ORIGINAUX des deux plugins (inchangés), lancés sur la copie Core de la suite
    TrackMap/golden_packets.json  référence du protocole (doit rester identique octet pour octet)
    Host/                       tests de la suite (mono)
  _stubs/                       faux SimHub et faux WPF pour vérifier sous Linux (ne JAMAIS les copier dans SimHub)
  _verify/AvixSuite.Verify.csproj  compile les mêmes fichiers que AviX.csproj, contre les stubs
  outils/                       script de mise à jour des profils (PowerShell + C# 5)
  verify.sh                     vérification complète sous Linux
  Installer dans SimHub.bat     Mettre a jour les profils SimHub.bat     GUIDE.md
```

### Ce qui a changé dans le code d'origine (regroupement, pas réécriture)

- Les quatre classes gardent **leur nom** (`AvixButtonBoxPlugin`, `AvixBrakeCoach`, `AvixTrackMap`, `AvixLmuDashPlugin`). Elles dérivent de `AvixModuleBase` au lieu d'implémenter `IPlugin`.
- Dash Switcher : `Matcher`, `Reflow`, `Settings`, `DashApplier`, `Installers` sont **identiques** à la v1.4.0 (`verify.sh` le contrôle) ; `MasterDashBuilder` ne change que par les noms de propriétés lus par le dashboard unique ; l'action `ReapplyDashboard` (forme « appui / relâche », relâche vide) est déclarée sur l'appui ; ressources embarquées sous leurs **noms d'origine** (`avix_logo_600.png`, `avix_icon24.png`, `font.*.ttf`).
- Interface : toutes les pages utilisent le thème commun (section 10). La page Button Box garde sa box cliquable, son aperçu et son sélecteur de couleur ; seuls couleurs, polices et petits éléments viennent du thème. Brake Coach et Track Map : mêmes réglages et mêmes boutons, rangés en cartes. Les pastilles d'état et les interrupteurs n'ajoutent aucun réglage.
- Les méthodes `Init`, `End` et `DataUpdate` deviennent des `override`, et `GetWPFSettingsControl` devient `CreateSettingsView()`.
- Les icônes et titres de menu propres à chaque plugin sont retirés.
- Les appels `this.AttachDelegate`, `this.AddAction`, `this.ReadCommonSettings` et `this.SaveCommonSettings` ne changent pas : `AvixModuleBase` a des méthodes du même nom, qui passent par la suite (noms historiques et nouveaux, reprise des réglages).
- Les noms des propriétés, des actions et des clés de réglages sont identiques à ceux des anciens plugins. `verify.sh` le contrôle.
- Ajouts mineurs :
  - réservation des ports COM entre modules (`PortRegistry`) dans la Button Box et dans `SerialTransport` du Track Map ;
  - `Loaded += timer.Start()` dans les pages Brake Coach et Track Map, parce qu'un `TabControl` décharge les onglets cachés et que leur rafraîchissement s'arrêtait.

### Ajouter un module (ex. LMU Dash Switcher)

Le mode d'emploi est en tête de `Host/IAvixModule.cs` :

1. Dérive la classe du module de `AvixModuleBase` en **gardant le nom de classe** de l'ancien plugin. Ce nom donne le préfixe historique et le nom de l'ancien fichier de réglages.
2. Renseigne `Id`, `Title`, `Description` et `LegacyAssemblyName` (le `<AssemblyName>` de son ancien `.csproj`).
3. Remplace `LmuDashSwitcherPlaceholder` dans `AviX.CreateModules()`.
4. Ajoute l'ancien DLL à la liste `ANCIENS` de `Installer dans SimHub.bat`.

### Vérifier sous Linux

`./verify.sh` (pré-requis : `dotnet-sdk-8.0`, `mono-devel`, `libnewtonsoft-json-cil-dev`, `python3`) :

1. compile les stubs ;
2. compile `AviX.dll` (net48) contre les stubs, avec 0 avertissement exigé ;
3. lance les 95 tests Brake Coach ;
3b. (étape 5b) lance les tests des modules Wind et LED Dash, l'aperçu LED et la vérification du firmware AVIX_Wind ;
4. lance les 290 tests Track Map, régénère `golden_packets.json` et le compare **octet pour octet** à la référence, puis lance une vérification Python indépendante ;
5. lance les tests de l'hôte sous mono (reprise des réglages, noms, activation et désactivation à chaud, ancien DLL présent, isolation des erreurs, ports, script des profils, module LMU Dash Switcher, logique pure Matcher / Reflow / MasterDashBuilder, ressources embarquées) ;
6. compare les noms et clés à ceux des sources d'origine (y compris le Dash Switcher v1.4.0).

Maquettes : `cd apercu/source && python3 maquettes.py && node rendu.js` (Playwright / Chromium).

### Limites connues (à vérifier dans le vrai SimHub)

- **Anciens noms via un autre plugin** : `PluginManager.AttachDelegate(nom, Type, …)` et `AddAction(nom, Type, …)` existent (utilisés par des plugins publics), et le préfixe vient bien du nom du Type. La suite les appelle par réflexion (`Host/PropertyRegistry.cs`, classe `LegacyApi`) : la compilation ne dépend donc pas de ces surcharges. En revanche, aucun exemple public ne passe un Type qui n'est **pas** la classe du plugin chargé. Un repli automatique vers les nouveaux noms est prévu, et il est testé avec les stubs.
- **Emplacement des anciens réglages** (`PluginsData\Common\<Classe>.<clé>.json`) : déduit de fichiers réels, mais pas documenté officiellement.
- **Propriétés d'un module activé à chaud** : elles sont déclarées à ce moment-là. Il n'est pas vérifié que SimHub les affiche sans redémarrage.
- **Ce qui n'a pas été vérifié dans un vrai SimHub** : sous Linux, la compilation se fait contre des stubs. Le code de la Button Box reprend l'API déjà utilisée chez le client. Brake Coach et Track Map n'avaient encore jamais été testés dans SimHub.
- **Interface** : le WPF n'a jamais été affiché (stubs sous Linux). Les styles implicites (boutons, cases, champs, tableau) sont ceux du Dash Switcher qui tournent chez le client ; les nouveaux composants (interrupteur, pastille, sélecteur de couleur, barre d'onglets) sont faits de `Border`/`TextBlock` construits en code, sans XAML. Les maquettes `apercu/*.png` sont des reconstitutions HTML.
- **Dash Switcher** : l'API SimHub qu'il utilise (playlists des écrans, `GraphicalDashPlugin`, `GetAllDevices`, `ToastManager`, télémétrie native LMU par réflexion) est reprise telle quelle de la v1.4.0 ; les stubs n'en vérifient que les signatures.
- **Fichiers non exécutés ici** : `Installer dans SimHub.bat` et `outils/MettreAJourProfils.ps1` n'ont pas pu être lancés (pas de Windows). La logique de remplacement des noms (`outils/AvixProfileUpdater.cs`) est testée, et elle compile en C# 5 comme le fait PowerShell 5.1.

---

## 10. Composants UI (thème commun avix3d.com)

Toute la suite utilise **un seul thème**, repris du plugin LMU Dash Switcher (déjà au style du site avix3d.com) :
`AviX/Host/Theme.cs` (couleurs, polices, logo, styles implicites) et `AviX/Host/ThemeControls.cs` (composants).
La page de la suite fusionne les styles implicites **une fois, à sa racine** : un onglet de module en hérite (boutons,
cases à cocher, champs, listes, tableaux), il n'a rien à fusionner lui-même.

| Jeton | Valeur | Usage |
|---|---|---|
| `AvixTheme.Accent` | `#C1C107` (survol `#D4D400`) | bouton principal, interrupteur actif, traits de titre, valeurs |
| `AvixTheme.Bg` | `#0A0A0A` | fond des pages |
| `AvixTheme.Surface` / `Surface2` | `#141414` / `#1C1C1C` | cartes / champs, pilules, piste d'interrupteur |
| `AvixTheme.Border` | `#2A2A2A` | bordures |
| `AvixTheme.Text` / `Muted` | `#F0F0F0` / `#AAAAAA` | texte / explications, étiquettes |
| `AvixTheme.Ok` / `Warn` / `Error` | `#2ED06E` / `#FF9A2E` / `#FF5050` | états |
| `AvixTheme.TitleFont` | Orbitron (« Orbitron AVIX ») | titres en capitales |
| `AvixTheme.LabelFont` | Rajdhani | étiquettes, onglets, pastilles |
| `AvixTheme.BodyFont` | DM Sans | texte |
| `AvixTheme.Logo` / `Icon` | `avix_logo_600.png` / `avix_icon24.png` | logo du client / icône blanche du menu |

Les polices sont embarquées dans `AviX.dll` et extraites dans `%LOCALAPPDATA%\AviX\ui-fonts` : rien à
installer dans Windows. Si elles manquent, Windows prend Segoe UI.

**Noms de ressources réservés** (noms d'origine du Dash Switcher, son code les charge tels quels) : `avix_logo_600.png`,
`avix_icon24.png`, `font.*.ttf`. Ne pas les réutiliser pour une autre image (un doublon est une erreur de compilation).

### Composants (`AvixUi`, espace de noms `Avix.Suite`)

| Composant | Rôle |
|---|---|
| `AvixUi.PageStack()` puis `AvixUi.Page(stack)` | racine d'un onglet : marges 24/20, largeur max 1240, défilement, fond `#0A0A0A` |
| `AvixUi.PageHeader("WIND ", "", "", version, phrase, droite)` | en-tête d'onglet : titre Orbitron deux tons (`"LMU ", "DASH", " SWITCHER"`), pastille de version, phrase grise, élément à droite (ex. pastille d'état), barre d'accent |
| `AvixUi.LogoHeader(titre, phrase, version, droite)` | en-tête avec le logo AVIX en grand (onglet Général) |
| `AvixUi.Card(titre, sousTitre, contenu1, contenu2…)` / `AvixUi.Card(contenu)` | carte `#141414`, bord `#2A2A2A`, coins 14, espacement 16 entre cartes |
| `AvixUi.SectionTitle(titre, sousTitre)` | titre Orbitron 15 + trait jaune |
| `AvixUi.Columns(gauche, droite[, poidsG, poidsD])` | deux colonnes séparées de 16 px |
| `AvixUi.FieldRow("Étiquette", controle[, largeurEtiquette, aide])` | ligne « ÉTIQUETTE  [contrôle] » |
| `AvixUi.Label(t)` / `AvixUi.Body(t, gris)` / `AvixUi.Title(t, taille)` / `AvixUi.Chip(t, jaune)` | textes |
| `AvixUi.PrimaryButton(texte, action)` | bouton principal jaune, texte noir (une action principale par carte) |
| `AvixUi.SecondaryButton(texte, action)` | bouton contour |
| `AvixUi.ButtonRow(b1, b2…)` | rangée de boutons |
| `AvixUi.TextField(texte, largeur)` / `AvixUi.Combo(largeur, items…)` | champ / liste |
| `AvixUi.Toggle(etat, v => …)` → `AvixToggle` | interrupteur on/off (`IsOn`, `SetAvailable(bool)`) ; `AvixUi.ToggleRow(toggle, titre, description, droite)` |
| `AvixUi.SliderRow(slider, v => v + " %")` | curseur WPF + valeur affichée en jaune à droite |
| `AvixUi.Pills(textes, initial, i => …, out select)` | choix unique en pilules |
| `new AvixStatusPill(texte, StatusLevel.Ok)` | pastille d'état verte / orange (`Warn`) / rouge (`Error`) / grise (`Neutral`) ; `.Set(texte, niveau)` |
| `new AvixColorField(() => valeur, texte => essaiEnregistrer(texte))` | sélecteur de couleur : témoin (clic = nuancier AVIX) + code `#RRGGBB` validé en quittant le champ |

Exemple minimal d'onglet :

```csharp
public override Control CreateSettingsView()
{
    var root = AvixUi.PageStack();
    var etat = new AvixStatusPill("Connecté", StatusLevel.Ok);
    root.Children.Add(AvixUi.PageHeader("WIND", "", "", "1.0", "Ventilateurs pilotés par la vitesse.", etat));
    var vitesse = new Slider { Minimum = 0, Maximum = 100, Value = Settings.Max };
    vitesse.ValueChanged += (o, e) => { Settings.Max = vitesse.Value; Save(); };
    root.Children.Add(AvixUi.Card("Réglages", "S'applique tout de suite.",
        AvixUi.FieldRow("Puissance max", AvixUi.SliderRow(vitesse, v => v.ToString("0") + " %")),
        AvixUi.ButtonRow(AvixUi.PrimaryButton("Tester", Test), AvixUi.SecondaryButton("Réinitialiser", Reset))));
    root.Children.Add(AvixUi.Footer());
    return new UserControl { Content = AvixUi.Page(root) };
}
```

Règles : textes en français clair ; un rafraîchissement périodique (`DispatcherTimer`) démarre dans `Loaded` et
s'arrête dans `Unloaded` (l'onglet est retiré de l'arbre quand on en change) ; aucun clic ne doit laisser sortir
d'exception (les composants `AvixUi` l'attrapent et l'écrivent dans le journal SimHub).
