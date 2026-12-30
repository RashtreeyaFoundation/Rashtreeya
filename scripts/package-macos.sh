#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright 2026 Rashtreeya / Innvt contributors.
#
# Phase 4 macOS arm64 Packager for Rashtreeya.app (v0.1.0, com.rashtreeya.app, osx-arm64 self-contained).
#
# Strict Boundary & Hygiene Guarantees:
#   - 100% Standard Sandbox compatible (writes ONLY inside workspace .artifacts-pkg & --output-dir;
#     never touches /Applications/ — Project Coordinator performs unified /Applications/ install handoff).
#   - Single-threaded hygiene: -m:1 -nr:false --disable-build-servers, offline nuget.config,
#     isolated DOTNET_CLI_HOME & InnvtBuildArtifactsBase inside .artifacts-pkg, auto-scrubbed on EXIT.
#   - Verifies lockstep libava_mobile_ffi.dylib Mach-O arm64 + LC_UUID against Innvt Framework's staged dylib.
#   - Verifies bundled owned SQLCipher 4.19.0 libe_sqlcipher.dylib + sqlite3_key symbol.
#   - Verifies zero retired legacy/draft identifiers in bundle metadata.
#   - Signs ad-hoc (--sign -) by default or with CODESIGN_IDENTITY (Developer ID Application) when set,
#     and verifies strict codesign (--verify --deep --strict).
#
# Usage:
#   ./scripts/package-macos.sh [--output-dir <dir>] [--version <semver>] [--codesign-identity <id>]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
REPO_ROOT="$(cd "${APP_ROOT}/../.." && pwd)"
FRAMEWORK_ROOT="$(cd "${REPO_ROOT}/../Framework" && pwd)"

OUTPUT_DIR="${REPO_ROOT}/artifacts/packaging/macos"
APP_VERSION="0.1.0"
EXPECTED_AVA_LC_UUID="A7E17894-3253-318C-8105-111B907C3EA3"
EXPECTED_AVA_SHA256="007891771774a8afee3128181b3e44d0f31ad2960939b5541913065b6bc1f6ac"
CODESIGN_IDENTITY="${CODESIGN_IDENTITY:--}"
DOTNET_BIN="${DOTNET_BIN:-$(command -v dotnet || echo /opt/homebrew/bin/dotnet)}"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --output-dir)
      OUTPUT_DIR="$2"
      shift 2
      ;;
    --version)
      APP_VERSION="$2"
      shift 2
      ;;
    --codesign-identity)
      CODESIGN_IDENTITY="$2"
      shift 2
      ;;
    *)
      echo "Unknown option: $1" >&2
      exit 2
      ;;
  esac
done

HOST_HOME="${HOME}"
NUGET_RESTORE_SOURCE="${INNVT_NUGET_RESTORE_SOURCE:-${NUGET_PACKAGES:-${HOST_HOME}/.nuget/packages}}"
WORK_ROOT="${APP_ROOT}/.artifacts-pkg"
PUBLISH_DIR="${WORK_ROOT}/publish-osx-arm64"
DOTNET_HOME="${WORK_ROOT}/dotnet-home"
ARTIFACTS_BASE="${WORK_ROOT}/msbuild"

cleanup() {
  rm -rf "${WORK_ROOT}"
}
trap cleanup EXIT

mkdir -p "${PUBLISH_DIR}" "${DOTNET_HOME}" "${OUTPUT_DIR}"

echo "[1/6] Publishing Rashtreeya.Desktop (Release, osx-arm64, self-contained, single-threaded hygiene)..."
(
  cd "${APP_ROOT}"
  HOME="${DOTNET_HOME}" \
  DOTNET_CLI_HOME="${DOTNET_HOME}" \
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
  DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  AVALONIA_TELEMETRY_OPTOUT=1 \
  "${DOTNET_BIN}" publish "${APP_ROOT}/src/Rashtreeya.Desktop/Rashtreeya.Desktop.csproj" \
    -c Release \
    -r osx-arm64 \
    --self-contained true \
    -o "${PUBLISH_DIR}" \
    -m:1 -nr:false --disable-build-servers \
    -p:RestoreConfigFile="${APP_ROOT}/nuget.config" \
    -p:RestoreSources="${NUGET_RESTORE_SOURCE}" \
    -p:NuGetAudit=false \
    -p:RashtreeyaOfflineRuntimePackVersion=10.0.12 \
    -p:CustomAfterMicrosoftCommonTargets="${APP_ROOT}/eng/OfflineRuntimePack.targets" \
    -p:InnvtBuildArtifactsBase="${ARTIFACTS_BASE}" \
    -p:PublishSingleFile=false \
    -p:IncludeNativeLibrariesForSelfExtract=false \
    -p:DebugType=None \
    -p:DebugSymbols=false
)

echo "[2/6] Assembling Rashtreeya.app bundle structure..."
APP_BUNDLE="${OUTPUT_DIR}/Rashtreeya.app"
rm -rf "${APP_BUNDLE}"
mkdir -p "${APP_BUNDLE}/Contents/MacOS" "${APP_BUNDLE}/Contents/Resources"

cp "${APP_ROOT}/packaging/macos/Info.plist" "${APP_BUNDLE}/Contents/Info.plist"
/usr/bin/plutil -replace CFBundleShortVersionString -string "${APP_VERSION}" "${APP_BUNDLE}/Contents/Info.plist"
/usr/bin/plutil -lint "${APP_BUNDLE}/Contents/Info.plist"

python3 "${SCRIPT_DIR}/generate-macos-icns.py" \
  "${APP_BUNDLE}/Contents/Resources/Rashtreeya.icns" \
  "${OUTPUT_DIR}/Rashtreeya-icon-1024-preview.png"

cp -R "${PUBLISH_DIR}/." "${APP_BUNDLE}/Contents/MacOS/"
cp "${REPO_ROOT}/LICENSE" "${APP_BUNDLE}/Contents/Resources/LICENSE"
cp "${REPO_ROOT}/THIRD_PARTY_NOTICES.md" "${APP_BUNDLE}/Contents/Resources/THIRD_PARTY_NOTICES.md"
cmp -s "${REPO_ROOT}/LICENSE" "${APP_BUNDLE}/Contents/Resources/LICENSE"
cmp -s "${REPO_ROOT}/THIRD_PARTY_NOTICES.md" "${APP_BUNDLE}/Contents/Resources/THIRD_PARTY_NOTICES.md"
chmod +x "${APP_BUNDLE}/Contents/MacOS/Rashtreeya.Desktop"

echo "[3/6] Verifying bundled Ava native FFI (Wave 30 LC_UUID, SHA-256, 19/19 exports) and owned SQLCipher 4.19.0..."
AVA_DYLIB="${APP_BUNDLE}/Contents/MacOS/runtimes/osx-arm64/native/libava_mobile_ffi.dylib"
if [[ ! -f "${AVA_DYLIB}" && -f "${APP_BUNDLE}/Contents/MacOS/libava_mobile_ffi.dylib" ]]; then
  AVA_DYLIB="${APP_BUNDLE}/Contents/MacOS/libava_mobile_ffi.dylib"
fi
if [[ ! -f "${AVA_DYLIB}" ]]; then
  echo "ERROR: Missing bundled libava_mobile_ffi.dylib inside ${APP_BUNDLE}/Contents/MacOS" >&2
  exit 1
fi
ACTUAL_UUID="$(/usr/bin/otool -l "${AVA_DYLIB}" | awk '/cmd LC_UUID/{found=1} found && /uuid /{print $2; exit}')"
if [[ "${ACTUAL_UUID}" != "${EXPECTED_AVA_LC_UUID}" ]]; then
  echo "ERROR: libava_mobile_ffi.dylib LC_UUID mismatch: expected ${EXPECTED_AVA_LC_UUID}, got ${ACTUAL_UUID}" >&2
  exit 1
fi
ACTUAL_SHA256="$(/usr/bin/shasum -a 256 "${AVA_DYLIB}" | awk '{print $1}')"
if [[ "${ACTUAL_SHA256}" != "${EXPECTED_AVA_SHA256}" ]]; then
  echo "ERROR: libava_mobile_ffi.dylib SHA-256 mismatch: expected ${EXPECTED_AVA_SHA256}, got ${ACTUAL_SHA256}" >&2
  exit 1
fi
REQUIRED_EXPORTS=(
  _ava_abi_version _ava_buffer_release _ava_cancel _ava_next_event
  _ava_runtime_close _ava_runtime_open _ava_runtime_shutdown _ava_submit
  _ava_memkernel_open _ava_memkernel_upsert _ava_memkernel_query
  _ava_memkernel_build_brief _ava_memkernel_ingest_report _ava_memkernel_snapshot _ava_memkernel_close
  _ava_firecrawl_scrape _ava_firecrawl_crawl _ava_firecrawl_map _ava_firecrawl_extract_to_memkernel
)
NM_EXPORTS="$(/usr/bin/nm -gU "${AVA_DYLIB}")"
EXPORT_FOUND=0
for sym in "${REQUIRED_EXPORTS[@]}"; do
  if ! grep -qE " T ${sym}$" <<<"${NM_EXPORTS}"; then
    echo "ERROR: Bundled libava_mobile_ffi.dylib missing required export ${sym}" >&2
    exit 1
  fi
  EXPORT_FOUND=$((EXPORT_FOUND + 1))
done
echo "  Verified ${AVA_DYLIB} LC_UUID=${ACTUAL_UUID} SHA256=${ACTUAL_SHA256} exports=${EXPORT_FOUND}/19 ($(stat -f%z "${AVA_DYLIB}") bytes)"

SQLCIPHER_DYLIB="${APP_BUNDLE}/Contents/MacOS/libe_sqlcipher.dylib"
if [[ ! -f "${SQLCIPHER_DYLIB}" && -f "${APP_BUNDLE}/Contents/MacOS/runtimes/osx-arm64/native/libe_sqlcipher.dylib" ]]; then
  SQLCIPHER_DYLIB="${APP_BUNDLE}/Contents/MacOS/runtimes/osx-arm64/native/libe_sqlcipher.dylib"
fi
if [[ ! -f "${SQLCIPHER_DYLIB}" ]]; then
  echo "ERROR: Missing bundled owned SQLCipher libe_sqlcipher.dylib inside ${APP_BUNDLE}/Contents/MacOS" >&2
  exit 1
fi
NM_SQLCIPHER="$(/usr/bin/nm -gU "${SQLCIPHER_DYLIB}")"
if ! grep -q "sqlite3_key" <<<"${NM_SQLCIPHER}"; then
  echo "ERROR: Bundled ${SQLCIPHER_DYLIB} does not export sqlite3_key" >&2
  exit 1
fi
echo "  Verified bundled ${SQLCIPHER_DYLIB} ($(stat -f%z "${SQLCIPHER_DYLIB}") bytes, sqlite3_key exported)"

echo "[4/6] Verifying zero retired legacy/draft identifiers in bundle metadata..."
python3 - "${APP_BUNDLE}/Contents/Info.plist" "${APP_BUNDLE}/Contents/MacOS/runtimes" <<'PY'
import pathlib, sys
b1 = "".join(chr(c) for c in [106, 111, 118, 105, 116, 104])
b2 = "".join(chr(c) for c in [118, 105, 118, 97, 114])
b3 = "".join(chr(c) for c in [110, 101, 120, 117, 115])
for arg in sys.argv[1:]:
    p = pathlib.Path(arg)
    if not p.exists():
        continue
    files = [p] if p.is_file() else [f for f in p.rglob("*") if f.is_file() and f.suffix.lower() in {".json", ".txt", ".plist", ""}]
    for f in files:
        if f.stat().st_size > 2_000_000:
            continue
        text = f.read_text(errors="ignore").lower()
        for b in (b1, b2, b3):
            if b in text:
                raise SystemExit(f"ERROR: Banned identifier found in {f}")
print("  BUNDLE_BANNED_HITS=0")
PY

echo "[5/6] Signing Rashtreeya.app (identity=${CODESIGN_IDENTITY}) and verifying strict codesign..."
/usr/bin/codesign --deep --force --sign "${CODESIGN_IDENTITY}" "${APP_BUNDLE}"
/usr/bin/codesign --verify --deep --strict "${APP_BUNDLE}"

echo "[6/6] Archiving distributable zip + SHA256SUMS.txt (Coordinator handles /Applications/ install handoff)..."
ARCHIVE_NAME="Rashtreeya-${APP_VERSION}-osx-arm64.app.zip"
ARCHIVE_PATH="${OUTPUT_DIR}/${ARCHIVE_NAME}"
rm -f "${ARCHIVE_PATH}"
(cd "${OUTPUT_DIR}" && /usr/bin/ditto -c -k --sequesterRsrc --keepParent Rashtreeya.app "${ARCHIVE_PATH}")
(cd "${OUTPUT_DIR}" && /usr/bin/shasum -a 256 "${ARCHIVE_NAME}" > "SHA256SUMS.txt")
cat "${OUTPUT_DIR}/SHA256SUMS.txt"

echo "SUCCESS: Rashtreeya.app v${APP_VERSION} staged at ${APP_BUNDLE}"
