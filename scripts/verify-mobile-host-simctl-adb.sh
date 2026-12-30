#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright 2026 Rashtreeya / Innvt contributors.
#
# Staged Host-Boundary Verification Script for Project Coordinator (P4.02).
#
# Non-Destructive Zero-Prompt Boundary:
#   - Executed ONLY by Project Coordinator outside the engineer sandbox when verifying
#     built iOS Simulator (.app) and Android Emulator (.apk) artifacts.
#   - STRICTLY NON-DESTRUCTIVE: uses `xcrun simctl install` and `adb install -r` ONLY
#     (NEVER calls `adb shell pm uninstall`, `adb shell pm clear`, `simctl uninstall`, or `simctl erase`).
#
# Usage:
#   ./scripts/verify-mobile-host-simctl-adb.sh [--ios-only | --android-only]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
REPO_ROOT="$(cd "${APP_ROOT}/../.." && pwd)"

IOS_APP="${REPO_ROOT}/artifacts/packaging/ios-simulator/Rashtreeya.iOS.app"
ANDROID_APK="${REPO_ROOT}/artifacts/packaging/android/Rashtreeya-0.1.0-android-arm64.apk"
EVIDENCE_DIR="${REPO_ROOT}/artifacts/packaging/mobile-host-verification"
BUNDLE_ID="com.rashtreeya.app"
DEEP_LINK="rashtreeya://concept/finance-commission-horizontal-devolution?lang=ml&ref=ministersofstate&schema=Innvt.CivicConcepts.v1"

RUN_IOS=1
RUN_ANDROID=1
for arg in "$@"; do
  case "$arg" in
    --ios-only) RUN_ANDROID=0 ;;
    --android-only) RUN_IOS=0 ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done

mkdir -p "${EVIDENCE_DIR}"

if [[ "${RUN_IOS}" -eq 1 ]]; then
  echo "=== [iOS Simulator] Non-destructive install, launch, deep-link & screenshot ==="
  [[ -d "${IOS_APP}" ]] || { echo "ERROR: Missing staged iOS Simulator app: ${IOS_APP}" >&2; exit 1; }
  if ! xcrun simctl list devices booted | grep -q "(Booted)"; then
    echo "ERROR: No booted iOS Simulator found. Boot an iPhone simulator first." >&2
    exit 1
  fi
  xcrun simctl install booted "${IOS_APP}"
  xcrun simctl launch booted "${BUNDLE_ID}"
  sleep 3
  xcrun simctl io booted screenshot "${EVIDENCE_DIR}/ios-cold-launch.png"
  xcrun simctl openurl booted "${DEEP_LINK}"
  sleep 2
  xcrun simctl io booted screenshot "${EVIDENCE_DIR}/ios-deeplink-codex.png"
  echo "IOS_SIMCTL_VERIFY_OK: ${EVIDENCE_DIR}/ios-cold-launch.png + ios-deeplink-codex.png"
fi

if [[ "${RUN_ANDROID}" -eq 1 ]]; then
  echo "=== [Android Emulator] Non-destructive install (-r), launch, deep-link & screenshot ==="
  [[ -f "${ANDROID_APK}" ]] || { echo "ERROR: Missing staged Android APK: ${ANDROID_APK}" >&2; exit 1; }
  ADB_BIN="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-${HOME}/Library/Android/sdk}}/platform-tools/adb"
  [[ -x "${ADB_BIN}" ]] || ADB_BIN="$(command -v adb)"
  if ! "${ADB_BIN}" devices | awk 'NR>1 && $2=="device"{found=1} END{exit !found}'; then
    echo "ERROR: No connected Android emulator/device found in 'adb devices'." >&2
    exit 1
  fi
  "${ADB_BIN}" install -r "${ANDROID_APK}"
  "${ADB_BIN}" shell am start -n "${BUNDLE_ID}/crc64.MainActivity" 2>/dev/null || \
    "${ADB_BIN}" shell monkey -p "${BUNDLE_ID}" -c android.intent.category.LAUNCHER 1
  sleep 4
  "${ADB_BIN}" shell pidof "${BUNDLE_ID}" >/dev/null
  "${ADB_BIN}" exec-out screencap -p > "${EVIDENCE_DIR}/android-cold-launch.png"
  "${ADB_BIN}" shell am start -a android.intent.action.VIEW -d "${DEEP_LINK}" "${BUNDLE_ID}"
  sleep 2
  "${ADB_BIN}" exec-out screencap -p > "${EVIDENCE_DIR}/android-deeplink-codex.png"
  echo "ANDROID_ADB_VERIFY_OK: ${EVIDENCE_DIR}/android-cold-launch.png + android-deeplink-codex.png"
fi
