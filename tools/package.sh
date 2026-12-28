#!/usr/bin/env bash
# Builds the download files for every system into dist/. Runs on Linux.
# The Mac apps need rcodesign (https://github.com/indygreg/apple-platform-rs) on the PATH, or its path in RCODESIGN.
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/Chitra.csproj")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$root/dist"

build() {
    # A copy per system lets the builds run at the same time.
    mkdir "$work/$1"
    (cd "$root" && git ls-files -z --cached --others --exclude-standard | xargs -0 cp --parents -t "$work/$1")
    (cd "$work/$1" && dotnet publish Chitra.csproj -c Release -r "$1" --self-contained -v q -o out \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:EnableCompressionInSingleFile=true -p:DebugType=none)
}

mac_app() {
    local app="$work/$1/Chitra.app"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    cp "$root/Assets/icon.icns" "$app/Contents/Resources/"
    cp "$work/$1/out/Chitra" "$app/Contents/MacOS/"
    cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>Chitra</string>
  <key>CFBundleIdentifier</key><string>dev.kochar.chitra</string>
  <key>CFBundleExecutable</key><string>Chitra</string>
  <key>CFBundleIconFile</key><string>icon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>${version%%-*}</string>
  <key>CFBundleVersion</key><string>${version%%-*}</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
    # Macs with Apple chips refuse to run unsigned programs. This signature has no paid certificate behind it.
    "${RCODESIGN:-rcodesign}" sign "$app"
    rm -f "$root/dist/$2"
    bsdtar -C "$work/$1" -a -cf "$root/dist/$2" Chitra.app
}

for system in linux-x64 win-x64 osx-arm64 osx-x64; do build "$system" & jobs+=($!); done
for job in "${jobs[@]}"; do wait "$job"; done

tar -C "$work/linux-x64/out" -czf "$root/dist/Chitra-linux-x64.tar.gz" Chitra
cp "$work/win-x64/out/Chitra.exe" "$root/dist/Chitra-windows-x64.exe"
mac_app osx-arm64 Chitra-mac-apple-silicon.zip
mac_app osx-x64 Chitra-mac-intel.zip
ls -l "$root/dist"
