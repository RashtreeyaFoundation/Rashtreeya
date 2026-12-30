#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright 2026 Rashtreeya / Innvt contributors.
#
# Validates Google Play / Android 15+ 16 KB ELF page-size alignment (PT_LOAD >= 0x4000
# and GNU_RELRO boundaries aligned to 0x4000) across standalone .so files and APK/AAB packages.
# For .apk files, also validates zipalign -c -P 16 4.
#
# Usage:
#   ./scripts/check-android-16kb.sh <app.apk|app.aab|lib.so> [...]

set -euo pipefail

if (( $# == 0 )); then
  echo "Usage: $0 <app.apk|app.aab|lib.so> [...]" >&2
  exit 2
fi

resolve_readelf() {
  local candidate
  if command -v llvm-readelf >/dev/null 2>&1; then
    command -v llvm-readelf
    return
  fi
  if command -v readelf >/dev/null 2>&1; then
    command -v readelf
    return
  fi
  for root in \
    "${ANDROID_NDK_HOME:-}" \
    "${ANDROID_NDK_ROOT:-}" \
    "${ANDROID_HOME:-}/ndk" \
    "${ANDROID_SDK_ROOT:-}/ndk" \
    "${HOME:-}/Library/Android/sdk/ndk"; do
    [[ -n "$root" && -d "$root" ]] || continue
    candidate="$(find "$root" -path '*/toolchains/llvm/prebuilt/*/bin/llvm-readelf' -print 2>/dev/null | LC_ALL=C sort | tail -n 1)"
    if [[ -n "$candidate" && -x "$candidate" ]]; then
      printf '%s\n' "$candidate"
      return
    fi
  done
  echo "ERROR: llvm-readelf or readelf is required for Android 16 KB ELF validation." >&2
  exit 1
}

resolve_zipalign() {
  local candidate sdk_root
  if command -v zipalign >/dev/null 2>&1; then
    command -v zipalign
    return
  fi
  for sdk_root in \
    "${ANDROID_HOME:-}" \
    "${ANDROID_SDK_ROOT:-}" \
    "${HOME:-}/Library/Android/sdk"; do
    [[ -n "$sdk_root" && -d "$sdk_root/build-tools" ]] || continue
    candidate="$(find "$sdk_root/build-tools" -mindepth 2 -maxdepth 2 -name zipalign -type f -print 2>/dev/null | LC_ALL=C sort | tail -n 1)"
    if [[ -n "$candidate" && -x "$candidate" ]]; then
      printf '%s\n' "$candidate"
      return
    fi
  done
  echo "ERROR: zipalign is required for Android APK 16 KB alignment validation." >&2
  exit 1
}

check_so_file() {
  local library="$1"
  local label="$2"
  local load_segments=0
  local load_starts=()
  local load_sizes=()

  while IFS=' ' read -r load_start load_size alignment; do
    [[ -n "$load_start" && -n "$load_size" && -n "$alignment" ]] || continue
    load_segments=$((load_segments + 1))
    load_starts+=("$load_start")
    load_sizes+=("$load_size")
    if (( alignment < 0x4000 )); then
      echo "ERROR: Android native library has PT_LOAD alignment below 16 KB: $label ($alignment)" >&2
      return 1
    fi
  done < <("$readelf_tool" -lW "$library" | awk '$1 == "LOAD" { print $3, $6, $NF }')

  if (( load_segments == 0 )); then
    echo "ERROR: Android native library has no readable PT_LOAD segments: $label" >&2
    return 1
  fi

  while IFS=' ' read -r relro_start relro_size; do
    [[ -n "$relro_start" && -n "$relro_size" ]] || continue
    local relro_end=$((relro_start + relro_size))
    local containing_load=-1
    local idx
    for (( idx = 0; idx < load_segments; idx++ )); do
      local ls=$((load_starts[idx]))
      local le=$((ls + load_sizes[idx]))
      if (( relro_start >= ls && relro_end <= le )); then
        containing_load=$idx
        break
      fi
    done
    if (( containing_load < 0 )); then
      continue
    fi
    local ls=$((load_starts[containing_load]))
    local le=$((ls + load_sizes[containing_load]))
    local start_ok=$((relro_start == ls || relro_start % 0x4000 == 0))
    local end_ok=$((relro_end == le || relro_end % 0x4000 == 0))
    if (( start_ok == 0 || end_ok == 0 )); then
      printf 'ERROR: Android native library RELRO boundary below 16 KB alignment: %s (start=0x%x end=0x%x load=0x%x..0x%x)\n' \
        "$label" "$relro_start" "$relro_end" "$ls" "$le" >&2
      return 1
    fi
  done < <("$readelf_tool" -lW "$library" | awk '$1 == "GNU_RELRO" { print $3, $6 }')
}

readelf_tool="$(resolve_readelf)"
zipalign_tool=""
temp_root="$(mktemp -d "${TMPDIR:-/tmp}/rashtreeya-android-16kb.XXXXXX")"
trap 'rm -rf "$temp_root"' EXIT

total_so=0
idx=0

for artifact in "$@"; do
  [[ -f "$artifact" ]] || {
    echo "ERROR: Artifact does not exist: $artifact" >&2
    exit 1
  }

  case "$artifact" in
    *.so)
      check_so_file "$artifact" "$artifact"
      total_so=$((total_so + 1))
      echo "  16KB_ELF_OK: $artifact"
      ;;
    *.apk|*.aab)
      if [[ "$artifact" == *.apk ]]; then
        [[ -n "$zipalign_tool" ]] || zipalign_tool="$(resolve_zipalign)"
        "$zipalign_tool" -c -P 16 4 "$artifact"
      fi
      idx=$((idx + 1))
      extract_dir="$temp_root/$idx"
      mkdir -p "$extract_dir"
      unzip -qq "$artifact" -d "$extract_dir"

      pkg_so=0
      while IFS= read -r lib; do
        [[ -n "$lib" ]] || continue
        rel="${lib#"$extract_dir"/}"
        check_so_file "$lib" "$rel"
        pkg_so=$((pkg_so + 1))
        total_so=$((total_so + 1))
      done < <(find "$extract_dir" -type f -name '*.so' -print | LC_ALL=C sort)

      if (( pkg_so == 0 )); then
        echo "ERROR: Android package contains zero native libraries: $artifact" >&2
        exit 1
      fi
      echo "  16KB_PACKAGE_OK: $artifact ($pkg_so native libraries verified)"
      ;;
    *)
      echo "ERROR: Unsupported artifact type: $artifact" >&2
      exit 2
      ;;
  esac
done

echo "ANDROID_16KB_VALIDATION_PASS: $# artifact(s), $total_so native libraries verified."
