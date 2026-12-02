# AVIX Button Box — appareil + plugin SimHub

Deux parties :

- **Device** : la Pro Micro passe sur le firmware « standard » de SimHub. La box apparaît alors dans **Appareils**, avec l'éditeur LED de SimHub. Le fichier `Device/AvixGamepad.h` ajoute les 16 boutons en manette USB.
- **Plugin** : `Plugin/` calcule l'état et la couleur de chaque bouton à partir des données du jeu. Il gère aussi des bascules on/off pour tes boutons poussoirs.

---

## 1. Device : la box dans « Appareils »

### 1.1 Générer le firmware avec SimHub
1. Ferme tout ce qui utilise la Pro Micro (moniteur série, ancien appareil série personnalisé).
2. Dans SimHub, va dans **Appareils → Utilitaires → standard device firmware builder**.
3. Règle :
   - **Automatic detection** : nom `AVIX Button Box`, marque `AVIX 3D`.
   - **USB Definition** : un couple VID/PID au hasard (usage perso), par exemple VID `0xA715`, PID `0xB0B5`. Garde-le.
   - **LED strip 1** : 32 LEDs, broche **2**, WS2812B, de gauche à droite. Luminosité max ≈ 40 % (le port USB est limité à 500 mA).
   - **LEDs Roles** : 16 groupes de **2 LEDs**, rôle **bouton**. Les groupes suivent l'ordre de câblage, en serpent. Correspondance :

     | Groupes SimHub | Boutons physiques (1 = haut-gauche) |
     |---|---|
     | 1 · 2 · 3 · 4 | 1 · 2 · 3 · 4 (ligne 1, gauche → droite) |
     | 5 · 6 · 7 · 8 | 8 · 7 · 6 · 5 (ligne 2, droite → gauche) |
     | 9 · 10 · 11 · 12 | 9 · 10 · 11 · 12 (ligne 3) |
     | 13 · 14 · 15 · 16 | 16 · 15 · 14 · 13 (ligne 4) |

4. Clique **Build and export** (pas « Build and flash »), parce qu'on ajoute la manette.

### 1.2 Ajouter la manette
1. Dézippe l'export et copie `AvixGamepad.h` dans le dossier du sketch.
2. Dans `ProMicroSimhubStandardDriver.ino` :
   - après les `#include` : `#include "AvixGamepad.h"`
   - à la fin de `setup()` : `avixGamepadBegin();`
   - au début de `loop()` : `avixGamepadLoop();`
3. Installe la bibliothèque **Joystick** de MHeironimus (zip GitHub).
4. Quand la matrice sera câblée, passe `AVIX_BOUTONS_CABLES` à `1`. Les broches sont : lignes D4 à D7 (ROW), colonnes D8, D9, D10, D16 (COL).

### 1.3 Téléverser
Utilise l'IDE Arduino **1.8.x** et ajoute la carte de l'export dans `boards.txt` (voir la doc SimHub « Manual compilation and customization »). Choisis cette carte, puis téléverse. Après le premier téléversement, le port COM change de numéro, c'est normal.

### 1.4 Dans SimHub
Va dans **Appareils → Ajouter un appareil** : la box est reconnue toute seule. Pour en faire un appareil complet, avec photo, nom et profil LED, suis « Device definition authoring » dans la doc SimHub, puis **exporte les réglages de l'appareil**.

---

## 2. Plugin

### 2.1 Compiler
1. Installe Visual Studio 2022 (charge de travail « Développement .NET Desktop »).
2. **Ferme SimHub**, ouvre `Plugin/AvixButtonBox.csproj`, puis **Générer**.
3. La DLL `Avix.ButtonBox.dll` est copiée automatiquement dans `C:\Program Files (x86)\SimHub\`. Si SimHub est installé ailleurs, définis la variable d'environnement `SIMHUB_INSTALL_PATH`.
4. Relance SimHub et accepte d'activer le plugin **AVIX Button Box**. Il apparaît dans le menu de gauche.

### 2.2 Régler les boutons
Dans le menu **AVIX Button Box**, règle pour chaque bouton un nom, une fonction, une couleur active et une couleur de repos.

Fonctions : `Aucune`, `CouleurFixe`, `Bascule`, `Contact`, `Demarreur`, `Limiteur`, `DRS`, `TC`, `ABS`, `EssenceBasse`, `Drapeaux`.

### 2.3 Brancher les LEDs sur le plugin
Dans l'appareil, onglet **LEDs**, ajoute pour chaque bouton un effet de couleur par formule qui lit la couleur du plugin :

```
[AvixButtonBoxPlugin.B01_Couleur]     (bouton 1)  ...  [AvixButtonBoxPlugin.B16_Couleur]
```

Attention à l'ordre : le groupe LED SimHub n° *k* correspond au bouton physique indiqué dans le tableau du § 1.1.

### 2.4 Bascules
Dans **Contrôles et événements**, lie chaque bouton physique (manette « AVIX Button Box ») à l'action `AvixButtonBoxPlugin.Bascule01` … `Bascule16`. La LED suit alors l'état on/off. L'action `ToutesBasculesOff` remet tout à zéro.

### Propriétés publiées
| Propriété | Valeur |
|---|---|
| `AvixButtonBoxPlugin.Bxx_Couleur` | `#AARRGGBB` |
| `AvixButtonBoxPlugin.Bxx_Actif` | vrai / faux |
| `AvixButtonBoxPlugin.Bxx_Bascule` | état de la bascule |
| `AvixButtonBoxPlugin.Bxx_Nom` | nom du bouton |
| `AvixButtonBoxPlugin.EnJeu` | un jeu est en cours |

Le plugin lit les données du jeu (`DataCorePlugin.GameData.*`). Si un jeu ne fournit pas une donnée (DRS, TC, essence…), le bouton reste sur sa couleur de repos.
