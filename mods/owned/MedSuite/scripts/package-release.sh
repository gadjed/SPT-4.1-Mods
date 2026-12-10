#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
MOD_NAME="MedSuite"
MOD_VERSION="1.3.0"
DIST="$ROOT/Dist"
STAGE="$DIST/stage"
ZIP_NAME="${MOD_NAME}-${MOD_VERSION}.zip"

CLIENT_DLL="$ROOT/Build/BepInEx/plugins/MedSuite.Client.dll"
SERVER_DIR="$ROOT/Build/SPT_Runtime/user/mods/MedSuite"

if [[ ! -f "$CLIENT_DLL" ]]; then
  echo "Missing client DLL. Build Client first." >&2
  exit 1
fi
if [[ ! -f "$SERVER_DIR/MedSuite.dll" ]]; then
  echo "Missing server DLL. Build Server first." >&2
  exit 1
fi

rm -rf "$DIST"
mkdir -p "$STAGE/BepInEx/plugins"
mkdir -p "$STAGE/SPT_Runtime/user/mods/MedSuite"

cp "$CLIENT_DLL" "$STAGE/BepInEx/plugins/"
cp -R "$SERVER_DIR/." "$STAGE/SPT_Runtime/user/mods/MedSuite/"

(
  cd "$STAGE"
  zip -r "$DIST/$ZIP_NAME" BepInEx SPT_Runtime >/dev/null
)

echo "Created $DIST/$ZIP_NAME"
unzip -l "$DIST/$ZIP_NAME"
