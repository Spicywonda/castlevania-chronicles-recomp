#!/bin/bash
set -eu
cd "$(dirname "$0")/.."
folder="$(mktemp -d)/AppIcon.iconset"
mkdir "$folder"
swift -module-cache-path "$(dirname "$folder")/modules" scripts/mac-icon.swift "$folder"
iconutil -c icns "$folder" -o launcher/DesktopLauncher/Assets/AppIcon.icns
echo "$folder"
