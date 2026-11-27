#!/usr/bin/env bash
set -euo pipefail

# Builds native macOS .app bundle, .dmg disk image, and .tar.gz installer
# Usage: ./installer/macos/build-dmg.sh <version> <arch: arm64|x64> <publish_dir> <output_dir>

VERSION="${1:?Version required, e.g. 1.1.0}"
ARCH="${2:?Arch required: arm64 or x64}"
PUBLISH_DIR="${3:?Publish directory required}"
OUTPUT_DIR="${4:?Output directory required}"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"
STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "${STAGE_DIR}"' EXIT

APP_BUNDLE="${STAGE_DIR}/Si Pitung.app"
mkdir -p "${APP_BUNDLE}/Contents/MacOS"
mkdir -p "${APP_BUNDLE}/Contents/Resources"

# Copy runtime binaries into Contents/MacOS and game assets into Contents/Resources/assets
cp -a "${PUBLISH_DIR}/." "${APP_BUNDLE}/Contents/MacOS/"
if [[ -d "${APP_BUNDLE}/Contents/MacOS/assets" ]]; then
  mv "${APP_BUNDLE}/Contents/MacOS/assets" "${APP_BUNDLE}/Contents/Resources/assets"
fi
chmod +x "${APP_BUNDLE}/Contents/MacOS/SiPitung"

# Info.plist & macOS Gunungan icon
sed "s/__VERSION__/${VERSION}/g" "${SCRIPT_DIR}/Info.plist.template" > "${APP_BUNDLE}/Contents/Info.plist"
cp "${REPO_ROOT}/assets/art/SiPitung.icns" "${APP_BUNDLE}/Contents/Resources/SiPitung.icns"

# Ad-hoc sign so Apple Silicon macOS executes cleanly without Code Signature Invalid kills
codesign --force --deep --sign - "${APP_BUNDLE}"

mkdir -p "${OUTPUT_DIR}"

# 1. Build fallback .tar.gz installer containing Si Pitung.app + Install-SiPitung.command
TAR_STAGE="${STAGE_DIR}/tar_payload"
mkdir -p "${TAR_STAGE}"
cp -R "${APP_BUNDLE}" "${TAR_STAGE}/Si Pitung.app"
cp "${SCRIPT_DIR}/Install-SiPitung.command" "${TAR_STAGE}/Install-SiPitung.command"
cp "${REPO_ROOT}/LICENSE" "${TAR_STAGE}/LICENSE"
chmod +x "${TAR_STAGE}/Install-SiPitung.command"
tar -C "${TAR_STAGE}" -czf "${OUTPUT_DIR}/SiPitung-v${VERSION}-macos-${ARCH}-installer.tar.gz" .

# 2. Build native macOS .dmg installer with /Applications drag-and-drop symlink
DMG_STAGE="${STAGE_DIR}/dmg_root"
mkdir -p "${DMG_STAGE}"
cp -R "${APP_BUNDLE}" "${DMG_STAGE}/Si Pitung.app"
ln -s /Applications "${DMG_STAGE}/Applications"
cat > "${DMG_STAGE}/README-macOS.txt" <<EOF
Si Pitung: Legends of Batavia v${VERSION} (${ARCH})
Created by Ariana Mischa Fadhila from Syubadubin Studios

INSTALLATION:
1. Drag "Si Pitung.app" into the "Applications" folder.
2. First launch on macOS Gatekeeper (unsigned open-source build):
   Right-click "Si Pitung.app" -> Open -> Open
   OR run in Terminal:
     xattr -cr "/Applications/Si Pitung.app"
EOF

OUT_DMG="${OUTPUT_DIR}/SiPitung-v${VERSION}-macos-${ARCH}.dmg"
rm -f "${OUT_DMG}"
hdiutil create -volname "Si Pitung v${VERSION}" -srcfolder "${DMG_STAGE}" -ov -format UDZO "${OUT_DMG}"
echo "[OK] Built macOS ${ARCH} installers: ${OUT_DMG}"
