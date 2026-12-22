#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$ROOT_DIR/scripts/lib-ios-build.sh"
UNITY_BIN="${UNITY_BIN:-/Users/craig/Unity/Hub/Editor/6000.3.27f2/Unity.app/Contents/MacOS/Unity}"

: "${TANK_TEAM_ID:?Set TANK_TEAM_ID to the Apple Developer Team ID}"
: "${TANK_PROVISIONING_PROFILE_SPECIFIER:?Set TANK_PROVISIONING_PROFILE_SPECIFIER to the Ad Hoc profile name or UUID}"

mkdir -p "$ROOT_DIR/Logs"
"$UNITY_BIN" -batchmode -quit -nographics -projectPath "$ROOT_DIR" \
  -executeMethod TankBuildAutomation.BuildIosFromCommandLine \
  -logFile "$ROOT_DIR/Logs/tank-ios-release-unity.log"

export_tread_shred_ios_ipa \
  "$ROOT_DIR" \
  "archive" \
  "ota" \
  "ExportOptions-AdHoc.plist"
