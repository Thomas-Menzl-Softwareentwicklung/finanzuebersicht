#!/bin/bash
# Builds a pushed commit as Store version for iOS and macOS, signs, packages and smoke-tests it.
# Uploads nothing. usage: build.sh [git ref, default origin/develop]
set -euo pipefail
. "$(dirname "$0")/lib.sh"
REF="${1:-origin/develop}"
caffeinate -i -w $$ &

step "Preflight"
git -C "$ROOT" fetch -q origin
SHA="$(git -C "$ROOT" rev-parse --verify -q "$REF^{commit}")" || die "unknown ref $REF"
[ -n "$(git -C "$ROOT" branch -r --contains "$SHA")" ] || die "$REF is not pushed"
git -C "$ROOT" log -1 --format='%h %s' "$SHA"
git -C "$ROOT" merge-base --is-ancestor origin/develop "$SHA" || echo "NOTE: $REF does not contain all of origin/develop"
MARKETING="$(git -C "$ROOT" show "$SHA:version.json" | plutil -extract version raw -o - -)"
ids="$(security find-identity -v)"
case "$ids" in *"$SIGN_ID"*) ;; *) die "certificate missing: $SIGN_ID";; esac
case "$ids" in *"$INSTALLER_ID"*) ;; *) die "certificate missing: $INSTALLER_ID";; esac
remote 'test -x ~/.dotnet11/dotnet && test -x /opt/homebrew/bin/xcodegen' || die "build host $BUILD_HOST unreachable or without ~/.dotnet11 / xcodegen"
asc="$(asc_status)" || die "App Store Connect not reachable"
if grep -qE "^VERSION [A-Z_]+ ${MARKETING//./\\.} READY_FOR_SALE" <<<"$asc"; then
  die "version $MARKETING is already released, its TestFlight train is closed. Raise version.json first."
fi
echo "version $MARKETING is open"

step "Build on $BUILD_HOST, tests here"
rm -rf "$OUT"; mkdir -p "$OUT/ios" "$OUT/mac" "$OUT/logs"
git clone -q --no-checkout "$MAIN" "$OUT/src"
git -C "$OUT/src" fetch -q "$ROOT" "$SHA" 2>/dev/null || true
git -C "$OUT/src" checkout -q -B develop "$SHA"
git -C "$OUT/src" bundle create -q "$OUT/src.bundle" develop
remote "rm -rf ~/$REMOTE_DIR && mkdir -p ~/$REMOTE_DIR"
scp -q "$OUT/src.bundle" "$HERE/remote-build.sh" "$HERE/remote-smoke.sh" "$BUILD_HOST:$REMOTE_DIR/"
( cd "$OUT/src" && DOTNET_ROOT="$HOME/.dotnet11" PATH="$HOME/.dotnet11:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    dotnet test Finanzuebersicht.Tests/Finanzuebersicht.Tests.csproj -c Release ) >"$OUT/logs/tests.log" 2>&1 & tests=$!
built=0; remote "caffeinate -i -s bash ~/$REMOTE_DIR/remote-build.sh" || built=1   # the host sleeps without caffeinate
tested=0; wait $tests || tested=1
grep -E "Passed!|Failed!|error " "$OUT/logs/tests.log" | sort -u | cut -c1-250 | head -10 || true
[ $built = 0 ] || die "build on $BUILD_HOST (full logs there: ~/$REMOTE_DIR/*.log)"
[ $tested = 0 ] || die "tests ($OUT/logs/tests.log)"

step "Sign and package"
scp -q "$BUILD_HOST:$REMOTE_DIR/ios.zip" "$BUILD_HOST:$REMOTE_DIR/mac.zip" "$OUT/"
remote "caffeinate -i -s bash ~/$REMOTE_DIR/remote-smoke.sh" >"$OUT/logs/remote-smoke.log" 2>&1 & smoke=$!
ditto -x -k "$OUT/ios.zip" "$OUT/ios"; ditto -x -k "$OUT/mac.zip" "$OUT/mac"
IOS="$(find "$OUT/ios" -maxdepth 1 -name '*.app')"; MAC="$(find "$OUT/mac" -maxdepth 1 -name '*.app')"
V="$(plutil -extract CFBundleVersion raw -o - "$MAC/Contents/Info.plist")"
for i in "$IOS" "$IOS/PlugIns/QuickExpenseWidget.appex" "$MAC/Contents"; do
  [ "$(plutil -extract CFBundleVersion raw -o - "$i/Info.plist")" = "$V" ] || die "different build numbers in iOS app, widget and Mac app"
done
for i in "$IOS" "$MAC"; do
  dlls=0
  while IFS= read -r -d '' dll; do   # the Mac app has one per architecture
    grep -aqF "$V+${SHA:0:10}" "$dll" || die "$(basename "$i") does not carry the stamp $V+${SHA:0:10}"; dlls=$((dlls+1))
  done < <(find "$i" -name Finanzuebersicht.dll -print0)
  [ $dlls -gt 0 ] || die "$(basename "$i") contains no Finanzuebersicht.dll"
done
echo "version $V, commit ${SHA:0:10}"
bash "$HERE/sign.sh" "$IOS" "$MAC" "$OUT/src/Finanzuebersicht/Platforms" "$V"
mkdir "$OUT/Payload" "$OUT/pkg"
ditto "$IOS" "$OUT/Payload/Finanzuebersicht.app"
(cd "$OUT" && ditto -c -k --keepParent Payload Finanzuebersicht.ipa)
# productbuild writes an empty package if the bundle name is NFC, so use the NFD form.
NFD="$(python3 -c 'import unicodedata; print(unicodedata.normalize("NFD", "Finanzübersicht.app"))')"
ditto "$MAC" "$OUT/pkg/$NFD"
productbuild --component "$OUT/pkg/$NFD" /Applications --sign "$INSTALLER_ID" "$OUT/Finanzuebersicht.pkg" >"$OUT/logs/productbuild.log" 2>&1 || die "productbuild"
files="$(pkgutil --payload-files "$OUT/Finanzuebersicht.pkg" | wc -l | tr -d ' ')"
[ "$files" -gt 500 ] || die "Mac package is empty ($files files)"
echo "ipa $(du -h "$OUT/Finanzuebersicht.ipa" | cut -f1), pkg $(du -h "$OUT/Finanzuebersicht.pkg" | cut -f1) with $files files"

step "Start test"
# The unsigned copy, with a throwaway HOME: without it the app would open the real user data.
mkdir "$OUT/smoke"; ditto -x -k "$OUT/mac.zip" "$OUT/smoke"
A="$(find "$OUT/smoke" -maxdepth 1 -name '*.app')"; H="$OUT/smoke/home"; mkdir "$H"; ok=0
for i in 1 2; do
  HOME="$H" CFFIXED_USER_HOME="$H" "$A/Contents/MacOS/Finanzuebersicht" >/dev/null 2>&1 & p=$!
  sleep 7; if kill -0 $p 2>/dev/null; then ok=$((ok+1)); kill $p; fi; wait $p 2>/dev/null || true
done
echo "this Mac ($(uname -m)): starts $ok/2"
rs=0; wait $smoke || rs=1
sed "s/^/$BUILD_HOST: /" "$OUT/logs/remote-smoke.log"
scp -q "$BUILD_HOST:$REMOTE_DIR/sim.png" "$OUT/" || true
[ $ok = 2 ] && [ $rs = 0 ] || die "start test"
rm -rf "$OUT/Payload" "$OUT/pkg" "$OUT/smoke" "$OUT/src.bundle"
remote "rm -rf ~/$REMOTE_DIR"
echo "$V $SHA" >"$OUT/READY"
step "READY: $V (${SHA:0:10}), not uploaded"
echo "screenshot: $OUT/sim.png"
[ ! -f "$LOG" ] || echo "last upload: $(tail -1 "$LOG")"
