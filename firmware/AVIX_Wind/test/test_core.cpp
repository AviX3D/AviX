// Tests du coeur du firmware AVIX Wind v2 : g++ -std=c++11 -Wall -Wextra -I.. test_core.cpp -o t && ./t
#include <cstdio>
#include "../wind_core.h"
static int fails = 0, total = 0;
#define CHECK(c) do { total++; if (!(c)) { fails++; printf("ECHEC ligne %d : %s\n", __LINE__, #c); } } while (0)
static WindCmd P(const char *s) { WindCmd c; windParseLine(s, c); return c; }

int main() {
  CHECK(P("?").type == CMD_HELLO);
  CHECK(P("S").type == CMD_STATUS);
  { WindCmd c = P("W,10,20,200"); CHECK(c.type == CMD_SETPOINT && c.v[0] == 10 && c.v[1] == 20 && c.v[2] == 200); }
  CHECK(P("W,255,0,255\r").type == CMD_SETPOINT);
  CHECK(P("W,256,0,0").type == CMD_BAD);          // hors bornes
  CHECK(P("W,0,300,0").type == CMD_BAD);
  CHECK(P("W,-1,0,0").type == CMD_BAD);
  CHECK(P("W,1,2").type == CMD_BAD);              // ancien format v1 / ligne tronquee
  CHECK(P("W,1,2,3,4").type == CMD_BAD);
  CHECK(P("W,a,2,3").type == CMD_BAD);
  CHECK(P("W,,2,3").type == CMD_BAD);
  CHECK(P("W,1,2,3*00").type == CMD_BAD);         // mauvais checksum
  CHECK(P("W,0,0,0*4B").type == CMD_SETPOINT);    // reference croisee avec le plugin C# : EncodeSetpoint(0,0,0) = "W,0,0,0*4B"
  { uint8_t x = 0; const char *s = "W,12,34,56"; for (const char *p = s; *p; p++) x ^= (uint8_t)*p;
    char line[40]; snprintf(line, sizeof line, "W,12,34,56*%02X", x); CHECK(P(line).type == CMD_SETPOINT);
    snprintf(line, sizeof line, "W,12,34,56*%02x", x); CHECK(P(line).type == CMD_SETPOINT);   // minuscules
    snprintf(line, sizeof line, "W,12,34,57*%02X", x); CHECK(P(line).type == CMD_BAD); }       // donnee alteree
  CHECK(P("").type == CMD_NONE);
  CHECK(P("hello").type == CMD_BAD);
  CHECK(P("C,0,20,100,300,500").type == CMD_BAD);  // ancienne commande de config v1 : n'existe plus

  { LineReader r; bool got = false; for (const char *p = "W,1,2,3\n"; *p; p++) got = r.feed(*p); CHECK(got && strcmp(r.buf, "W,1,2,3") == 0); }
  { LineReader r; bool got = false; for (int i = 0; i < 100; i++) got = r.feed('x'); CHECK(!got); got = r.feed('\n'); CHECK(got && r.buf[0] == '!');
    got = false; for (const char *p = "?\n"; *p; p++) got = r.feed(*p); CHECK(got && strcmp(r.buf, "?") == 0); }

  // consigne appliquee directement
  { WindController w; w.onSetpoint(0, 7, 255, 1000); w.update(1001); CHECK(w.out[0] == 0 && w.out[1] == 7 && w.out[2] == 255); }   // 7 reste 7 : aucun plancher
  { WindController w; w.onSetpoint(255, 255, 255, 1000); w.onSetpoint(0, 0, 0, 1010); w.update(1011); CHECK(w.out[0] == 0 && w.out[1] == 0 && w.out[2] == 0); } // pas de rampe

  // securite : plus de commande -> 0 immediatement
  { WindController w; uint32_t t = 1000; CHECK(w.timedOut(t)); w.update(t); CHECK(w.out[0] == 0);   // jamais de commande : 0
    w.onSetpoint(255, 128, 64, t); w.update(t + 900); CHECK(w.out[0] == 255 && w.out[1] == 128 && w.out[2] == 64);
    w.update(t + 1001); CHECK(w.out[0] == 0 && w.out[1] == 0 && w.out[2] == 0 && !w.power);
    w.onSetpoint(100, 50, 25, t + 1100); w.update(t + 1101); CHECK(w.out[0] == 100 && w.power); }
  { WindController w; w.onSetpoint(255, 255, 255, 0xFFFFFF00UL); CHECK(!w.timedOut(0x00000100UL)); CHECK(w.timedOut(0x00000900UL)); }   // debordement de millis()

  // alim des ventilos (relais / MOSFET) : coupee au demarrage, sans SimHub, et apres 5 s a 0
  { WindController w; w.update(10); CHECK(!w.power);                                   // demarrage : jamais de courant
    w.onSetpoint(0, 0, 0, 100); w.update(101); CHECK(!w.power);                          // connecte mais tout a 0 : reste coupe
    w.onSetpoint(40, 0, 0, 200); w.update(201); CHECK(w.power);                          // un canal > 0 : alim ON
    for (uint32_t k = 300; k <= 5200; k += 100) { w.onSetpoint(0, 0, 0, k); w.update(k); }
    CHECK(w.power);                                                                      // 0 depuis ~5 s (4,999 s) : encore ON (pas de claquement)
    w.onSetpoint(0, 0, 0, 5400); w.update(5400); CHECK(!w.power);                       // > 5 s a 0 : OFF
    w.onSetpoint(80, 80, 80, 6000); w.update(6000); CHECK(w.power);
    w.update(7001); CHECK(!w.power && w.out[0] == 0); }                                 // SimHub ferme / cable : OFF en 1 s

  // duty -> comparaison timer
  CHECK(windOcr(0, 640) == 0 && windOcr(255, 640) == 640 && windOcr(128, 640) == 321);
  CHECK(windOcr(255, 80) == 80 && windOcr(51, 80) == 16);

  printf("firmware AVIX Wind v2 : %d verifications, %d echec(s)\n", total, fails);
  return fails ? 1 : 0;
}
