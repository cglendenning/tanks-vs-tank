#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$ROOT_DIR/scripts/lib-ios-build.sh"

: "${TANK_TEAM_ID:?Set TANK_TEAM_ID to the Apple Developer Team ID}"
: "${TANK_CODE_SIGN_IDENTITY:?Set TANK_CODE_SIGN_IDENTITY to the exact Apple Distribution certificate fingerprint}"
: "${TANK_PROVISIONING_PROFILE_SPECIFIER:?Set TANK_PROVISIONING_PROFILE_SPECIFIER to the App Store profile name or UUID}"

"$ROOT_DIR/scripts/spec-compliance-gate.sh"

build_tread_shred_ios_ipa \
  "$ROOT_DIR" \
  "archive-appstore" \
  "appstore" \
  "ExportOptions-AppStore.plist" \
  "tank-ios-appstore-unity.log"
