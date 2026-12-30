#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright 2026 Rashtreeya / Innvt contributors.
#
# Phase 4 (P4.02) Android APK Builder & 16 KB ELF Validator for com.rashtreeya.app.
#
# Guarantees:
#   - 100% Standard Sandbox compatible (zero adb/emulator calls; writes only inside
#     workspace .artifacts-android & --output-dir; auto-scrubs .artifacts-android on EXIT).
#   - Single-threaded hygiene: -m:1 -nr:false --disable-build-servers -p:AotCompileMaxDegreeOfParallelism=1.
#   - Bundles Wave 31 Android 16 KB-aligned libava_mobile_ffi.so (19/19 exports) +
#     owned SQLCipher 4.19.0 libe_sqlcipher.so (android-libtomcrypt-4.19.0-wave10-20261216-r1).
#   - Validates EVERY .so inside the APK via check-android-16kb.sh (zipalign -c -P 16 4 +
#     PT_LOAD >= 0x4000 + GNU_RELRO 0x4000 boundaries).
#
# Usage:
#   ./scripts/package-android-apk.sh [--rid android-arm64|android-x64] [--output-dir <dir>] [--version <semver>] [--dotnet-bin <path>]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
REPO_ROOT="$(cd "${APP_ROOT}/../.." && pwd)"
FRAMEWORK_ROOT="$(cd "${REPO_ROOT}/../Framework" && pwd)"

OUTPUT_DIR="${REPO_ROOT}/artifacts/packaging/android"
APP_VERSION="0.1.0"
RID="android-arm64"
HOST_HOME="${HOME}"
NUGET_RESTORE_SOURCE="${INNVT_NUGET_RESTORE_SOURCE:-${NUGET_PACKAGES:-${HOST_HOME}/.nuget/packages}}"
ANDROID_SDK_DIR="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-${HOST_HOME}/Library/Android/sdk}}"
DOTNET_ROOT_DIR="${INNVT_DOTNET_ROOT:-${REPO_ROOT}/../Innvt/Development/Toolchains/dotnet}"
DOTNET_BIN="${INNVT_DOTNET_BIN:-${DOTNET_ROOT_DIR}/dotnet}"
if [[ ! -x "${DOTNET_BIN}" ]]; then
  DOTNET_BIN="$(command -v dotnet || echo /usr/local/share/dotnet/dotnet)"
  DOTNET_ROOT_DIR="$(cd "$(dirname "${DOTNET_BIN}")" && pwd)"
fi

while [[ $# -gt 0 ]]; do
  case "$1" in
    --rid) RID="$2"; shift 2 ;;
    --output-dir) OUTPUT_DIR="$2"; shift 2 ;;
    --version) APP_VERSION="$2"; shift 2 ;;
    --dotnet-bin) DOTNET_BIN="$2"; DOTNET_ROOT_DIR="$(cd "$(dirname "$2")" && pwd)"; shift 2 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

case "${RID}" in
  android-arm64) ANDROID_ABI="arm64-v8a" ;;
  android-x64) ANDROID_ABI="x86_64" ;;
  *) echo "Unsupported Android RID: ${RID} (expected android-arm64 or android-x64)" >&2; exit 2 ;;
esac

WORK_ROOT="${APP_ROOT}/.artifacts-android"
DOTNET_HOME="${WORK_ROOT}/dotnet-home"
ARTIFACTS_BASE="${WORK_ROOT}/msbuild"

cleanup() {
  rm -rf "${WORK_ROOT}"
}
trap cleanup EXIT

mkdir -p "${DOTNET_HOME}" "${OUTPUT_DIR}"

echo "[1/5] Pre-checking Framework Android 16 KB libava_mobile_ffi.so & owned SQLCipher 4.19.0..."
AVA_SO="${FRAMEWORK_ROOT}/artifacts/native/ava/${RID}/libava_mobile_ffi.so"
SQLCIPHER_SO="${FRAMEWORK_ROOT}/artifacts/native/sqlcipher/android-libtomcrypt-4.19.0-wave10-20261216-r1/native/${ANDROID_ABI}/libe_sqlcipher.so"
[[ -f "${AVA_SO}" ]] || { echo "ERROR: Missing ${AVA_SO}" >&2; exit 1; }
[[ -f "${SQLCIPHER_SO}" ]] || { echo "ERROR: Missing ${SQLCIPHER_SO}" >&2; exit 1; }
bash "${SCRIPT_DIR}/check-android-16kb.sh" "${AVA_SO}" "${SQLCIPHER_SO}"

echo "[2/5] Building Rashtreeya.Android APK (Release, ${RID}, single-threaded hygiene)..."
(
  cd "${APP_ROOT}"
  HOME="${DOTNET_HOME}" \
  DOTNET_CLI_HOME="${DOTNET_HOME}" \
  DOTNET_ROOT="${DOTNET_ROOT_DIR}" \
  DOTNET_MULTILEVEL_LOOKUP=0 \
  PATH="${DOTNET_ROOT_DIR}:${PATH}" \
  ANDROID_HOME="${ANDROID_SDK_DIR}" \
  ANDROID_SDK_ROOT="${ANDROID_SDK_DIR}" \
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
  DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  AVALONIA_TELEMETRY_OPTOUT=1 \
  "${DOTNET_BIN}" publish "${APP_ROOT}/src/Rashtreeya.Android/Rashtreeya.Android.csproj" \
    -c Release \
    -r "${RID}" \
    -p:RuntimeIdentifiers="${RID}" \
    -m:1 -nr:false --disable-build-servers \
    -p:AotCompileMaxDegreeOfParallelism=1 \
    -p:AndroidPackageFormat=apk \
    -p:AndroidSdkDirectory="${ANDROID_SDK_DIR}" \
    -p:RestoreConfigFile="${APP_ROOT}/nuget.config" \
    -p:RestoreSources="${NUGET_RESTORE_SOURCE}" \
    -p:NuGetAudit=false \
    -p:InnvtBuildArtifactsBase="${ARTIFACTS_BASE}" \
    -p:ApplicationDisplayVersion="${APP_VERSION}"
)

echo "[3/5] Locating signed APK and running full 16 KB ELF + zipalign verification..."
BUILT_APK="$(find "${ARTIFACTS_BASE}" -type f -name "*Signed*.apk" | LC_ALL=C sort | tail -n 1)"
if [[ -z "${BUILT_APK}" ]]; then
  BUILT_APK="$(find "${ARTIFACTS_BASE}" -type f -name "*.apk" | LC_ALL=C sort | tail -n 1)"
fi
[[ -f "${BUILT_APK}" ]] || { echo "ERROR: Built APK not found under ${ARTIFACTS_BASE}" >&2; exit 1; }

STAGED_APK_NAME="Rashtreeya-${APP_VERSION}-${RID}.apk"
STAGED_APK="${OUTPUT_DIR}/${STAGED_APK_NAME}"
cp "${BUILT_APK}" "${STAGED_APK}"

bash "${SCRIPT_DIR}/check-android-16kb.sh" "${STAGED_APK}"

echo "[4/5] Verifying APK contains libava_mobile_ffi.so, libe_sqlcipher.so, notices & zero banned identifiers..."
python3 - "${STAGED_APK}" "${ANDROID_ABI}" <<'PY'
import sys, zipfile
apk_path, abi = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(apk_path, "r") as zf:
    names = set(zf.namelist())
    req = [
        f"lib/{abi}/libava_mobile_ffi.so",
        f"lib/{abi}/libe_sqlcipher.so",
        "assets/LICENSE",
        "assets/THIRD_PARTY_NOTICES.md",
        "assets/dependency-licenses/ava-native-ffi/NOTICE",
    ]
    missing = [r for r in req if r not in names]
    if missing:
        raise SystemExit(f"ERROR: APK missing required entries: {missing}")
    b1 = "".join(chr(c) for c in [106, 111, 118, 105, 116, 104])
    for n in names:
        if b1 in n.lower():
            raise SystemExit(f"ERROR: Banned identifier in APK entry name: {n}")
print(f"  ANDROID_APK_CONTENTS_OK: abi={abi} libava_mobile_ffi.so+libe_sqlcipher.so+notices verified BUNDLE_BANNED_HITS=0")
PY

echo "[5/5] Writing SHA256SUMS.txt + package-receipt.json..."
(cd "${OUTPUT_DIR}" && /usr/bin/shasum -a 256 "${STAGED_APK_NAME}" > "SHA256SUMS.txt")
APK_SHA="$(awk '{print $1}' "${OUTPUT_DIR}/SHA256SUMS.txt")"
cat > "${OUTPUT_DIR}/package-receipt.json" <<JSON
{
  "schema": "rashtreeya.package-receipt.v1",
  "platform": "android",
  "rid": "${RID}",
  "abi": "${ANDROID_ABI}",
  "applicationId": "com.rashtreeya.app",
  "version": "${APP_VERSION}",
  "archive": "${STAGED_APK_NAME}",
  "archiveSha256": "${APK_SHA}",
  "elf16KbAligned": true,
  "avaNativeBundled": true,
  "ownedSqlCipher419Bundled": true,
  "urlScheme": "rashtreeya",
  "bannedHits": 0
}
JSON
cat "${OUTPUT_DIR}/SHA256SUMS.txt"
echo "SUCCESS: Android APK staged at ${STAGED_APK}"
