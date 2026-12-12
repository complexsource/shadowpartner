#!/usr/bin/env bash
set -euo pipefail
device=$1
tools_dir="$RUNNER_TEMP/echo-input"
mkdir -p "$tools_dir" native-evidence
curl -fsSL --retry 3 --max-time 100 https://github.com/facebook/idb/releases/download/v1.1.8/idb-companion.universal.tar.gz -o "$tools_dir/cli.tgz"
printf '%s  %s\n' '3b72cc6a9a5b1a22a188205a84090d3a294347a846180efd755cf1a3c848e3e7' "$tools_dir/cli.tgz" | shasum -a 256 --check
tar -xzf "$tools_dir/cli.tgz" -C "$tools_dir"
companion="$tools_dir/idb-companion.universal/bin/idb_companion"
test -x "$companion"
python3 -m venv "$tools_dir/python"
"$tools_dir/python/bin/pip" -q install 'fb-idb==1.1.7' 'protobuf==3.20.3'
input(){ "$tools_dir/python/bin/idb" --companion-path "$companion" ui "$@" --udid "$device"; }
xcrun --sdk macosx swiftc tests/native/ScreenText.swift -o "$tools_dir/screen-text"
observe(){
  local name=$1 terms=$2 screenshot="native-evidence/$1.png"
  for attempt in {1..18}; do
    xcrun simctl io "$device" screenshot "$tools_dir/capture.png" 2>/dev/null
    mv "$tools_dir/capture.png" "$screenshot"
    if point=$("$tools_dir/screen-text" "$screenshot" "$terms"); then echo "Observed $name ($point)";return;fi
    sleep 1
  done
  echo "Missing screen text: $name ($terms)" >&2;return 1
}
tap_text(){
  observe "$1" "$2"
  read -r x y <<<"$point"
  input tap "$x" "$y" --duration 0.15
  sleep 1
}
tap_game(){
  # The target is a landscape-left iPhone 17 Pro. Coordinates are the centre
  # of the same Unity buttons used in the Android and XCTest smoke tests.
  # Unity fits menus inside the safe area, above the 21-point home indicator.
  local safe_height=$((402 - 21))
  local landscape_x=$((437 + ($1 - 836) * safe_height / 941))
  local landscape_y=$(($2 * safe_height / 941))
  input tap "$((402-landscape_y))" "$landscape_x" --duration 0.15
}
pkg=com.complexsource.echoheist
xcrun simctl launch "$device" "$pkg"
tap_text age 'enter your age'
observe input 'cancel'
input text 26
# The hardware input hides the simulator's on-screen number pad and moves the
# alert. Wait for the value in the relocated field before locating Done.
observe typed '26'
observe entered 'cancel'
read -r x y <<<"$point"
# UIKit puts Done directly across from Cancel in this two-button alert.
input tap "$x" "$((874-y))" --duration 0.15
observe submit 'continue'
tap_game 836 688
observe welcome 'choose how|connect your google'
tap_game 550 652
observe guest 'continue solo|recheck connection|could not reach registration|profiles are paused'
tap_game 1110 637
observe home 'daily heist|locker'
xcrun simctl terminate "$device" "$pkg"
xcrun simctl launch "$device" "$pkg"
observe returning 'daily heist|locker'
tap_game 370 625
observe campaign 'crystal|lives|training|skip|left stick'
echo 'PASS iPhone native input, age entry, guest choice, remembered profile and campaign'
