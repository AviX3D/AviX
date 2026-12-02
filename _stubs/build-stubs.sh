#!/usr/bin/env bash
# Compile les stubs (verification uniquement). Necessite: dotnet SDK 8 + mono-devel (references net48).
set -e
cd "$(dirname "$0")"
EMPTY=$(mktemp -d)
mkdir -p bin
# Newtonsoft.Json net4x (paquet apt libnewtonsoft-json-cil-dev) pour compiler le plugin hors-ligne
[ -f bin/Newtonsoft.Json.dll ] || cp /usr/lib/cli/Newtonsoft.Json-5.0/Newtonsoft.Json.dll bin/
for p in SimHub.Logging GameReaderCommon PresentationCore PresentationFramework SimHub.Plugins; do
  dotnet restore $p/$p.csproj --source "$EMPTY" -v q
  dotnet build $p/$p.csproj --no-restore -v q -nologo
done
