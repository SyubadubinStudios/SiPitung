#!/usr/bin/env bash
set -euo pipefail

# Builds native Debian/Ubuntu .deb package for Si Pitung: Legends of Batavia
# Usage: ./installer/linux/build-deb.sh <version> <publish_dir> <output_dir>

VERSION="${1:?Version required, e.g. 1.1.0}"
PUBLISH_DIR="${2:?Publish directory required}"
OUTPUT_DIR="${3:?Output directory required}"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"
STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "${STAGE_DIR}"' EXIT

PKG_ROOT="${STAGE_DIR}/sipitung_${VERSION}_amd64"
mkdir -p "${PKG_ROOT}/DEBIAN"
mkdir -p "${PKG_ROOT}/opt/sipitung"
mkdir -p "${PKG_ROOT}/usr/bin"
mkdir -p "${PKG_ROOT}/usr/share/applications"
mkdir -p "${PKG_ROOT}/usr/share/icons/hicolor/256x256/apps"
mkdir -p "${PKG_ROOT}/usr/share/doc/sipitung"

cp -a "${PUBLISH_DIR}/." "${PKG_ROOT}/opt/sipitung/"
chmod 0755 "${PKG_ROOT}/opt/sipitung/SiPitung"

cat > "${PKG_ROOT}/usr/bin/sipitung" <<'EOF'
#!/usr/bin/env bash
exec /opt/sipitung/SiPitung "$@"
EOF
chmod 0755 "${PKG_ROOT}/usr/bin/sipitung"

cp "${SCRIPT_DIR}/sipitung.desktop" "${PKG_ROOT}/usr/share/applications/sipitung.desktop"
chmod 0644 "${PKG_ROOT}/usr/share/applications/sipitung.desktop"

cp "${REPO_ROOT}/assets/art/gunungan_emblem.png" "${PKG_ROOT}/usr/share/icons/hicolor/256x256/apps/sipitung.png"
chmod 0644 "${PKG_ROOT}/usr/share/icons/hicolor/256x256/apps/sipitung.png"

cp "${REPO_ROOT}/LICENSE" "${PKG_ROOT}/usr/share/doc/sipitung/copyright"
chmod 0644 "${PKG_ROOT}/usr/share/doc/sipitung/copyright"

INSTALLED_KB="$(du -sk "${PKG_ROOT}/opt/sipitung" | awk '{print $1}')"

cat > "${PKG_ROOT}/DEBIAN/control" <<EOF
Package: sipitung
Version: ${VERSION}
Section: games
Priority: optional
Architecture: amd64
Installed-Size: ${INSTALLED_KB}
Depends: libc6, libgl1, libx11-6, libxrandr2, libxinerama1, libxcursor1, libxi6, libasound2t64 | libasound2
Maintainer: Ariana Mischa Fadhila <syubadubin@users.noreply.github.com>
Homepage: https://github.com/SyubadubinStudios/SiPitung
Description: Si Pitung: Legends of Batavia — Nusantara Mythpunk Arena FPS
 Fast-paced Indonesian Mythpunk Arena FPS inspired by DOOM Eternal and
 Nusantara folklore. Created by Ariana Mischa Fadhila from Syubadubin Studios.
EOF
chmod 0644 "${PKG_ROOT}/DEBIAN/control"

mkdir -p "${OUTPUT_DIR}"
OUT_DEB="${OUTPUT_DIR}/sipitung_${VERSION}_amd64.deb"
dpkg-deb --root-owner-group --build "${PKG_ROOT}" "${OUT_DEB}"
echo "[OK] Built native Debian package: ${OUT_DEB}"
