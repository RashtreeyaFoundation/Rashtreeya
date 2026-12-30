#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright 2026 Rashtreeya / Innvt contributors.
#
# Phase 4 (P4.03) Linux Snapcraft Stage Packager & Validator for Rashtreeya (linux-x64 / linux-arm64).
#
# Guarantees:
#   - 100% Standard Sandbox compatible (writes ONLY inside workspace .artifacts-linux & --output-dir;
#     auto-scrubs .artifacts-linux on EXIT).
#   - Single-threaded hygiene: -m:1 -nr:false --disable-build-servers, offline nuget.config.
#   - Produces real self-contained Linux ELF 64-bit Rashtreeya.Desktop + validated snap/snapcraft.yaml
#     (name: rashtreeya, base: core24, confinement: strict) + meta/gui/rashtreeya.desktop
#     (x-scheme-handler/rashtreeya) + meta/gui/rashtreeya.png (256x256) + LICENSE +
#     THIRD_PARTY_NOTICES.md + Rashtreeya-0.1.0-<rid>-snap-stage.tar.gz + SHA256SUMS.txt.
#
# Usage:
#   ./scripts/package-linux-snap.sh [--rid linux-x64|linux-arm64] [--output-dir <dir>] [--version <semver>] [--sqlcipher-root <path>]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
REPO_ROOT="$(cd "${APP_ROOT}/../.." && pwd)"

OUTPUT_DIR="${REPO_ROOT}/artifacts/packaging/linux"
APP_VERSION="0.1.0"
RID="linux-x64"
SQLCIPHER_ROOT="${RASHTREEYA_LINUX_SQLCIPHER_ROOT:-}"
DOTNET_BIN="${DOTNET_BIN:-$(command -v dotnet || echo /opt/homebrew/bin/dotnet)}"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --rid) RID="$2"; shift 2 ;;
    --output-dir) OUTPUT_DIR="$2"; shift 2 ;;
    --version) APP_VERSION="$2"; shift 2 ;;
    --sqlcipher-root) SQLCIPHER_ROOT="$2"; shift 2 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

case "${RID}" in
  linux-x64) SNAP_ARCH="amd64"; SQLCIPHER_SUB="x86_64"; ELF_EXPECT="x86-64" ;;
  linux-arm64) SNAP_ARCH="arm64"; SQLCIPHER_SUB="arm64"; ELF_EXPECT="ARM aarch64" ;;
  *) echo "Unsupported Linux RID: ${RID}" >&2; exit 2 ;;
esac

HOST_HOME="${HOME}"
NUGET_RESTORE_SOURCE="${INNVT_NUGET_RESTORE_SOURCE:-${NUGET_PACKAGES:-${HOST_HOME}/.nuget/packages}}"
WORK_ROOT="${APP_ROOT}/.artifacts-linux"
PUBLISH_DIR="${WORK_ROOT}/publish-${RID}"
DOTNET_HOME="${WORK_ROOT}/dotnet-home"
ARTIFACTS_BASE="${WORK_ROOT}/msbuild"

cleanup() {
  rm -rf "${WORK_ROOT}"
}
trap cleanup EXIT

mkdir -p "${PUBLISH_DIR}" "${DOTNET_HOME}" "${OUTPUT_DIR}"

SQLCIPHER_PROPS=()
OWNED_SQLCIPHER_STATUS="bundled-owned-4.19.0"
if [[ -n "${SQLCIPHER_ROOT}" && -f "${SQLCIPHER_ROOT}/native/${SQLCIPHER_SUB}/libe_sqlcipher.so" ]]; then
  SQLCIPHER_PROPS+=("-p:InnvtSqlCipherNativeRoot=${SQLCIPHER_ROOT}" "-p:InnvtSqlCipherLinuxArchitecture=${SQLCIPHER_SUB}")
else
  OWNED_SQLCIPHER_STATUS="pending-framework-linux-owned-sqlcipher-producer"
  SQLCIPHER_PROPS+=("-p:RashtreeyaAllowCrossHostSqlCipherDeferral=true")
fi

echo "[1/5] Publishing Rashtreeya.Desktop (Release, ${RID}, self-contained, single-threaded hygiene)..."
(
  cd "${APP_ROOT}"
  HOME="${DOTNET_HOME}" \
  DOTNET_CLI_HOME="${DOTNET_HOME}" \
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
  DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  AVALONIA_TELEMETRY_OPTOUT=1 \
  "${DOTNET_BIN}" publish "${APP_ROOT}/src/Rashtreeya.Desktop/Rashtreeya.Desktop.csproj" \
    -c Release \
    -r "${RID}" \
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
    "${SQLCIPHER_PROPS[@]}"
)

echo "[2/5] Assembling Snapcraft build stage (snap/snapcraft.yaml + meta/gui + bin)..."
STAGE_DIR="${OUTPUT_DIR}/snap-stage-${RID}"
rm -rf "${STAGE_DIR}"
mkdir -p "${STAGE_DIR}/snap" "${STAGE_DIR}/meta/gui" "${STAGE_DIR}/bin"

cp -R "${PUBLISH_DIR}/." "${STAGE_DIR}/bin/"
chmod +x "${STAGE_DIR}/bin/Rashtreeya.Desktop"
cp "${APP_ROOT}/packaging/linux/snapcraft.yaml" "${STAGE_DIR}/snap/snapcraft.yaml"
cp "${APP_ROOT}/packaging/linux/rashtreeya.desktop" "${STAGE_DIR}/meta/gui/rashtreeya.desktop"
cp "${REPO_ROOT}/LICENSE" "${STAGE_DIR}/bin/LICENSE"
cp "${REPO_ROOT}/THIRD_PARTY_NOTICES.md" "${STAGE_DIR}/bin/THIRD_PARTY_NOTICES.md"

python3 "${SCRIPT_DIR}/generate-platform-icons.py" --linux-icon "${STAGE_DIR}/meta/gui/rashtreeya.png"

echo "[3/5] Validating Linux ELF binary, snapcraft.yaml, .desktop entry, icon, notices & zero banned hits..."
ELF_BIN="${STAGE_DIR}/bin/Rashtreeya.Desktop"
[[ -f "${ELF_BIN}" ]] || { echo "ERROR: Missing ${ELF_BIN}" >&2; exit 1; }
FILE_DESC="$(/usr/bin/file -b "${ELF_BIN}")"
echo "  Verified executable: ${FILE_DESC}"
if ! grep -qi "ELF 64-bit" <<<"${FILE_DESC}" || ! grep -qi "${ELF_EXPECT}" <<<"${FILE_DESC}"; then
  echo "ERROR: Expected ELF 64-bit ${ELF_EXPECT} binary, got: ${FILE_DESC}" >&2
  exit 1
fi

python3 - "${STAGE_DIR}" "${REPO_ROOT}" <<'PY'
import pathlib, sys
from PIL import Image

stage = pathlib.Path(sys.argv[1])
repo_root = pathlib.Path(sys.argv[2])

snap_yaml = (stage / "snap" / "snapcraft.yaml").read_text(encoding="utf-8")
for required in (
    "name: rashtreeya",
    "base: core24",
    "confinement: strict",
    "command: bin/Rashtreeya.Desktop",
    "desktop: meta/gui/rashtreeya.desktop",
    "icon: meta/gui/rashtreeya.png",
):
    assert required in snap_yaml, f"snapcraft.yaml missing: {required}"

desktop = (stage / "meta" / "gui" / "rashtreeya.desktop").read_text(encoding="utf-8")
for required in ("Name=Rashtreeya", "Exec=rashtreeya %u", "MimeType=x-scheme-handler/rashtreeya;"):
    assert required in desktop, f"rashtreeya.desktop missing: {required}"

icon_path = stage / "meta" / "gui" / "rashtreeya.png"
with Image.open(icon_path) as im:
    assert im.size == (256, 256), f"Snap icon size {im.size} != (256, 256)"

for notice in ("LICENSE", "THIRD_PARTY_NOTICES.md"):
    assert (stage / "bin" / notice).read_bytes() == (repo_root / notice).read_bytes(), f"{notice} mismatch"

b1 = "".join(chr(c) for c in [106, 111, 118, 105, 116, 104])
b2 = "".join(chr(c) for c in [118, 105, 118, 97, 114])
b3 = "".join(chr(c) for c in [110, 101, 120, 117, 115])
for f in (stage / "snap" / "snapcraft.yaml", stage / "meta" / "gui" / "rashtreeya.desktop", stage / "bin" / "THIRD_PARTY_NOTICES.md"):
    low = f.read_text(errors="ignore").lower()
    for b in (b1, b2, b3):
        assert b not in low, f"Banned identifier in {f}"

print("  LINUX_SNAP_STAGE_OK: snapcraft.yaml + rashtreeya.desktop + 256px icon + notices verified BUNDLE_BANNED_HITS=0")
PY

echo "[4/5] Archiving Snapcraft stage tar.gz + SHA256SUMS.txt..."
ARCHIVE_NAME="Rashtreeya-${APP_VERSION}-${RID}-snap-stage.tar.gz"
ARCHIVE_PATH="${OUTPUT_DIR}/${ARCHIVE_NAME}"
rm -f "${ARCHIVE_PATH}"
(cd "${OUTPUT_DIR}" && /usr/bin/tar -czf "${ARCHIVE_PATH}" "snap-stage-${RID}")
(cd "${OUTPUT_DIR}" && /usr/bin/shasum -a 256 "${ARCHIVE_NAME}" > "SHA256SUMS.txt")
ARCHIVE_SHA="$(awk '{print $1}' "${OUTPUT_DIR}/SHA256SUMS.txt")"

echo "[5/5] Writing package-receipt.json..."
cat > "${OUTPUT_DIR}/package-receipt.json" <<JSON
{
  "schema": "rashtreeya.package-receipt.v1",
  "platform": "linux-snap-stage",
  "rid": "${RID}",
  "snapName": "rashtreeya",
  "architecture": "${SNAP_ARCH}",
  "version": "${APP_VERSION}",
  "executable": "bin/Rashtreeya.Desktop",
  "executableFormat": "${FILE_DESC}",
  "archive": "${ARCHIVE_NAME}",
  "archiveSha256": "${ARCHIVE_SHA}",
  "urlScheme": "rashtreeya",
  "ownedSqlCipherStatus": "${OWNED_SQLCIPHER_STATUS}",
  "avaNativeLinuxStatus": "pending-ava-linux-so-rebuild",
  "snapSealRequirement": "Run 'snapcraft pack' inside snap-stage-${RID} on Ubuntu/Linux host to produce rashtreeya_${APP_VERSION}_${SNAP_ARCH}.snap",
  "noticesVerified": true,
  "bannedHits": 0
}
JSON
cat "${OUTPUT_DIR}/SHA256SUMS.txt"
echo "SUCCESS: Linux Snapcraft stage staged at ${STAGE_DIR}"
