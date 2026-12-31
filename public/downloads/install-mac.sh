#!/bin/bash
# Rewynd Engine for Mac: installs the local Rewynd Engine into your own
# Applications folder. Free, no admin password.
#
#   bash install-mac.sh
#
# What it does, in order:
#   1. Downloads Wine (Sikarugir), its Mac libraries and DXMT (Direct3D 11 on
#      Metal) and checks their SHA-256.
#   2. Downloads the Rewynd Engine package and checks its SHA-256.
#   3. Puts everything in ~/Applications/Rewynd Engine.app and
#      ~/Library/Application Support/Rewynd/Engine. Nothing else is touched,
#      no Mac security setting is changed, and Wine gets no links to your
#      Documents, Desktop or other personal folders.
# To remove it all:  bash install-mac.sh --remove
set -euo pipefail

ENGINE_URL="https://github.com/Sikarugir-App/Engines/releases/download/v1.0/WS12WineSikarugir10.0_8.tar.xz"
ENGINE_SHA="2a6bcf2a3bf13cddf825599b6bc1e3659cbf71e1282c6d77141a92f6ac8d4c68"
LIBS_URL="https://github.com/Sikarugir-App/Template/releases/download/v1.0/Template-1.0.31.tar.xz"
LIBS_SHA="39f8d3ee1bfbb6f106cddef7a6106159b49d4ac5427e7f138f1284e7091a81f5"
LIBS_NAME="Template-1.0.31.app"
PACKAGE_URL="${REWYND_ENGINE_URL:-https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Engine-1.1.0.zip}"
PACKAGE_SHA="${REWYND_ENGINE_SHA:-6bc0ca0609a67f9571e0eda863969b72fceb00c2be9c0119540216c0a9a1a55c}"
SITE="https://adiwaddy.github.io/rewynd-archive/"

APP="$HOME/Applications/Rewynd Engine.app"
HOME_DIR="$HOME/Library/Application Support/Rewynd/Engine"
PREFIX="$HOME_DIR/prefix"
RUNTIME="$HOME_DIR/runtime"
GAME_DIR="$PREFIX/drive_c/Rewynd"
WORK=""

say()  { printf '\033[1m%s\033[0m\n' "$*"; }
fail() { printf '\n\033[31m%s\033[0m\n' "$*" >&2; exit 1; }
trap '[ -n "$WORK" ] && rm -rf "$WORK"' EXIT

ask() {
    local answer=""
    if [ "${REWYND_AUTO_YES:-0}" = "1" ] || [ "${REWYND_NONINTERACTIVE:-0}" = "1" ]; then
        answer="y"
    else
        [ -r /dev/tty ] && read -r -p "$1 [y/N] " answer </dev/tty || true
    fi
    [[ "$answer" =~ ^[Yy] ]]
}

running() { pgrep -f "$RUNTIME/wine/bin/" >/dev/null 2>&1; }

fetch() { # url, file, expected SHA-256 (or "-" to skip check)
    local quiet="--no-progress-meter"
    [ -t 1 ] && [ "${REWYND_PROGRESS:-1}" = "1" ] && quiet="--progress-bar"
    curl -fL --retry 3 --connect-timeout 20 $quiet -o "$2" "$1" || fail "The download didn't finish: $1"
    if [ "$3" != "-" ]; then
        local sum; sum="$(shasum -a 256 "$2" | cut -d' ' -f1)"
        [ "$sum" = "$3" ] || fail "This file is not the one Rewynd expects, so nothing was installed: $(basename "$1")"
    fi
}

if [ "${1:-}" = "--remove" ]; then
    running && fail "Close Rewynd Engine first."
    ask "Remove Rewynd Engine, its settings and the builds you downloaded in it?" || exit 0
    rm -rf "$APP" "$HOME_DIR"
    say "Rewynd Engine is removed."
    exit 0
fi

# --- This Mac ---
[ "$(uname -s)" = "Darwin" ] || fail "This installer is for Mac."
VERSION="$(sw_vers -productVersion)"
MAJOR="${VERSION%%.*}"; MINOR="$(printf '%s.0' "$VERSION" | cut -d. -f2)"
{ [ "$MAJOR" -gt 14 ] || { [ "$MAJOR" -eq 14 ] && [ "$MINOR" -ge 6 ]; }; } || fail "Rewynd Engine needs macOS 14.6 or later. This Mac has $VERSION."
if [ "$(uname -m)" = "arm64" ] || [ "$(sysctl -n hw.optional.arm64 2>/dev/null || echo 0)" = "1" ]; then
    if ! arch -x86_64 /usr/bin/true 2>/dev/null; then
        say "Rewynd's Windows builds need Rosetta, Apple's free translator for Intel apps."
        ask "Install Rosetta from Apple and agree to its license?" || fail "Rewynd Engine can't run without Rosetta."
        softwareupdate --install-rosetta --agree-to-license || fail "Rosetta didn't install."
    fi
else
    say "This Mac has an Intel processor. Rewynd Engine should open, but the full Rewynd Engine is only expected to run on Apple silicon (M1 or later)."
fi
running && fail "Close Rewynd Engine and the Rewynd Engine backend first, then run this again."
FREE="$(df -g "$HOME" | awk 'NR==2 {print $4}')"
[ "$FREE" -ge 6 ] || fail "Rewynd Engine needs 6 GB free, and this Mac has $FREE GB. Each downloaded build needs its own space as well."

WORK="$(mktemp -d "${TMPDIR:-/tmp}/rewynd-engine.XXXXXX")"
mkdir -p "$HOME_DIR" "$HOME/Applications"

# --- Wine, its libraries and DXMT ---
if [ "$(cat "$RUNTIME/checked" 2>/dev/null || true)" != "$ENGINE_SHA $LIBS_SHA" ]; then
    say "1/3  Downloading Wine (about 260 MB)"
    fetch "$ENGINE_URL" "$WORK/engine.tar.xz" "$ENGINE_SHA"
    fetch "$LIBS_URL" "$WORK/libs.tar.xz" "$LIBS_SHA"
    mkdir -p "$WORK/runtime"
    tar -xJf "$WORK/engine.tar.xz" -C "$WORK/runtime"
    tar -xJf "$WORK/libs.tar.xz" -C "$WORK/runtime" "$LIBS_NAME/Contents/Frameworks" "$LIBS_NAME/Contents/SharedSupport/renderer/dxmt"
    mv "$WORK/runtime/wswine.bundle" "$WORK/runtime/wine"
    mv "$WORK/runtime/$LIBS_NAME/Contents/Frameworks" "$WORK/runtime/Frameworks"
    mv "$WORK/runtime/$LIBS_NAME/Contents/SharedSupport/renderer/dxmt" "$WORK/runtime/dxmt"
    rm -rf "$WORK/runtime/$LIBS_NAME"
    echo "$ENGINE_SHA $LIBS_SHA" >"$WORK/runtime/checked"
    rm -rf "$RUNTIME"
    mv "$WORK/runtime" "$RUNTIME"
else
    say "1/3  Wine is already here"
fi

# --- Rewynd Engine package ---
say "2/3  Downloading Rewynd Engine"
if [ -n "${REWYND_ENGINE_PACKAGE:-}" ]; then
    cp "$REWYND_ENGINE_PACKAGE" "$WORK/Rewynd-Engine.zip"
else
    fetch "$PACKAGE_URL" "$WORK/Rewynd-Engine.zip" "$PACKAGE_SHA"
fi

# --- The app ---
say "3/3  Setting it up (a minute or two the first time)"
cat >"$HOME_DIR/run.sh" <<'RUN'
#!/bin/bash
# Runs a Windows program in Rewynd Engine's own Wine.
HERE="$HOME/Library/Application Support/Rewynd/Engine"
export WINEPREFIX="$HERE/prefix"
export WINEDEBUG="${WINEDEBUG:--all}"
export WINEDLLPATH_DXMT="$HERE/runtime/dxmt/wine"
export DYLD_FALLBACK_LIBRARY_PATH="$HERE/runtime/Frameworks:/usr/lib"
export WINEMSYNC=1
export ROSETTA_ADVERTISE_AVX=1
export WINEDLLOVERRIDES="mscoree,mshtml=d${WINEDLLOVERRIDES:+;$WINEDLLOVERRIDES}"
unset DYLD_INSERT_LIBRARIES DYLD_LIBRARY_PATH
exec "$HERE/runtime/wine/bin/wine" "$@"
RUN
chmod 755 "$HOME_DIR/run.sh"

if [ ! -f "$PREFIX/rewynd-ready" ]; then
    "$HOME_DIR/run.sh" wineboot --init >"$HOME_DIR/setup.log" 2>&1 || fail "Wine didn't start. Its log is $HOME_DIR/setup.log"
    find "$PREFIX/drive_c/users" -maxdepth 2 -type l | while IFS= read -r link; do rm -f "$link"; mkdir -p "$link"; done
    rm -f "$PREFIX/dosdevices/z:"
    "$HOME_DIR/run.sh" reg add 'HKLM\System\CurrentControlSet\Services\winebus' /v DisableHidraw /t REG_DWORD /d 1 /f >>"$HOME_DIR/setup.log" 2>&1
    "$HOME_DIR/run.sh" reg add 'HKCU\Software\Wine\WineDbg' /v ShowCrashDialog /t REG_DWORD /d 0 /f >>"$HOME_DIR/setup.log" 2>&1
    touch "$PREFIX/rewynd-ready"
fi

ln -sfn /System/Library "$PREFIX/dosdevices/y:"
ln -sfn /Library/Fonts "$PREFIX/dosdevices/x:"
mkdir -p "$HOME/Library/Fonts" && ln -sfn "$HOME/Library/Fonts" "$PREFIX/dosdevices/w:"
ln -sfn "$RUNTIME/wine/share/wine/fonts" "$PREFIX/dosdevices/v:"
mkdir -p "$HOME_DIR/fonts/System/Library" "$HOME_DIR/fonts/Library"
ln -sfn /System/Library/Fonts "$HOME_DIR/fonts/System/Library/Fonts"
ln -sfn /Library/Fonts "$HOME_DIR/fonts/Library/Fonts"
ln -sfn "$HOME_DIR/fonts" "$PREFIX/dosdevices/z:"

if [ ! -f "$PREFIX/rewynd-fonts" ]; then
    FONTS="$PREFIX/drive_c/windows/Fonts"; mkdir -p "$FONTS"
    LIST="$PREFIX/drive_c/windows/temp/rewynd-fonts.reg"; mkdir -p "$(dirname "$LIST")"
    printf 'REGEDIT4\n\n[HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Fonts]\n' >"$LIST"
    while IFS='|' read -r name file; do
        for from in "/System/Library/Fonts/Supplemental/$file" "/System/Library/Fonts/$file" "/Library/Fonts/$file" "$RUNTIME/wine/share/wine/fonts/$file"; do
            [ -f "$from" ] || continue
            as="$(echo "$file" | tr -d ' ' | tr 'A-Z' 'a-z')"
            ln -sf "$from" "$FONTS/$as"
            printf '"%s (TrueType)"="%s"\n' "$name" "$as" >>"$LIST"
            break
        done
    done <<'NAMES'
Arial|Arial.ttf
Arial Bold|Arial Bold.ttf
Arial Italic|Arial Italic.ttf
Arial Bold Italic|Arial Bold Italic.ttf
Arial Unicode MS|Arial Unicode.ttf
Tahoma|Tahoma.ttf
Tahoma Bold|Tahoma Bold.ttf
Times New Roman|Times New Roman.ttf
Times New Roman Bold|Times New Roman Bold.ttf
Courier New|Courier New.ttf
Courier New Bold|Courier New Bold.ttf
Verdana|Verdana.ttf
Georgia|Georgia.ttf
Webdings|Webdings.ttf
Wingdings|Wingdings.ttf
NAMES
    "$HOME_DIR/run.sh" regedit /S 'C:\windows\temp\rewynd-fonts.reg' >>"$HOME_DIR/setup.log" 2>&1
    rm -f "$LIST"
    touch "$PREFIX/rewynd-fonts"
fi

mkdir -p "$WORK/package"
unzip -q -o "$WORK/Rewynd-Engine.zip" -d "$WORK/package" 2>/dev/null || [ $? -eq 1 ] || fail "The Rewynd Engine package didn't unpack."
chmod -R u+rwX "$WORK/package"
[ -f "$WORK/package/RewyndEngine.exe" ] && [ -d "$WORK/package/backend" ] || fail "The Rewynd Engine package is incomplete."
mkdir -p "$GAME_DIR"
rm -rf "$GAME_DIR"/*
ditto "$WORK/package" "$GAME_DIR"

rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cat >"$APP/Contents/MacOS/Rewynd Engine" <<'START'
#!/bin/bash
HERE="$HOME/Library/Application Support/Rewynd/Engine"
if [ ! -x "$HERE/run.sh" ]; then
    osascript -e 'display alert "Rewynd Engine is not set up" message "Open Rewynd Launcher and choose Install engine."' >/dev/null
    exit 1
fi
cd "$HERE/prefix/drive_c/Rewynd" || exit 1
export WINEDEBUG="${WINEDEBUG:--all,err+all}"
"$HERE/run.sh" 'C:\Rewynd\RewyndEngine.exe' >"$HERE/engine.log" 2>&1
CODE=$?
printf '%s exit %s\n' "$(date '+%Y-%m-%d %H:%M:%S')" "$CODE" >>"$HERE/engine-exit.log"
if [ "$CODE" -eq 134 ] || [ "$CODE" -eq 139 ]; then
    osascript -e 'display alert "Rewynd Engine stopped unexpectedly" message "Open Rewynd Launcher and choose Install engine again to repair it. Your builds, settings and progress stay."' >/dev/null
fi
START
chmod 755 "$APP/Contents/MacOS/Rewynd Engine"
cat >"$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>Rewynd Engine</string>
  <key>CFBundleDisplayName</key><string>Rewynd Engine</string>
  <key>CFBundleIdentifier</key><string>com.rewynd.engine</string>
  <key>CFBundleExecutable</key><string>Rewynd Engine</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>1.1.0</string>
  <key>CFBundleVersion</key><string>1.1.0</string>
  <key>LSMinimumSystemVersion</key><string>14.6</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
echo "1.1.0" >"$HOME_DIR/version"
say "Done. Rewynd Engine is in the Applications folder of your home folder."
echo "Open it from Rewynd Launcher, or open ~/Applications/Rewynd Engine.app."
echo "More: $SITE"
