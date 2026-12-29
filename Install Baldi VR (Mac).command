#!/bin/bash
# Baldi VR mod installer for Mac.
# Double-click this file. It turns YOUR OWN copy of Baldi's Basics Classic
# Remastered into a Quest 2 app with the VR mod, and puts it on your Quest.
# Nothing of the game is downloaded: it all comes from your copy.

set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
WORK="${BALDIVR_WORK:-$HOME/BaldiVR-Install}"
UNITY="/Applications/Unity/Hub/Editor/2020.3.48f1/Unity.app/Contents/MacOS/Unity"
ANDROID="/Applications/Unity/Hub/Editor/2020.3.48f1/PlaybackEngines/AndroidPlayer"
RIPPER_VERSION="2.0.0"
MOD_VERSION="1.6"
PORT=45678

step() { echo; echo "=== $1 ==="; }
unlock() { :; }
fail() { trap - ERR; unlock; echo; echo "PROBLEM: $1"; echo; read -n 1 -s -r -p "Press any key to close."; exit 1; }

clear 2>/dev/null || true
echo "Baldi VR mod installer (version $MOD_VERSION)"
echo "This takes about 10 to 60 minutes the first time. Keep this window open."
mkdir -p "$WORK"
# Only one installer at a time.
LOCK="$WORK/.running"
if [ -f "$LOCK" ] && kill -0 "$(cat "$LOCK")" 2>/dev/null; then
    fail "The installer is already running in another window. Use that one."
fi
echo $$ > "$LOCK"
RIPPER_PID=""
# Only this window's own lock: a window that stopped with a problem lets go of it at once.
unlock() { [ "$(cat "$LOCK" 2>/dev/null)" != "$$" ] || rm -f "$LOCK"; }
trap 'unlock; [ -z "$RIPPER_PID" ] || kill "$RIPPER_PID" 2>/dev/null || true' EXIT
# Anything unexpected: say so, and keep the window open.
trap 'fail "Something went wrong (line $LINENO). Run the installer again."' ERR

step "1 of 7: Getting Unity (free; the first time this is a big download)"
HUB="/Applications/Unity Hub.app/Contents/MacOS/Unity Hub"
HUB_VERSION="3.22.6"   # the last Hub that installs Unity for a script
# Unity Hub 4 can't do that any more, but brings Unity's own tool for it.
unity_tool() {
    for tool in "/Applications/Unity Hub.app/Contents/Resources/unity" "$HOME/.unity/bin/unity"; do
        if [ -x "$tool" ]; then echo "$tool"; break; fi
    done
}
# Unity, and the Android parts it builds Quest apps with.
unity_ready() { [ -x "$UNITY" ] && [ -d "$ANDROID/SDK" ] && [ -d "$ANDROID/NDK" ] && [ -d "$ANDROID/OpenJDK" ]; }
if ! unity_ready; then
    if [ ! -x "$HUB" ]; then
        echo "Downloading Unity Hub..."
        HUB_ARCH=$( [ "$(uname -m)" = "arm64" ] && echo arm64 || echo x64 )
        curl -L --fail -o "$WORK/UnityHub.dmg" "https://public-cdn.cloud.unity3d.com/hub/prod/$HUB_VERSION/UnityHubSetup-$HUB_VERSION-$HUB_ARCH.dmg" || fail "Couldn't download Unity Hub. Check the internet."
        MOUNT="$(hdiutil attach -nobrowse -noautoopen "$WORK/UnityHub.dmg" | awk -F'\t' '/Volumes/ {print $NF; exit}')"
        cp -R "$MOUNT/Unity Hub.app" /Applications/ || fail "Couldn't copy Unity Hub into Applications."
        hdiutil detach -quiet "$MOUNT" || true
    fi
    # This Unity version runs through Rosetta on Apple chips.
    if [ "$(uname -m)" = "arm64" ] && ! /usr/bin/pgrep -q oahd; then
        echo "Your Mac needs Rosetta for Unity. It may ask for your password."
        softwareupdate --install-rosetta --agree-to-license || true
    fi
    echo "Installing Unity 2020.3.48f1 with Android support. This takes a while..."
    echo "(Going on means you agree to Unity's and Google's terms for it: unity.com/legal)"
    TOOL="$(unity_tool)"
    if [ -n "$TOOL" ]; then
        if [ ! -x "$UNITY" ]; then
            "$TOOL" install 2020.3.48f1 -c b805b124c6b7 -a x86_64 -m android --cm --accept-eula -y --non-interactive || true
        else
            "$TOOL" install-modules --editor-version 2020.3.48f1 -a x86_64 -m android --cm --accept-eula -y --non-interactive || true
        fi
    elif [ ! -x "$UNITY" ]; then
        "$HUB" -- --headless install --version 2020.3.48f1 --changeset b805b124c6b7 --architecture x86_64 --module android android-sdk-ndk-tools android-open-jdk --childModules || true
    else
        "$HUB" -- --headless install-modules --version 2020.3.48f1 --module android android-sdk-ndk-tools android-open-jdk --childModules || true
    fi
    unity_ready || fail "Unity didn't finish installing. Open Unity Hub, install 2020.3.48f1 with Android Build Support (with its SDK, NDK and OpenJDK), then double-click this again."
fi
echo "Unity is ready."

step "2 of 7: Finding your copy of the game"
GAME=""
is_game() {
    [ -f "$1/Contents/Resources/Data/globalgamemanagers" ] &&
        grep -qi "Classic Remastered" <<< "$(defaults read "$1/Contents/Info" CFBundleName 2>/dev/null)"
}
# Steam, then anywhere usual: Applications, Downloads, Desktop, Documents.
for app in "$HOME/Library/Application Support/Steam/steamapps/common"/*/*.app /Applications/*.app "$HOME/Applications"/*.app "$HOME/Downloads"/*.app "$HOME/Desktop"/*.app "$HOME/Documents"/*.app; do
    is_game "$app" && { GAME="$app"; break; }
done
if [ -z "$GAME" ]; then
    echo "I couldn't find it on my own."
    echo "Drag your Baldi's Basics Classic Remastered app (or its game folder)"
    echo "into this window, then press Return:"
    read -r GAME
    # A dragged-in path: no spaces or quotes round it, and "\ " back to " ".
    GAME="$(printf '%s' "$GAME" | sed -e 's/^[[:space:]]*//' -e 's/[[:space:]]*$//' -e "s/^'//" -e "s/'$//" -e 's/\\\(.\)/\1/g')"
fi
[ -e "$GAME" ] || fail "That game wasn't found: $GAME"
if ! is_game "$GAME"; then
    for app in "$GAME"/*.app; do is_game "$app" && { GAME="$app"; break; }; done
fi
is_game "$GAME" || fail "The mod needs Baldi's Basics Classic Remastered. This is something else: $GAME"
echo "Using: $GAME"

step "3 of 7: Unpacking your copy (about 5 minutes)"
RIPPER_DIR="$WORK/AssetRipper"
if [ ! -x "$RIPPER_DIR/AssetRipper.GUI.Free" ]; then
    ARCH=$( [ "$(uname -m)" = "arm64" ] && echo arm64 || echo x64 )
    mkdir -p "$RIPPER_DIR"
    curl -L --fail -o "$WORK/ripper.tar.xz" "https://github.com/AssetRipper/AssetRipper/releases/download/$RIPPER_VERSION/AssetRipper_mac_$ARCH.tar.xz" || fail "Couldn't download AssetRipper. Check the internet."
    tar -xf "$WORK/ripper.tar.xz" -C "$RIPPER_DIR"
    xattr -dr com.apple.quarantine "$RIPPER_DIR" 2>/dev/null || true
    chmod +x "$RIPPER_DIR/AssetRipper.GUI.Free"
fi
RIP="$WORK/Unpacked"
PROJECT="$RIP/ExportedProject"
# Written once your copy is completely unpacked, with the mod's version in it.
# Another version, or anything that stopped half way: start again from your copy.
UNPACKED="$WORK/.unpacked"
if [ "$(cat "$UNPACKED" 2>/dev/null)" != "$MOD_VERSION" ] || [ -f "$PROJECT/.mod-adding" ]; then
    [ -d "$RIP" ] && echo "Clearing out the last try..."
    rm -f "$UNPACKED"
    rm -rf "${RIP:?}"
fi
if [ ! -d "$PROJECT/Assets" ]; then
    rm -f "$UNPACKED"
    "$RIPPER_DIR/AssetRipper.GUI.Free" --headless --port $PORT > "$WORK/ripper.txt" 2>&1 &
    RIPPER_PID=$!
    for i in $(seq 1 60); do curl -s -o /dev/null "http://localhost:$PORT/" && break; sleep 1; done
    curl -s -o /dev/null --data-urlencode "path=$GAME" "http://localhost:$PORT/LoadFolder" || fail "AssetRipper couldn't open the game."
    curl -s -o /dev/null --data-urlencode "path=$RIP" "http://localhost:$PORT/Export/UnityProject" || fail "AssetRipper couldn't unpack the game."
    kill $RIPPER_PID 2>/dev/null || true
    RIPPER_PID=""
    [ -d "$PROJECT/Assets" ] || fail "Unpacking didn't work. See $WORK/ripper.txt"
    echo "$MOD_VERSION" > "$UNPACKED"
fi
echo "Unpacked."

step "4 of 7: Adding the mod"
if [ ! -f "$PROJECT/.mod-added" ]; then
    touch "$PROJECT/.mod-adding"
    # The same file IDs as the copy the mod was made on.
    perl "$HERE/patches/match-ids.pl" "$PROJECT" "$HERE/patches/original-ids.txt" "$HERE/patches/inner-ids.txt"
    while IFS= read -r gone; do
        [ -n "$gone" ] && rm -rf "${PROJECT:?}/$gone"
    done < "$HERE/patches/files-to-delete.txt"
    cp -R "$HERE/mod-files/." "$PROJECT/"
    # A few of the game's own files the mod uses in other places, copied from your copy.
    while IFS=$'\t' read -r from to; do
        [ -n "$from" ] && mkdir -p "$(dirname "$PROJECT/$to")" && cp "$PROJECT/$from" "$PROJECT/$to"
    done < "$HERE/patches/copy-from-game.txt"
    # Each copy's .meta files have their own timestamps; without them the changes fit any copy.
    find "$PROJECT/Assets" -name '*.meta' -exec perl -ni -e 'print unless /^timeCreated: \d+$/' {} +
    # The mod's changes inside the game's scripts, prefabs, scenes and settings.
    ( cd "$PROJECT" && patch -p1 --forward --batch --no-backup-if-mismatch -r - -i "$HERE/patches/game-changes.patch" < /dev/null ) > "$WORK/patch.txt" 2>&1 || fail "The mod doesn't fit this copy of the game. Is it the newest Classic Remastered? The details are in $WORK/patch.txt"
    cp "$HERE/patches/manifest.json" "$PROJECT/Packages/manifest.json"
    # Meta's VR system for the Quest, from Unity's own package site.
    curl -L --fail -o "$WORK/oculus.tgz" "https://download.packages.unity.com/com.unity.xr.oculus/-/com.unity.xr.oculus-1.13.1.tgz" || fail "Couldn't download the Oculus package."
    mkdir -p "$WORK/oculus" && tar -xzf "$WORK/oculus.tgz" -C "$WORK/oculus"
    rm -rf "${PROJECT:?}/Packages/com.unity.xr.oculus"
    mv "$WORK/oculus/package" "$PROJECT/Packages/com.unity.xr.oculus"
    # The game brings its own copy of Unity's UI code, so the package must not ask for it too.
    perl -0pi -e 's/,\s*"Unity\.ugui"//; s/"Unity\.ugui",\s*//' "$PROJECT/Packages/com.unity.xr.oculus/Runtime/Unity.XR.Oculus.asmdef"
    perl -0pi -e 's/,\s*"com\.unity\.ugui":\s*"1\.0\.0"//' "$PROJECT/Packages/com.unity.xr.oculus/package.json"
    echo "$MOD_VERSION" > "$PROJECT/.mod-added"
    rm -f "$PROJECT/.mod-adding"
fi
echo "Mod added."

step "5 of 7: Building the Quest app (5 to 40 minutes)"
echo "Unity is working in the background. It's slow the first time, that's normal."
rm -f "$PROJECT/Temp/UnityLockfile"
APK="$WORK/Build/apk/BaldiVR.apk"
rm -f "$APK"
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -buildTarget Android -executeMethod ModSetup.SetUpAndBuild -logFile "$WORK/build.txt" || true
if [ ! -f "$APK" ]; then
    if grep -qiE "No valid Unity Editor license|has not been activated with a valid|com\.unity\.editor\.headless" "$WORK/build.txt"; then
        echo "Unity needs you signed in to a free Unity account (one time only)."
        echo "Unity Hub is opening: sign in or make a free account, then double-click this again."
        open -a "Unity Hub" || true
        fail "Sign in to Unity Hub first. (The details are in $WORK/build.txt)"
    fi
    grep -m1 "error CS" "$WORK/build.txt" || true
    fail "The build didn't finish. The details are in $WORK/build.txt"
fi
echo "Built."

[ -n "$BALDIVR_NOINSTALL" ] && { echo "Built: $APK"; exit 0; }
step "6 of 7: Getting the Quest installer tool"
ADB="$WORK/platform-tools/adb"
if [ ! -x "$ADB" ]; then
    curl -L --fail -o "$WORK/platform-tools.zip" "https://dl.google.com/android/repository/platform-tools-latest-darwin.zip" || fail "Couldn't download Google's platform tools."
    unzip -q -o "$WORK/platform-tools.zip" -d "$WORK"
fi

step "7 of 7: Putting it on your Quest"
echo "Plug your Quest into this Mac with a USB-C cable and put it on."
echo "If it asks 'Allow USB debugging?', tick 'Always allow' and press Allow."
tries=0
until "$ADB" devices 2>/dev/null | grep -q "$(printf '\tdevice$')"; do
    tries=$((tries + 1))
    if [ $((tries % 30)) = 0 ]; then
        echo "Still waiting for your Quest. Is Developer Mode on (Meta Horizon phone app)?"
        echo "Is the cable one that carries data? Is it asking 'Allow USB debugging?'"
    fi
    sleep 2
done
"$ADB" install -r "$APK" || fail "Installing on the Quest didn't work. Is Developer Mode on?"

echo
echo "Done! On your Quest: App Library > filter 'Unknown Sources' > Baldi's Basics Private."
echo "If you see two, the new one says version 1.6 in its app info. You can uninstall the other one (its saves go with it)."
read -n 1 -s -r -p "Press any key to close."
