// =====================================================================================================
//  AVIX LightBox - firmware AviX (pilotage direct par le plugin SimHub AviX, module LightBox, mode "Firmware AviX")
//  Carte : Arduino Nano (ATmega328P). Matrices : 2 x WS2812B 8x8 en cascade (128 LED). Bibliotheque : Adafruit NeoPixel.
//
//  Protocole (115 200 bauds) :
//    PC -> carte : "?\n"                                   -> "AVIXLIGHTBOX,1,128\n"
//                  0xA5 0x5A <n_hi> <n_lo> R G B ... (n x 3) <somme 8 bits des RGB>
//    carte -> PC : 'K' apres affichage, 'E' si la somme est fausse (image ignoree).
//  Securite : sans image depuis 2 s (SimHub ferme, cable debranche...) la matrice s'eteint.
//
//  Les LightBox vendues avec le firmware SimHub d'origine n'ont PAS besoin de ce firmware : dans AviX, garde le mode
//  "Appareil SimHub". Ce firmware remplace celui de SimHub : desactive ensuite l'appareil Arduino de la LightBox dans SimHub.
// =====================================================================================================
#include <Adafruit_NeoPixel.h>

#define PIN_DATA   6          // broche DATA des matrices (meme broche que dans la config Arduino de SimHub : a verifier)
#define NUM_LEDS   128        // 2 matrices 8x8
#define BAUD       115200UL   // vitesse standard, fiable avec les Nano CH340
#define TIMEOUT_MS 2000UL     // extinction sans image
#define BYTE_GAP_MS 50UL      // trame abandonnee si trou > 50 ms

Adafruit_NeoPixel strip(NUM_LEDS, PIN_DATA, NEO_GRB + NEO_KHZ800);

enum { IDLE, SYNC2, LEN_HI, LEN_LO, DATA, SUM } state = IDLE;
uint16_t count = 0, idx = 0;          // nombre de LED annonce, octet courant
uint8_t rgb[3];
uint8_t sum = 0;
uint32_t lastByteMs = 0, lastFrameMs = 0;
bool blank = true;

void setup() {
  strip.begin();
  // auto-test au demarrage (faible luminosite) : rouge, vert, bleu puis extinction.
  // Si la matrice ne clignote pas a la mise sous tension : probleme de cablage DATA / alimentation, pas du plugin.
  const uint8_t c[3][3] = { {24, 0, 0}, {0, 24, 0}, {0, 0, 24} };
  for (uint8_t k = 0; k < 3; k++) {
    for (uint16_t i = 0; i < NUM_LEDS; i++) strip.setPixelColor(i, c[k][0], c[k][1], c[k][2]);
    strip.show();
    delay(250);
  }
  strip.clear();
  strip.show();
  Serial.begin(BAUD);
}

void handle(uint8_t b) {
  switch (state) {
    case IDLE:
      if (b == 0xA5) state = SYNC2;
      else if (b == '?') { Serial.print(F("AVIXLIGHTBOX,1,")); Serial.println(NUM_LEDS); }
      break;
    case SYNC2:  state = (b == 0x5A) ? LEN_HI : IDLE; break;
    case LEN_HI: count = (uint16_t)b << 8; state = LEN_LO; break;
    case LEN_LO:
      count |= b; idx = 0; sum = 0;
      state = (count == 0 || count > 1024) ? IDLE : DATA;
      break;
    case DATA: {
      rgb[idx % 3] = b; sum += b;
      if (idx % 3 == 2) {
        uint16_t led = idx / 3;
        if (led < NUM_LEDS) strip.setPixelColor(led, rgb[0], rgb[1], rgb[2]);
      }
      idx++;
      if (idx >= (uint32_t)count * 3) state = SUM;
      break;
    }
    case SUM:
      state = IDLE;
      if (b == sum) {
        strip.show();            // coupe les interruptions ~4 ms : le PC attend 'K' avant d'envoyer la suite
        lastFrameMs = millis(); blank = false;
        Serial.write('K');
      } else {
        Serial.write('E');
      }
      break;
  }
}

void loop() {
  while (Serial.available()) {
    lastByteMs = millis();
    handle((uint8_t)Serial.read());
  }
  // millis() relu ICI : lastFrameMs vient d'etre mis a jour dans handle() ; avec un "now" lu avant la boucle,
  // now - lastFrameMs passait sous zero (= enorme en non signe) et la matrice etait eteinte juste apres chaque image.
  uint32_t now = millis();
  if (state != IDLE && now - lastByteMs > BYTE_GAP_MS) state = IDLE;      // trame coupee
  if (!blank && now - lastFrameMs > TIMEOUT_MS) {                        // plus de SimHub : on eteint
    strip.clear(); strip.show(); blank = true;
  }
}
