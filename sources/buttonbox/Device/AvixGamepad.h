/*
  AvixGamepad.h — manette USB 16 boutons pour la Button Box AVIX
  À ajouter au firmware exporté par SimHub (Appareils > Utilitaires > standard device firmware builder
  > "Build and export"), qui ne gère que les LEDs.

  Dans ProMicroSimhubStandardDriver.ino :
    1) en haut, après les autres #include :   #include "AvixGamepad.h"
    2) à la fin de setup() :                   avixGamepadBegin();
    3) au début de loop() :                    avixGamepadLoop();

  Ce module n'utilise ni le port série ni les LEDs : SimHub garde la main dessus.
  Bibliothèque requise : Joystick de MHeironimus (github.com/MHeironimus/ArduinoJoystickLibrary)
*/
#pragma once
#include <Arduino.h>
#include <Joystick.h>

// ------------------------------------------------------------ réglages
#define AVIX_BOUTONS_CABLES   0          // passe à 1 quand la matrice est câblée
#define AVIX_NB_LIGNES        4
#define AVIX_NB_COLONNES      4
#define AVIX_NB_BOUTONS       (AVIX_NB_LIGNES * AVIX_NB_COLONNES)
#define AVIX_ANTI_REBOND_MS   8

// Matrice sans diodes : ROW de chaque PCB -> une ligne, COL -> une colonne.
// D2 est pris par les LEDs (réglé dans le builder SimHub).
static const uint8_t AVIX_LIGNES[AVIX_NB_LIGNES]     = {4, 5, 6, 7};
static const uint8_t AVIX_COLONNES[AVIX_NB_COLONNES] = {8, 9, 10, 16};

// ------------------------------------------------------------ manette
static Joystick_ avixManette(JOYSTICK_DEFAULT_REPORT_ID, JOYSTICK_TYPE_GAMEPAD,
                             AVIX_NB_BOUTONS, 0,
                             false, false, false, false, false, false,
                             false, false, false, false, false);

static bool     avixEtat[AVIX_NB_BOUTONS];
static bool     avixLu[AVIX_NB_BOUTONS];
static uint32_t avixChange[AVIX_NB_BOUTONS];

static inline void avixGamepadBegin() {
#if AVIX_BOUTONS_CABLES
  for (uint8_t i = 0; i < AVIX_NB_LIGNES; i++)   pinMode(AVIX_LIGNES[i], INPUT_PULLUP);
  for (uint8_t i = 0; i < AVIX_NB_COLONNES; i++) pinMode(AVIX_COLONNES[i], INPUT_PULLUP);
#endif
  avixManette.begin(false);
}

// Bouton b (ordre de lecture : 0 = haut-gauche ... 15 = bas-droite) -> numéro de bouton manette b+1
static inline bool avixLire(uint8_t b) {
#if AVIX_BOUTONS_CABLES
  uint8_t l = b / AVIX_NB_COLONNES, c = b % AVIX_NB_COLONNES;
  pinMode(AVIX_LIGNES[l], OUTPUT);
  digitalWrite(AVIX_LIGNES[l], LOW);
  delayMicroseconds(5);
  bool appui = digitalRead(AVIX_COLONNES[c]) == LOW;
  pinMode(AVIX_LIGNES[l], INPUT_PULLUP);
  return appui;
#else
  (void)b;
  return false;
#endif
}

static inline void avixGamepadLoop() {
  static uint32_t dernier = 0;
  uint32_t t = millis();
  if (t - dernier < 1) return;            // un balayage par milliseconde suffit
  dernier = t;
  bool changement = false;
  for (uint8_t b = 0; b < AVIX_NB_BOUTONS; b++) {
    bool l = avixLire(b);
    if (l != avixLu[b]) { avixLu[b] = l; avixChange[b] = t; }
    if (l != avixEtat[b] && t - avixChange[b] >= AVIX_ANTI_REBOND_MS) {
      avixEtat[b] = l;
      avixManette.setButton(b, l);
      changement = true;
    }
  }
  if (changement) avixManette.sendState();
}
