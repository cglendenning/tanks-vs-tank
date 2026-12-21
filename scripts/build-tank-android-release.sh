#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
mkdir -p "$ROOT_DIR/Logs"
UNITY_BIN="${UNITY_BIN:-/Users/craig/Unity/Hub/Editor/6000.3.27f2/Unity.app/Contents/MacOS/Unity}"

: "${TREAD_SHRED_ANDROID_KEYSTORE:?Set the Android upload keystore path}"
: "${TREAD_SHRED_ANDROID_KEY_ALIAS:?Set the Android upload key alias}"
: "${TREAD_SHRED_ANDROID_KEYSTORE_PASSWORD:?Set the Android upload keystore password}"
: "${TREAD_SHRED_ANDROID_KEY_PASSWORD:?Set the Android upload key password}"
: "${TREAD_SHRED_TENJIN_SDK_KEY:?Set the Tenjin SDK key, tenjinSdkKey in ~/keys/tread-shred-key.properties: without it no Android install is attributed}"

"$ROOT_DIR/scripts/spec-compliance-gate.sh"

export TREAD_SHRED_ANDROID_RELEASE=1
mkdir -p "$ROOT_DIR/Builds/Android"
"$UNITY_BIN" -batchmode -quit -nographics -projectPath "$ROOT_DIR" \
  -executeMethod TankBuildAutomation.BuildAndroidBundleFromCommandLine \
  -logFile "$ROOT_DIR/Logs/tank-android-release-unity.log"

AAB="$ROOT_DIR/Builds/Android/TreadShred.aab"
if ! unzip -p "$AAB" base/manifest/AndroidManifest.xml | strings | grep -qF "$TREAD_SHRED_TENJIN_SDK_KEY"; then
  echo "Release blocked: $AAB does not carry Tenjin's SDK key in its manifest." >&2
  exit 1
fi
echo "Tenjin SDK key verified in the bundle's manifest"
echo "AAB=$AAB"
