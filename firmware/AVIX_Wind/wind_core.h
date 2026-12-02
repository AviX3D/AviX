// AVIX Wind v2 : logique pure du firmware (aucune dependance Arduino) -> testable avec g++ sur PC (test/test_core.cpp).
// Contient : analyse des lignes serie (W,<g>,<c>,<d> + checksum facultatif, ?, S) et coupure de securite sur silence.
// La consigne est appliquee TELLE QUELLE : pas de rampe, pas de kick-start, pas de plancher. 0 = 0.
#ifndef AVIX_WIND_CORE_H
#define AVIX_WIND_CORE_H
#include <stdint.h>
#include <string.h>

#define AVIXWIND_VERSION "2"
#define WIND_TIMEOUT_MS 1000UL     // pas de consigne valide depuis 1 s (SimHub ferme, module coupe, cable debranche) -> 0
#define WIND_POWER_OFF_DELAY_MS 5000UL  // alim des ventilos coupee apres 5 s a 0 (evite que le relais / MOSFET claque a chaque arret)
#define WIND_LINE_MAX 40

enum WindCmdType { CMD_NONE = 0, CMD_SETPOINT, CMD_HELLO, CMD_STATUS, CMD_BAD };
struct WindCmd { WindCmdType type; int v[3]; };

// XOR des caracteres, comparaison avec 2 chiffres hexa (majuscules ou minuscules)
inline bool windChecksumOk(const char *payload, size_t n, const char *hex) {
  uint8_t x = 0; for (size_t i = 0; i < n; i++) x ^= (uint8_t)payload[i];
  const char d[] = "0123456789ABCDEF"; char h[2] = { d[x >> 4], d[x & 15] };
  if (strlen(hex) != 2) return false;
  for (int i = 0; i < 2; i++) { char ch = hex[i]; if (ch >= 'a' && ch <= 'f') ch -= 32; if (ch != h[i]) return false; }
  return true;
}

// Entiers positifs separes par ',' ; renvoie le nombre lu, -1 si caractere invalide / trop long.
inline int windParseInts(const char *s, int *out, int maxN) {
  int n = 0;
  while (true) {
    if (n >= maxN || *s < '0' || *s > '9') return -1;
    long v = 0; int digits = 0;
    while (*s >= '0' && *s <= '9') { v = v * 10 + (*s - '0'); s++; if (++digits > 4) return -1; }
    out[n++] = (int)v;
    if (*s == 0) return n;
    if (*s != ',') return -1;
    s++;
  }
}

inline void windParseLine(const char *line, WindCmd &cmd) {
  cmd.type = CMD_BAD; cmd.v[0] = cmd.v[1] = cmd.v[2] = 0;
  size_t len = strlen(line);
  while (len > 0 && (line[len - 1] == '\r' || line[len - 1] == ' ')) len--;
  if (len == 0) { cmd.type = CMD_NONE; return; }
  if (len > WIND_LINE_MAX) return;
  char buf[WIND_LINE_MAX + 1]; memcpy(buf, line, len); buf[len] = 0;
  char *star = strchr(buf, '*');
  if (star) { *star = 0; if (!windChecksumOk(buf, strlen(buf), star + 1)) return; }
  if (strcmp(buf, "?") == 0) { cmd.type = CMD_HELLO; return; }
  if (strcmp(buf, "S") == 0) { cmd.type = CMD_STATUS; return; }
  if (buf[0] == 'W' && buf[1] == ',') {
    int v[3]; if (windParseInts(buf + 2, v, 3) != 3 || v[0] > 255 || v[1] > 255 || v[2] > 255) return;
    cmd.type = CMD_SETPOINT; cmd.v[0] = v[0]; cmd.v[1] = v[1]; cmd.v[2] = v[2];
  }
}

// Assemble les octets recus en lignes. Une ligne trop longue est ignoree en entier (buf = "!").
struct LineReader {
  char buf[WIND_LINE_MAX + 1]; uint8_t n; bool overflow;
  LineReader() : n(0), overflow(false) { buf[0] = 0; }
  bool feed(char c) {   // true quand une ligne complete est disponible
    if (c == '\n') { bool ok = !overflow; buf[n] = 0; n = 0; overflow = false; if (!ok) { buf[0] = '!'; buf[1] = 0; } return true; }
    if (c == '\r') return false;
    if (n >= WIND_LINE_MAX) { overflow = true; return false; }
    buf[n++] = c; return false;
  }
};

// Duty 0-255 -> valeur de comparaison d'un timer dont la periode est top+1 ticks. 255 -> top+1 (> TOP : sortie toujours a 1).
inline uint16_t windOcr(uint8_t duty, uint16_t topPlus1) { return (uint16_t)(((uint32_t)duty * topPlus1) / 255UL); }

struct WindController {
  uint8_t out[3];            // gauche, centre, droite
  uint32_t lastCmdMs; bool everCmd;
  bool power;                // sortie ALIM (relais / MOSFET du + 12 V des ventilos) : false = ventilos sans courant = vraiment arretes
  uint32_t zeroSinceMs;
  WindController() : lastCmdMs(0), everCmd(false), power(false), zeroSinceMs(0) { out[0] = out[1] = out[2] = 0; }
  void onSetpoint(uint8_t g, uint8_t c, uint8_t d, uint32_t nowMs) { out[0] = g; out[1] = c; out[2] = d; lastCmdMs = nowMs; everCmd = true; }
  bool timedOut(uint32_t nowMs) const { return !everCmd || (uint32_t)(nowMs - lastCmdMs) > WIND_TIMEOUT_MS; }
  // a appeler souvent. Plus de consigne valide (SimHub pas connecte) -> sorties a 0 ET alim coupee immediatement.
  // Connecte : alim allumee des qu'un canal > 0, coupee apres WIND_POWER_OFF_DELAY_MS a 0 sur les 3 canaux.
  void update(uint32_t nowMs) {
    if (timedOut(nowMs)) { out[0] = out[1] = out[2] = 0; power = false; return; }
    if (out[0] || out[1] || out[2]) { power = true; zeroSinceMs = nowMs; }
    else if (power && (uint32_t)(nowMs - zeroSinceMs) > WIND_POWER_OFF_DELAY_MS) power = false;
  }
};
#endif
