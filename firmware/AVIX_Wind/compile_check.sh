#!/usr/bin/env bash
# Compile le sketch AVIX_Wind.ino pour Nano/Uno (atmega328p) et Pro Micro/Leonardo (atmega32u4) avec avr-gcc + le coeur Arduino AVR
# (apt : gcc-avr avr-libc binutils-avr arduino-core-avr). Alternative : arduino-cli compile --fqbn arduino:avr:nano AVIX_Wind
# + tests PC du coeur logique (g++).
set -e
cd "$(dirname "$0")"
CORE=${ARDUINO_AVR:-/usr/share/arduino/hardware/arduino/avr}
OUT=$(mktemp -d)
g++ -std=c++11 -Wall -Wextra -I. test/test_core.cpp -o "$OUT/t_core" && "$OUT/t_core"
build() { # mcu variant usb-defines
  local mcu=$1 var=$2 extra=$3 d="$OUT/$1"; mkdir -p "$d"
  local F="-mmcu=$mcu -DF_CPU=16000000L -DARDUINO=10819 -DARDUINO_ARCH_AVR -Os -ffunction-sections -fdata-sections $extra -I$CORE/cores/arduino -I$CORE/variants/$var -I."
  cp AVIX_Wind.ino "$d/AVIX_Wind.cpp"
  avr-g++ $F -std=gnu++11 -fno-exceptions -fno-threadsafe-statics -c "$d/AVIX_Wind.cpp" -o "$d/sketch.o" -Wall -Wextra -Wno-unused-parameter
  for f in $CORE/cores/arduino/*.c; do avr-gcc $F -w -c "$f" -o "$d/$(basename "$f").o"; done
  for f in $CORE/cores/arduino/*.cpp; do avr-g++ $F -w -std=gnu++11 -fno-exceptions -fno-threadsafe-statics -c "$f" -o "$d/$(basename "$f").o"; done
  avr-gcc -mmcu=$mcu -Os -Wl,--gc-sections "$d"/*.o -o "$d/fw.elf" -lm
  echo "== $mcu : OK"; avr-size "$d/fw.elf" | tail -1
}
build atmega328p standard ""
build atmega32u4 leonardo "-DUSB_VID=0x2341 -DUSB_PID=0x8036 -DUSB_MANUFACTURER=\"Arduino\" -DUSB_PRODUCT=\"Leonardo\""
echo "Firmware AVIX_Wind : compilation OK (328p + 32u4)"
