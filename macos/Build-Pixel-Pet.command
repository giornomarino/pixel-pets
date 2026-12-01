#!/bin/bash
set -Eeuo pipefail
cd "$(dirname "$0")"
./Scripts/build-app.sh --universal
./Scripts/build-dmg.sh universal
echo "完成！可在 macos/dist/ 目录查看 Pixel Pet.app 和 .dmg 安装包。"
