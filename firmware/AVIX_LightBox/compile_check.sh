#!/usr/bin/env bash
# Compile AVIX_LightBox.ino pour Nano (atmega328p) avec avr-gcc + coeur Arduino AVR + Adafruit NeoPixel.
# NEOPIXEL=<dossier Adafruit_NeoPixel> (git clone https://github.com/adafruit/Adafruit_NeoPixel). Alternative : arduino-cli compile --fqbn arduino:avr:nano AVIX_LightBox
set -e
cd "$(dirname "$0")"
CORE=${ARDUINO_AVR:-/usr/share/arduino/hardware/arduino/avr}
NP=${NEOPIXEL:?indiquer NEOPIXEL=chemin/Adafruit_NeoPixel}
OUT=$(mktemp -d); d="$OUT/328p"; mkdir -p "$d"
F="-mmcu=atmega328p -DF_CPU=16000000L -DARDUINO=10819 -DARDUINO_ARCH_AVR -DARDUINO_AVR_NANO -Os -ffunction-sections -fdata-sections -I$CORE/cores/arduino -I$CORE/variants/standard -I$NP"
cp AVIX_LightBox.ino "$d/sketch.cpp"; sed -i '1i #include <Arduino.h>' "$d/sketch.cpp"
avr-g++ $F -std=gnu++11 -fno-exceptions -fno-threadsafe-statics -c "$d/sketch.cpp" -o "$d/sketch.o" -Wall -Wextra -Wno-unused-parameter
avr-g++ $F -std=gnu++11 -fno-exceptions -fno-threadsafe-statics -w -c "$NP/Adafruit_NeoPixel.cpp" -o "$d/np.o"
for f in $CORE/cores/arduino/*.c; do avr-gcc $F -w -c "$f" -o "$d/$(basename "$f").o"; done
for f in $CORE/cores/arduino/*.cpp; do avr-g++ $F -w -std=gnu++11 -fno-exceptions -fno-threadsafe-statics -c "$f" -o "$d/$(basename "$f").o"; done
avr-gcc -mmcu=atmega328p -Os -Wl,--gc-sections "$d"/*.o -o "$d/fw.elf" -lm
avr-size "$d/fw.elf" | tail -1
echo "Firmware AVIX_LightBox : compilation OK (Nano)"
