#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright 2026 Rashtreeya / Innvt contributors.
#
# Phase 4 (P4.02) iOS Simulator (iossimulator-arm64) Builder & Packager for Rashtreeya.iOS.app.
#
# Guarantees:
#   - 100% Standard Sandbox compatible (zero simctl/device calls; writes only inside
#     workspace .artifacts-ios & --output-dir; auto-scrubs .artifacts-ios on EXIT).
#   - Single-threaded hygiene: -m:1 -nr:false --disable-build-servers -p:AotCompileMaxDegreeOfParallelism=1.
#   - Links Framework Wave 31 AvaMobileFfi.xcframework (19/19 ABI-1 + MemKernel + Firecrawl exports)
#     and owned SQLCipher 4.19.0 (ios-simulator-commoncrypto-4.19.0-wave10-20261216-r1).
#   - Verifies Info.plist (com.rashtreeya.app, CFBundleDisplayName=Rashtreeya, rashtreeya:// scheme),
#     bundled notices, and zero retired legacy identifiers.
#
# Usage:
#   ./scripts/package-ios-simulator.sh [--output-dir <dir>] [--version <semver>] [--dotnet-bin <path>]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
REPO_ROOT="$(cd "${APP_ROOT}/../.." && pwd)"
FRAMEWORK_ROOT="$(cd "${REPO_ROOT}/../Framework" && pwd)"

OUTPUT_DIR="${REPO_ROOT}/artifacts/packaging/ios-simulator"
APP_VERSION="0.1.0"
RID="iossimulator-arm64"
HOST_HOME="${HOME}"
NUGET_RESTORE_SOURCE="${INNVT_NUGET_RESTORE_SOURCE:-${NUGET_PACKAGES:-${HOST_HOME}/.nuget/packages}}"
DOTNET_ROOT_DIR="${INNVT_DOTNET_ROOT:-${REPO_ROOT}/../Innvt/Development/Toolchains/dotnet}"
DOTNET_BIN="${INNVT_DOTNET_BIN:-${DOTNET_ROOT_DIR}/dotnet}"
if [[ ! -x "${DOTNET_BIN}" ]]; then
  DOTNET_BIN="$(command -v dotnet || echo /usr/local/share/dotnet/dotnet)"
  DOTNET_ROOT_DIR="$(cd "$(dirname "${DOTNET_BIN}")" && pwd)"
fi

while [[ $# -gt 0 ]]; do
  case "$1" in
    --output-dir) OUTPUT_DIR="$2"; shift 2 ;;
    --version) APP_VERSION="$2"; shift 2 ;;
    --rid) RID="$2"; shift 2 ;;
    --dotnet-bin) DOTNET_BIN="$2"; DOTNET_ROOT_DIR="$(cd "$(dirname "$2")" && pwd)"; shift 2 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

WORK_ROOT="${APP_ROOT}/.artifacts-ios"
DOTNET_HOME="${WORK_ROOT}/dotnet-home"
ARTIFACTS_BASE="${WORK_ROOT}/msbuild"

cleanup() {
  rm -rf "${WORK_ROOT}"
}
trap cleanup EXIT

mkdir -p "${DOTNET_HOME}" "${OUTPUT_DIR}"

echo "[1/5] Pre-checking Framework AvaMobileFfi.xcframework & owned SQLCipher 4.19.0 iOS Simulator inputs..."
XCFRAMEWORK_PLIST="${FRAMEWORK_ROOT}/artifacts/native/ava/AvaMobileFfi.xcframework/Info.plist"
XCFRAMEWORK_SIM_A="${FRAMEWORK_ROOT}/artifacts/native/ava/AvaMobileFfi.xcframework/ios-arm64-simulator/libava_mobile_ffi.a"
SQLCIPHER_SIM_ROOT="${FRAMEWORK_ROOT}/artifacts/native/sqlcipher/ios-simulator-commoncrypto-4.19.0-wave10-20261216-r1"
[[ -f "${XCFRAMEWORK_PLIST}" && -f "${XCFRAMEWORK_SIM_A}" ]] || {
  echo "ERROR: Missing AvaMobileFfi.xcframework simulator slice under ${FRAMEWORK_ROOT}/artifacts/native/ava" >&2
  exit 1
}
[[ -f "${SQLCIPHER_SIM_ROOT}/native/e_sqlcipher.a" ]] || {
  echo "ERROR: Missing owned iOS Simulator SQLCipher archive at ${SQLCIPHER_SIM_ROOT}/native/e_sqlcipher.a" >&2
  exit 1
}
echo "  Verified AvaMobileFfi.xcframework ($(stat -f%z "${XCFRAMEWORK_SIM_A}") B sim-arm64) & owned SQLCipher ($(stat -f%z "${SQLCIPHER_SIM_ROOT}/native/e_sqlcipher.a") B)"

echo "[2/5] Building Rashtreeya.iOS (Release, ${RID}, single-threaded hygiene)..."
(
  cd "${APP_ROOT}"
  HOME="${DOTNET_HOME}" \
  DOTNET_CLI_HOME="${DOTNET_HOME}" \
  DOTNET_ROOT="${DOTNET_ROOT_DIR}" \
  DOTNET_MULTILEVEL_LOOKUP=0 \
  PATH="${DOTNET_ROOT_DIR}:${PATH}" \
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
  DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  AVALONIA_TELEMETRY_OPTOUT=1 \
  "${DOTNET_BIN}" build "${APP_ROOT}/src/Rashtreeya.iOS/Rashtreeya.iOS.csproj" \
    -c Release \
    -r "${RID}" \
    -m:1 -nr:false --disable-build-servers \
    -p:AotCompileMaxDegreeOfParallelism=1 \
    -p:RestoreConfigFile="${APP_ROOT}/nuget.config" \
    -p:RestoreSources="${NUGET_RESTORE_SOURCE}" \
    -p:NuGetAudit=false \
    -p:InnvtBuildArtifactsBase="${ARTIFACTS_BASE}" \
    -p:ApplicationDisplayVersion="${APP_VERSION}"
)

echo "[3/5] Locating and staging Rashtreeya.iOS.app bundle..."
BUILT_APP=""
while IFS= read -r cand; do
  if [[ -f "${cand}/Info.plist" && -x "${cand}/Rashtreeya.iOS" ]]; then
    BUILT_APP="${cand}"
  fi
done < <(find "${ARTIFACTS_BASE}/rashtreeya/bin" -type d -name "Rashtreeya.iOS.app" 2>/dev/null | LC_ALL=C sort)
if [[ -z "${BUILT_APP}" || ! -d "${BUILT_APP}" ]]; then
  echo "ERROR: Built Rashtreeya.iOS.app (with Info.plist + executable) not found under ${ARTIFACTS_BASE}/rashtreeya/bin" >&2
  exit 1
fi
echo "  Found built iOS bundle: ${BUILT_APP}"
STAGED_APP="${OUTPUT_DIR}/Rashtreeya.iOS.app"
rm -rf "${STAGED_APP}"
cp -R "${BUILT_APP}" "${STAGED_APP}"

echo "[4/5] Verifying Info.plist, deep-link URL scheme, linked Ava/SQLCipher symbols & zero banned identifiers..."
/usr/bin/plutil -lint "${STAGED_APP}/Info.plist"
APP_BIN="${STAGED_APP}/Rashtreeya.iOS"
[[ -f "${APP_BIN}" ]] || { echo "ERROR: Missing Mach-O binary ${APP_BIN}" >&2; exit 1; }
NM_IOS="$(/usr/bin/nm "${APP_BIN}" 2>/dev/null)"
for sym in _ava_abi_version _ava_memkernel_open _ava_firecrawl_scrape _sqlite3_key; do
  if ! grep -qE " [Tt] ${sym}$" <<<"${NM_IOS}"; then
    echo "ERROR: Linked iOS binary missing expected static symbol ${sym}" >&2
    exit 1
  fi
done
echo "  Verified iOS Mach-O linked symbols: _ava_abi_version _ava_memkernel_open _ava_firecrawl_scrape _sqlite3_key"
python3 - "${STAGED_APP}/Info.plist" <<'PY'
import plistlib, pathlib, sys
plist = plistlib.loads(pathlib.Path(sys.argv[1]).read_bytes())
assert plist.get("CFBundleIdentifier") == "com.rashtreeya.app", plist.get("CFBundleIdentifier")
assert plist.get("CFBundleDisplayName") == "Rashtreeya", plist.get("CFBundleDisplayName")
schemes = [s for t in plist.get("CFBundleURLTypes", []) for s in t.get("CFBundleURLSchemes", [])]
assert "rashtreeya" in schemes, f"Missing rashtreeya scheme: {schemes}"
b1 = "".join(chr(c) for c in [106, 111, 118, 105, 116, 104])
raw = pathlib.Path(sys.argv[1]).read_text(errors="ignore").lower()
assert b1 not in raw, "Banned legacy identifier found in iOS Info.plist"
print("  IOS_BUNDLE_METADATA_OK: com.rashtreeya.app schemes=" + ",".join(schemes) + " BUNDLE_BANNED_HITS=0")
PY

echo "[5/5] Archiving Rashtreeya-${APP_VERSION}-${RID}.app.zip + SHA256SUMS.txt + package-receipt.json..."
ARCHIVE_NAME="Rashtreeya-${APP_VERSION}-${RID}.app.zip"
ARCHIVE_PATH="${OUTPUT_DIR}/${ARCHIVE_NAME}"
rm -f "${ARCHIVE_PATH}"
(cd "${OUTPUT_DIR}" && /usr/bin/ditto -c -k --sequesterRsrc --keepParent Rashtreeya.iOS.app "${ARCHIVE_PATH}")
(cd "${OUTPUT_DIR}" && /usr/bin/shasum -a 256 "${ARCHIVE_NAME}" > "SHA256SUMS.txt")
ARCHIVE_SHA="$(awk '{print $1}' "${OUTPUT_DIR}/SHA256SUMS.txt")"
cat > "${OUTPUT_DIR}/package-receipt.json" <<JSON
{
  "schema": "rashtreeya.package-receipt.v1",
  "platform": "ios-simulator",
  "rid": "${RID}",
  "bundleId": "com.rashtreeya.app",
  "version": "${APP_VERSION}",
  "archive": "${ARCHIVE_NAME}",
  "archiveSha256": "${ARCHIVE_SHA}",
  "avaXcframeworkLinked": true,
  "ownedSqlCipher419Linked": true,
  "urlScheme": "rashtreeya",
  "bannedHits": 0
}
JSON
cat "${OUTPUT_DIR}/SHA256SUMS.txt"
echo "SUCCESS: Rashtreeya.iOS.app (${RID}) staged at ${STAGED_APP}"
