/*
  AVIX Wind v2 : ventilation sim racing pilotee par SimHub (module "Wind" du plugin AviX).
  Reproduit SimHub ShakeIt Wind : 3 canaux GAUCHE / CENTRE / DROITE, ventilos PC 4 fils (PWM 25 kHz).

  CABLAGE (GND commun entre l'Arduino et l'alim 12 V des ventilos ; fil PWM de chaque ventilo sur la broche, 12 V et GND sur l'alim)
    GAUCHE = D9   (Timer1, OC1A)        sur Nano / Uno / Pro Micro
    DROIT  = D10  (Timer1, OC1B)        sur Nano / Uno / Pro Micro
    CENTRE = D3   (Timer2, OC2B)        sur Nano / Uno (ATmega328P)         [facultatif : sans 3e ventilo, laisse D3 libre]
    CENTRE = D5   (Timer3, OC3A)        sur Pro Micro / Leonardo (ATmega32U4)
    ALIM   = D4  : commande d'un module MOSFET (ex. D4184, actif a l'etat haut) ou d'un relais 5 V "high level trigger"
                   qui coupe le + 12 V des ventilos. Indispensable pour un vrai 0 : un ventilo PWM tourne au mini a 0 %,
                   et part a FOND quand l'Arduino est eteint ou redemarre (entree PWM en l'air -> tiree a 1 dans le ventilo).
                   D4 est a 0 au demarrage et des que SimHub n'envoie plus rien (1 s) -> ventilos SANS COURANT.
                   Module actif a l'etat bas ? Mets ALIM_ACTIF_HAUT a 0 ci-dessous.

  PROTOCOLE (115200 bauds, lignes terminees par \n ; checksum facultatif "*HH" = XOR hexa des caracteres avant '*')
    "?"                          -> "AVIXWIND,2"                    detection automatique par le plugin
    "W,<g 0-255>,<c 0-255>,<d 0-255>"   consigne (pas de reponse), appliquee directement : ni rampe, ni plancher, ni kick-start
    "S"                          -> "S,<g>,<c>,<d>,<ageMs>,<alim>"         diagnostic (moniteur serie)
  SECURITE : aucune consigne valide depuis 1 s (SimHub ferme, module Wind coupe, cable USB debranche) -> les 3 sorties a 0 et ALIM coupee.
             Connecte : ALIM allumee des qu'un canal > 0, coupee apres 5 s a 0 sur les 3 canaux. Ligne invalide ou tronquee = ignoree.
  0 = sortie a 0 V (PWM 0 %) ; 255 = sortie a 1 en continu.
*/
#include <Arduino.h>
#include "wind_core.h"

#define PIN_LEFT 9
#define PIN_RIGHT 10
#if defined(__AVR_ATmega32U4__)
  #define PIN_CENTER 5
  #define CENTER_TIMER 3
#else
  #define PIN_CENTER 3
  #define CENTER_TIMER 2
#endif

#define PIN_POWER 4
#define ALIM_ACTIF_HAUT 1                  // 1 = module MOSFET / relais actif a l'etat haut (defaut) ; 0 = actif a l'etat bas
#define POWER_LEVEL(on) (((on) ? 1 : 0) == ALIM_ACTIF_HAUT ? HIGH : LOW)

static WindController ctl;
static bool appliedPower = true;           // force une premiere ecriture
static LineReader reader;
static const uint16_t T1_TOP = 639;     // 16 MHz / 640 = 25 kHz (Timer1 et Timer3, 16 bits, prescaler 1)
static const uint8_t T2_TOP = 79;       // Timer2 (8 bits) : 16 MHz / 8 / 80 = 25 kHz
static uint8_t applied[3] = { 255, 255, 255 };   // force une premiere ecriture

static void setupTimers() {
  // Timer1 : fast PWM 14 (TOP = ICR1), prescaler 1 ; les sorties sont connectees dans setOut()
  TCCR1A = _BV(WGM11); TCCR1B = _BV(WGM13) | _BV(WGM12) | _BV(CS10);
  ICR1 = T1_TOP; OCR1A = 0; OCR1B = 0; TCNT1 = 0;
#if CENTER_TIMER == 3
  TCCR3A = _BV(WGM31); TCCR3B = _BV(WGM33) | _BV(WGM32) | _BV(CS30);
  ICR3 = T1_TOP; OCR3A = 0; TCNT3 = 0;
#else
  // Timer2 : fast PWM 7 (TOP = OCR2A), prescaler 8
  TCCR2A = _BV(WGM21) | _BV(WGM20); TCCR2B = _BV(WGM22) | _BV(CS21);
  OCR2A = T2_TOP; OCR2B = 0; TCNT2 = 0;
#endif
}

// duty 0 : sortie deconnectee du timer et mise a LOW (vrai 0 %) ; sinon PWM 25 kHz
static void setOut(uint8_t ch, uint8_t duty) {
  if (ch == 0) {
    if (duty == 0) { TCCR1A &= ~_BV(COM1A1); digitalWrite(PIN_LEFT, LOW); } else { OCR1A = windOcr(duty, T1_TOP + 1); TCCR1A |= _BV(COM1A1); }
  } else if (ch == 2) {
    if (duty == 0) { TCCR1A &= ~_BV(COM1B1); digitalWrite(PIN_RIGHT, LOW); } else { OCR1B = windOcr(duty, T1_TOP + 1); TCCR1A |= _BV(COM1B1); }
  } else {
#if CENTER_TIMER == 3
    if (duty == 0) { TCCR3A &= ~_BV(COM3A1); digitalWrite(PIN_CENTER, LOW); } else { OCR3A = windOcr(duty, T1_TOP + 1); TCCR3A |= _BV(COM3A1); }
#else
    if (duty == 0) { TCCR2A &= ~_BV(COM2B1); digitalWrite(PIN_CENTER, LOW); } else { OCR2B = windOcr(duty, T2_TOP + 1); TCCR2A |= _BV(COM2B1); }
#endif
  }
}

void setup() {
  digitalWrite(PIN_POWER, POWER_LEVEL(false)); pinMode(PIN_POWER, OUTPUT); digitalWrite(PIN_POWER, POWER_LEVEL(false));   // alim coupee avant tout
  appliedPower = false;
  pinMode(PIN_LEFT, OUTPUT); pinMode(PIN_RIGHT, OUTPUT); pinMode(PIN_CENTER, OUTPUT);
  digitalWrite(PIN_LEFT, LOW); digitalWrite(PIN_RIGHT, LOW); digitalWrite(PIN_CENTER, LOW);
  setupTimers();
  Serial.begin(115200);
  Serial.println(F("AVIXWIND," AVIXWIND_VERSION));
}

static void handleLine(const char *line) {
  WindCmd cmd; windParseLine(line, cmd);
  uint32_t now = millis();
  switch (cmd.type) {
    case CMD_HELLO:    Serial.println(F("AVIXWIND," AVIXWIND_VERSION)); break;
    case CMD_SETPOINT: ctl.onSetpoint(cmd.v[0], cmd.v[1], cmd.v[2], now); break;
    case CMD_STATUS:
      Serial.print(F("S,")); Serial.print(ctl.out[0]); Serial.print(','); Serial.print(ctl.out[1]); Serial.print(','); Serial.print(ctl.out[2]);
      Serial.print(','); Serial.print(ctl.everCmd ? (now - ctl.lastCmdMs) : 0xFFFFUL); Serial.print(','); Serial.println(ctl.power ? 1 : 0);
      break;
    default: break;   // ligne vide / invalide : ignoree
  }
}

void loop() {
  while (Serial.available() > 0) {
    if (reader.feed((char)Serial.read())) { if (reader.buf[0] != '!') handleLine(reader.buf); }
  }
  ctl.update(millis());
  for (uint8_t ch = 0; ch < 3; ch++) if (ctl.out[ch] != applied[ch]) { applied[ch] = ctl.out[ch]; setOut(ch, applied[ch]); }
  if (ctl.power != appliedPower) { appliedPower = ctl.power; digitalWrite(PIN_POWER, POWER_LEVEL(appliedPower)); }
}
