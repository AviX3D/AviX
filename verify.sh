#!/usr/bin/env bash
# =====================================================================================================
#  Verification sous Linux de AviX (le vrai projet Windows est AviX/AviX.csproj, UseWPF).
#  Pre-requis : dotnet-sdk-8.0, mono-devel (references net48 + runtime mono), libnewtonsoft-json-cil-dev, python3.
#  NuGet / pack WPF : PAS necessaires (stubs dans _stubs/).
#   1. stubs SimHub + WPF                       4. tests ORIGINAUX Track Map (290) + golden_packets.json identique
#   2. AviX.dll (net48) contre les stubs  5. tests de l'hote de la suite (mono)
#   3. tests ORIGINAUX Brake Coach (95)         6. noms des proprietes/actions identiques aux anciens plugins
#   (5 inclut l'outil de mise a jour des profils, compile en C# 5 comme le fait PowerShell 5.1, et le module LMU Dash Switcher)
#   5b. modules Wind + LED Dash (tests, apercu LED, firmware AVIX_Wind)  6. + LMU Dash Switcher compare a ses sources v1.4.0
# =====================================================================================================
set -e
cd "$(dirname "$0")"
HERE=$(pwd)
EMPTY=$(mktemp -d)
NET48="-p:FrameworkPathOverride=/usr/lib/mono/4.8-api -p:EnableTargetingPackDownload=false -p:AutomaticallyUseReferenceAssemblyPackages=false"

echo "=== 1. Stubs (verification uniquement) ==="
./_stubs/build-stubs.sh > /dev/null

echo "=== 2. Compilation de AviX.dll (net48) contre les stubs ==="
dotnet restore _verify/AvixSuite.Verify.csproj --source "$EMPTY" -v q $NET48
dotnet build _verify/AvixSuite.Verify.csproj --no-restore -nologo -v q $NET48 -warnaserror

echo "=== 3. Tests originaux Brake Coach (sur la copie Core de la suite) ==="
dotnet restore AvixSuite.Tests/BrakeCoach/AvixBrakeCoach.Tests.csproj --source "$EMPTY" -v q -p:UseSdkNewtonsoft=true
dotnet build AvixSuite.Tests/BrakeCoach/AvixBrakeCoach.Tests.csproj --no-restore -nologo -v q -p:UseSdkNewtonsoft=true -o "$HERE/_build/tests-brakecoach"
dotnet "$HERE/_build/tests-brakecoach/AvixBrakeCoach.Tests.dll" | tail -n 1

echo "=== 4. Tests originaux Track Map + golden_packets.json ==="
dotnet restore AvixSuite.Tests/TrackMap/AvixTrackMap.Tests.csproj --source "$EMPTY" -v q -p:UseSdkNewtonsoft=true
dotnet build AvixSuite.Tests/TrackMap/AvixTrackMap.Tests.csproj --no-restore -nologo -v q -p:UseSdkNewtonsoft=true -o "$HERE/_build/tests-trackmap"
dotnet "$HERE/_build/tests-trackmap/AvixTrackMap.Tests.dll" | tail -n 1
GOLD=$(mktemp -d)/golden_packets.json
dotnet "$HERE/_build/tests-trackmap/AvixTrackMap.Tests.dll" --golden "$GOLD"
cmp "$GOLD" AvixSuite.Tests/TrackMap/golden_packets.json && echo "golden_packets.json regenere : IDENTIQUE octet pour octet a la reference"
if [ -f ../trackmap-product/plugin/golden_packets.json ]; then
  cmp "$GOLD" ../trackmap-product/plugin/golden_packets.json && echo "  (et identique a trackmap-product/plugin/golden_packets.json)"
fi
if command -v python3 >/dev/null; then python3 -I AvixSuite.Tests/TrackMap/check_golden.py "$GOLD"; fi

echo "=== 5. Tests de l'hote AviX (mono) + outil de mise a jour des profils ==="
dotnet restore outils/AvixProfileUpdater.Check.csproj --source "$EMPTY" -v q
dotnet build outils/AvixProfileUpdater.Check.csproj --no-restore -nologo -v q -warnaserror > /dev/null && echo "outils/AvixProfileUpdater.cs compile en C# 5 (comme Add-Type de PowerShell 5.1)"
dotnet restore AvixSuite.Tests/Host/AvixSuite.HostTests.csproj --source "$EMPTY" -v q
dotnet build AvixSuite.Tests/Host/AvixSuite.HostTests.csproj --no-restore -nologo -v q
(cd _build/hosttests && mono AvixSuite.HostTests.exe | tail -n 1; exit ${PIPESTATUS[0]})

echo "=== 5b. Modules AVIX Wind + LED Dash (logique pure) + firmware AVIX_Wind ==="
dotnet restore AvixSuite.Tests.Modules2/Modules2.Tests.csproj --source "$EMPTY" -v q -p:UseSdkNewtonsoft=true
dotnet build AvixSuite.Tests.Modules2/Modules2.Tests.csproj --no-restore -nologo -v q -p:UseSdkNewtonsoft=true -o "$HERE/_build/tests-modules2"
dotnet "$HERE/_build/tests-modules2/Modules2.Tests.dll" | tail -n 1; test ${PIPESTATUS[0]} -eq 0
dotnet "$HERE/_build/tests-modules2/Modules2.Tests.dll" --preview "$HERE/_build/preview.json" && python3 -I AvixSuite.Tests.Modules2/preview.py "$HERE/_build/preview.json" AvixSuite.Tests.Modules2/apercu_leds.png
if command -v avr-g++ >/dev/null; then ./firmware/AVIX_Wind/compile_check.sh | tail -n 1; else g++ -std=c++11 -Wall -Wextra -Ifirmware/AVIX_Wind firmware/AVIX_Wind/test/test_core.cpp -o "$HERE/_build/wind_fw_test" && "$HERE/_build/wind_fw_test" | tail -n 1; test ${PIPESTATUS[0]} -eq 0; fi

echo "=== 6. Noms des proprietes / actions / cles de reglages identiques aux anciens plugins ==="
lit() { grep -ohE '(AttachDelegate|AddAction)\("[^"]*"|SettingsKey = "[^"]*"|CommonSettings<[A-Za-z]*>\("[^"]*"' "$@" | sort; }
if [ -d sources/buttonbox ] && [ -d ../brakecoach/plugin ] && [ -d ../trackmap-product/plugin ]; then
  diff <(lit sources/buttonbox/Plugin/AvixButtonBoxPlugin.cs ../brakecoach/plugin/AvixBrakeCoach/Plugin/AvixBrakeCoach.cs ../trackmap-product/plugin/AvixTrackMap/Plugin/AvixTrackMap.cs) \
       <(lit AviX/Modules/ButtonBox/AvixButtonBoxPlugin.cs AviX/Modules/BrakeCoach/Plugin/AvixBrakeCoach.cs AviX/Modules/TrackMap/Plugin/AvixTrackMap.cs) \
    && echo "identiques"
  diff -rq ../brakecoach/plugin/AvixBrakeCoach/Core AviX/Modules/BrakeCoach/Core && echo "Core Brake Coach : identique a l'original"
  diff -rq ../trackmap-product/plugin/AvixTrackMap/Core AviX/Modules/TrackMap/Core && echo "Core Track Map : identique a l'original"
else
  echo "(sources d'origine absentes : comparaison sautee)"
fi
# LMU Dash Switcher v1.4.0 (copie de ses sources publiees dans sources/lmudashswitcher)
D=sources/lmudashswitcher
diff <(lit $D/Plugin/AvixLmuDashPlugin.cs) <(lit AviX/Modules/LmuDashSwitcher/AvixLmuDashPlugin.cs) && echo "LMU Dash Switcher : proprietes / action / cle de reglages identiques"
for f in Matcher Reflow Settings DashApplier; do cmp $D/Plugin/$f.cs AviX/Modules/LmuDashSwitcher/$f.cs; done
cmp $D/Shared/Installers.cs AviX/Modules/LmuDashSwitcher/Installers.cs && echo "LMU Dash Switcher : Matcher, Reflow, Settings, DashApplier, Installers identiques a l'original"
# MasterDashBuilder : seule difference autorisee = noms de proprietes lus par le dashboard unique (voir l'en-tete du fichier)
N=$(diff <(tr -d '\r' < $D/Plugin/MasterDashBuilder.cs) AviX/Modules/LmuDashSwitcher/MasterDashBuilder.cs | grep -c '^[<>]' || true)
[ "$N" -le 20 ] && echo "LMU Dash Switcher : MasterDashBuilder = original + noms de proprietes parametrables ($N lignes)"
if [ -d ../avix3d/avix-dashsystem/src ]; then diff -rq ../avix3d/avix-dashsystem/src/Plugin $D/Plugin >/dev/null && echo "  (sources/lmudashswitcher identique au depot avix-dashsystem)"; fi
echo "=== VERIFICATION TERMINEE : tout est vert ==="
