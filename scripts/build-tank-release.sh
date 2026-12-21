#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$ROOT_DIR/scripts/lib-ios-build.sh"

: "${TANK_TEAM_ID:?Set TANK_TEAM_ID to the Apple Developer Team ID}"
: "${TANK_PROVISIONING_PROFILE_SPECIFIER:?Set TANK_PROVISIONING_PROFILE_SPECIFIER to the Ad Hoc profile name or UUID}"

build_tread_shred_ios_ipa \
  "$ROOT_DIR" \
  "archive" \
  "ota" \
  "ExportOptions-AdHoc.plist" \
  "tank-ios-release-unity.log"
