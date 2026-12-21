#!/usr/bin/env bash

set_plist_string() {
  local plist="$1" key="$2" value="$3"
  /usr/libexec/PlistBuddy -c "Set $key $value" "$plist" 2>/dev/null || \
    /usr/libexec/PlistBuddy -c "Add $key string $value" "$plist"
}

build_tread_shred_ios_ipa() {
  local root_dir="$1"
  local archive_subdir="$2"
  local export_subdir="$3"
  local export_options_name="$4"
  local unity_log_name="$5"

  local unity_bin="${UNITY_BIN:-/Users/craig/Unity/Hub/Editor/6000.3.27f2/Unity.app/Contents/MacOS/Unity}"
  local ios_dir="$root_dir/Builds/iOSDevice"
  local archive_dir="$ios_dir/$archive_subdir"
  local archive_path="$archive_dir/TreadShred.xcarchive"
  local export_dir="$ios_dir/$export_subdir"
  local export_options="$ios_dir/$export_options_name"
  local ios_bundle_id="com.tgts.tanksvstank"

  mkdir -p "$root_dir/Logs" "$archive_dir" "$export_dir"
  "$unity_bin" -batchmode -quit -nographics -projectPath "$root_dir" \
    -executeMethod TankBuildAutomation.BuildIosFromCommandLine \
    -logFile "$root_dir/Logs/$unity_log_name"
  pod install --project-directory="$ios_dir"

  rm -rf "$archive_path" "$export_dir"/TreadShred.app "$export_dir"/TreadShred.ipa
  xcodebuild -workspace "$ios_dir/Unity-iPhone.xcworkspace" \
    -scheme Unity-iPhone -configuration Release -sdk iphoneos \
    -archivePath "$archive_path" archive

  cp "$root_dir/scripts/$export_options_name" "$export_options"
  set_plist_string "$export_options" ":teamID" "$TANK_TEAM_ID"
  set_plist_string "$export_options" ":signingStyle" "manual"
  if [[ -n "${TANK_CODE_SIGN_IDENTITY:-}" ]]; then
    set_plist_string "$export_options" ":signingCertificate" "$TANK_CODE_SIGN_IDENTITY"
  fi
  /usr/libexec/PlistBuddy -c "Print :provisioningProfiles" "$export_options" >/dev/null 2>&1 || \
    /usr/libexec/PlistBuddy -c "Add :provisioningProfiles dict" "$export_options"
  set_plist_string "$export_options" ":provisioningProfiles:${ios_bundle_id}" "$TANK_PROVISIONING_PROFILE_SPECIFIER"

  xcodebuild -exportArchive -archivePath "$archive_path" \
    -exportPath "$export_dir" -exportOptionsPlist "$export_options"

  mv "$export_dir"/*.ipa "$export_dir/TreadShred.ipa"
  echo "IPA=$export_dir/TreadShred.ipa"
}
