#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright 2026 Rashtreeya / Innvt contributors.
#
# Phase 4 (P4.04) Full Unfiltered Pre-Release Regression Sweep.
# Execute ONLY inside an authorized Build Slot (`100% BypassSandbox: false`).
#
# Runs:
#   1. Automated license, third-party notice, editorial neutrality, & 5-platform manifest audit;
#   2. Clean Release build of Rashtreeya.slnx (0w/0e, single-threaded hygiene);
#   3. Full unfiltered execution of ALL 3 .NET test assemblies (Architecture, Core, UI);
#   4. Website contract tests (node --test);
#   5. macOS Rashtreeya.app repackage + live --cold-launch-smoke;
#   6. Windows MSIX (win-x64) & Linux Snap (linux-x64) self-contained publish & validation;
#   7. Optional iOS Simulator & Android APK build when --include-mobile is passed;
#   8. Full cleanup of temporary build directories (RESIDUAL_BUILD_DIRS=0).
#
# Usage:
#   ./scripts/run-prerelease-sweep.sh [--include-mobile]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
REPO_ROOT="$(cd "${APP_ROOT}/../.." && pwd)"
HOST_HOME="${HOME}"
NUGET_RESTORE_SOURCE="${INNVT_NUGET_RESTORE_SOURCE:-${NUGET_PACKAGES:-${HOST_HOME}/.nuget/packages}}"
WORK_ROOT="${APP_ROOT}/.artifacts-sweep"
DOTNET_HOME="${WORK_ROOT}/dotnet-home"
ARTIFACTS_BASE="${WORK_ROOT}/msbuild"

INCLUDE_MOBILE=0
for arg in "$@"; do
  case "$arg" in
    --include-mobile) INCLUDE_MOBILE=1 ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done

cleanup() {
  rm -rf "${WORK_ROOT}"
  find "${APP_ROOT}" -maxdepth 4 -type d \( -name bin -o -name obj -o -name TestResults \) -exec rm -rf {} + 2>/dev/null || true
}
trap cleanup EXIT

mkdir -p "${DOTNET_HOME}"

echo "=== [1/6] Automated License, Notices, Neutrality & 5-Platform Manifest Audit ==="
python3 "${SCRIPT_DIR}/audit-prerelease-notices-and-neutrality.py"

echo "=== [2/6] Clean Release Build (Rashtreeya.slnx, 0w/0e, single-threaded) ==="
(
  cd "${APP_ROOT}"
  HOME="${DOTNET_HOME}" \
  DOTNET_CLI_HOME="${DOTNET_HOME}" \
  AVALONIA_TELEMETRY_OPTOUT=1 \
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
  DOTNET_NOLOGO=1 \
  dotnet build Rashtreeya.slnx -c Release \
    -m:1 -nr:false --disable-build-servers \
    -p:RestoreConfigFile="${APP_ROOT}/nuget.config" \
    -p:RestoreSources="${NUGET_RESTORE_SOURCE}" \
    -p:NuGetAudit=false \
    -p:InnvtBuildArtifactsBase="${ARTIFACTS_BASE}"
)

echo "=== [3/6] Full Unfiltered .NET Test Suites (Architecture + Core + UI) ==="
for dll in \
  "${ARTIFACTS_BASE}/rashtreeya/bin/Rashtreeya.Architecture.Tests/Release/net10.0/Rashtreeya.Architecture.Tests.dll" \
  "${ARTIFACTS_BASE}/rashtreeya/bin/Rashtreeya.Core.Tests/Release/net10.0/osx-arm64/Rashtreeya.Core.Tests.dll" \
  "${ARTIFACTS_BASE}/rashtreeya/bin/Rashtreeya.UI.Tests/Release/net10.0/osx-arm64/Rashtreeya.UI.Tests.dll"; do
  HOME="${DOTNET_HOME}" DOTNET_CLI_HOME="${DOTNET_HOME}" AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 \
    dotnet "${dll}"
done

echo "=== [4/6] Website Contract Tests (node --test) ==="
if [[ -f "${REPO_ROOT}/Repositories/Website/tests/website-contract.test.mjs" ]]; then
  node --test "${REPO_ROOT}/Repositories/Website/tests/website-contract.test.mjs"
fi

echo "=== [5/6] Repackage macOS Rashtreeya.app + Live Cold-Launch Smoke ==="
bash "${SCRIPT_DIR}/package-macos.sh"
"${REPO_ROOT}/artifacts/packaging/macos/Rashtreeya.app/Contents/MacOS/Rashtreeya.Desktop" --cold-launch-smoke

echo "=== [6/6] Package & Validate Windows MSIX (win-x64) + Linux Snap (linux-x64) ==="
bash "${SCRIPT_DIR}/package-windows-msix.sh" --rid win-x64
bash "${SCRIPT_DIR}/package-linux-snap.sh" --rid linux-x64

if [[ "${INCLUDE_MOBILE}" -eq 1 ]]; then
  echo "=== [MOBILE] Building iOS Simulator (AvaMobileFfi.xcframework) + Android APK (16 KB ELF) ==="
  bash "${SCRIPT_DIR}/package-ios-simulator.sh"
  bash "${SCRIPT_DIR}/package-android-apk.sh" --rid android-arm64
fi

echo "PRERELEASE_SWEEP_COMPLETE"
