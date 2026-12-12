#!/usr/bin/env bash
set -euo pipefail
sdk=${ANDROID_SDK_ROOT:-$ANDROID_HOME}
export PATH="$sdk/platform-tools:$sdk/emulator:$sdk/cmdline-tools/latest/bin:$PATH"
export ANDROID_USER_HOME="$RUNNER_TEMP/echo-android"
export ANDROID_AVD_HOME="$ANDROID_USER_HOME/avd"
image='system-images;android-35;google_apis;x86_64'
mkdir -p native-evidence "$ANDROID_AVD_HOME"
sudo chmod 666 /dev/kvm
sudo apt-get update -qq
sudo apt-get install -y tesseract-ocr libxkbcommon-x11-0 libxcb-cursor0 libnss3 libpulse0 libgl1
sdkmanager "$image" 'emulator' </dev/null
avd="$ANDROID_AVD_HOME/echo-qa.avd"
echo no | avdmanager create avd -n echo-qa -k "$image" -d pixel_4 -p "$avd"
test -s "$avd/config.ini"
printf 'avd.ini.encoding=UTF-8\npath=%s\ntarget=android-35\n' "$avd" >"$ANDROID_AVD_HOME/echo-qa.ini"
emulator -list-avds | grep -Fx echo-qa
adb start-server
emulator -accel-check
emulator -avd echo-qa -no-window -gpu swiftshader -memory 3072 -partition-size 2048 -no-snapshot -no-audio -no-boot-anim >native-evidence/emulator.log 2>&1 &
emulator_pid=$!
trap 'adb emu kill >/dev/null 2>&1 || true' EXIT
for i in {1..120}; do
  if adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r' | grep -qx 1; then break; fi
  if ! kill -0 "$emulator_pid" 2>/dev/null || ((i==120)); then tail -40 native-evidence/emulator.log;exit 1;fi
  sleep 3
done
adb shell wm size 1080x1920
adb shell settings put system accelerometer_rotation 0
adb shell settings put system user_rotation 1
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell input keyevent KEYCODE_WAKEUP
adb shell wm dismiss-keyguard
adb install "$RUNNER_TEMP/EchoHeist.apk"
pkg=com.complexsource.echoheist
activity=$(adb shell cmd package resolve-activity --brief "$pkg" | tr -d '\r' | tail -1)
[[ "$activity" == "$pkg/"* ]]
launch(){ adb shell am start -W -n "$activity"; }
screen(){
  local label=$1 pattern=$2
  for i in {1..36}; do
    adb exec-out screencap -p >"native-evidence/$label.png"
    tesseract "native-evidence/$label.png" stdout --psm 11 2>/dev/null >"native-evidence/$label.txt"
    if grep -qi 'Viewing full screen' "native-evidence/$label.txt"; then
      adb shell input tap 1483 520
      sleep 1
      continue
    fi
    if grep -Ei "$pattern" "native-evidence/$label.txt"; then return 0; fi
    sleep 2
  done
  cat "native-evidence/$label.txt"
  adb logcat -b crash -d -t 180 >native-evidence/crash.txt
  adb logcat -d -s Unity AndroidRuntime ActivityTaskManager >native-evidence/player.txt
  tail -25 native-evidence/crash.txt
  return 1
}
tap(){ adb shell input tap "$((960+($1-836)*1080/941))" "$((540+($2-470)*1080/941))"; sleep 1; }
launch;screen age 'HOW OLD|Age in years'
tap 805 492
adb shell input text 26
adb shell input keyevent KEYCODE_ENTER
sleep 1
tap 836 685;screen welcome 'Choose how|AS A GUEST'
tap 550 645;screen profile 'CONTINUE SOLO|RECHECK CONNECTION|Could not reach registration|profiles are paused'
tap 1110 637;screen home 'DAILY|LOCKER|Guest progress stays'
adb shell am force-stop "$pkg"
launch;screen returning 'DAILY|LOCKER|Guest progress stays'
tap 370 625;screen campaign 'LIVES|TRAINING|MOVE|JUMP|SKIP|CRYSTAL|RESUME'
echo 'PASS Android ARM64 APK, manual age entry, guest choice, repeat launch and campaign'
