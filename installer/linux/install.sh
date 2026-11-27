#!/usr/bin/env bash
set -euo pipefail

# Si Pitung: Legends of Batavia — Universal Linux Installer
# Created by Ariana Mischa Fadhila from Syubadubin Studios

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_SRC="${SCRIPT_DIR}/app"

if [[ ! -f "${APP_SRC}/SiPitung" ]]; then
  echo "[ERROR] Game binary not found at ${APP_SRC}/SiPitung." >&2
  exit 1
fi

if [[ "${EUID}" -eq 0 ]]; then
  INSTALL_DIR="/opt/sipitung"
  BIN_DIR="/usr/local/bin"
  DESKTOP_DIR="/usr/share/applications"
  ICON_DIR="/usr/share/icons/hicolor/256x256/apps"
else
  INSTALL_DIR="${HOME}/.local/share/sipitung"
  BIN_DIR="${HOME}/.local/bin"
  DESKTOP_DIR="${HOME}/.local/share/applications"
  ICON_DIR="${HOME}/.local/share/icons/hicolor/256x256/apps"
fi

echo "========================================================================"
echo "  SI PITUNG: LEGENDS OF BATAVIA — Linux Installer"
echo "  Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios"
echo "========================================================================"
echo "Installing to: ${INSTALL_DIR}"

mkdir -p "${INSTALL_DIR}" "${BIN_DIR}" "${DESKTOP_DIR}" "${ICON_DIR}"
cp -a "${APP_SRC}/." "${INSTALL_DIR}/"
chmod +x "${INSTALL_DIR}/SiPitung"

if [[ -f "${SCRIPT_DIR}/uninstall.sh" ]]; then
  cp "${SCRIPT_DIR}/uninstall.sh" "${INSTALL_DIR}/uninstall.sh"
  chmod +x "${INSTALL_DIR}/uninstall.sh"
fi

if [[ -f "${SCRIPT_DIR}/sipitung.png" ]]; then
  cp "${SCRIPT_DIR}/sipitung.png" "${ICON_DIR}/sipitung.png"
fi

cat > "${BIN_DIR}/sipitung" <<EOF
#!/usr/bin/env bash
exec "${INSTALL_DIR}/SiPitung" "\$@"
EOF
chmod +x "${BIN_DIR}/sipitung"

cat > "${DESKTOP_DIR}/sipitung.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=Si Pitung: Legends of Batavia
GenericName=Mythpunk Arena FPS
Comment=Fast-paced Nusantara Mythpunk Arena FPS — Syubadubin Studios
Exec=${BIN_DIR}/sipitung
Icon=sipitung
Terminal=false
Categories=Game;ActionGame;Shooter;
StartupNotify=true
EOF

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database "${DESKTOP_DIR}" >/dev/null 2>&1 || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
  gtk-update-icon-cache -f -t "$(dirname "$(dirname "${ICON_DIR}")")" >/dev/null 2>&1 || true
fi

echo ""
echo "[OK] Si Pitung: Legends of Batavia installed successfully!"
echo "     Run from your Applications menu or execute: ${BIN_DIR}/sipitung"
if [[ ":${PATH}:" != *":${BIN_DIR}:"* ]]; then
  echo "     Tip: Add '${BIN_DIR}' to your PATH to launch with 'sipitung'."
fi
