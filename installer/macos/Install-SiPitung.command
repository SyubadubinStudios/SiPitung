#!/usr/bin/env bash
set -euo pipefail

# Si Pitung: Legends of Batavia — macOS Installer
# Created by Ariana Mischa Fadhila from Syubadubin Studios

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_SRC="${SCRIPT_DIR}/Si Pitung.app"

if [[ ! -d "${APP_SRC}" ]]; then
  echo "[ERROR] 'Si Pitung.app' not found next to this script." >&2
  exit 1
fi

echo "========================================================================"
echo "  SI PITUNG: LEGENDS OF BATAVIA — macOS Installer"
echo "  Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios"
echo "========================================================================"

if [[ -w "/Applications" ]]; then
  TARGET_DIR="/Applications"
else
  TARGET_DIR="${HOME}/Applications"
  mkdir -p "${TARGET_DIR}"
fi

TARGET_APP="${TARGET_DIR}/Si Pitung.app"
echo "Installing to: ${TARGET_APP}"

rm -rf "${TARGET_APP}"
cp -R "${APP_SRC}" "${TARGET_APP}"
chmod +x "${TARGET_APP}/Contents/MacOS/SiPitung"

# Clear macOS Gatekeeper quarantine attribute for unsigned open-source release
xattr -cr "${TARGET_APP}" 2>/dev/null || true

# Ensure valid ad-hoc signature for Apple Silicon execution
if command -v codesign >/dev/null 2>&1; then
  codesign --force --deep --sign - "${TARGET_APP}" >/dev/null 2>&1 || true
fi

echo ""
echo "[OK] Si Pitung: Legends of Batavia installed to ${TARGET_APP}!"
read -r -p "Launch Si Pitung now? (Y/n) " REPLY || true
if [[ -z "${REPLY:-}" || "${REPLY}" =~ ^[Yy]$ ]]; then
  open "${TARGET_APP}"
fi
