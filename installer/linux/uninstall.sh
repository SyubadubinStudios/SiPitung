#!/usr/bin/env bash
set -euo pipefail

if [[ "${EUID}" -eq 0 ]]; then
  INSTALL_DIR="/opt/sipitung"
  BIN_FILE="/usr/local/bin/sipitung"
  DESKTOP_FILE="/usr/share/applications/sipitung.desktop"
  ICON_FILE="/usr/share/icons/hicolor/256x256/apps/sipitung.png"
else
  INSTALL_DIR="${HOME}/.local/share/sipitung"
  BIN_FILE="${HOME}/.local/bin/sipitung"
  DESKTOP_FILE="${HOME}/.local/share/applications/sipitung.desktop"
  ICON_FILE="${HOME}/.local/share/icons/hicolor/256x256/apps/sipitung.png"
fi

echo "Uninstalling Si Pitung: Legends of Batavia from ${INSTALL_DIR}..."
rm -f "${BIN_FILE}" "${DESKTOP_FILE}" "${ICON_FILE}"
rm -rf "${INSTALL_DIR}"

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database "$(dirname "${DESKTOP_FILE}")" >/dev/null 2>&1 || true
fi

echo "[OK] Si Pitung: Legends of Batavia has been uninstalled."
echo "     (User saves in ~/.local/share/SyubadubinStudios/SiPitung were preserved.)"
