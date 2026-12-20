#!/bin/bash
# Signs the unsigned Store bundles inside-out and checks signature and entitlements.
# usage: sign.sh <ios .app> <mac .app> <Platforms dir of the built commit> <version x.y.z>
set -euo pipefail
. "$(dirname "$0")/lib.sh"
IOS="$1"; MAC="$2"; PLATFORMS="$3"; V="$4"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
IOS_PROFILE="$(find_profile "iOS Team Store Provisioning Profile: $APP_ID")" || die "iOS Store profile missing"
MAC_PROFILE="$(find_profile "Mac Catalyst Team Store Provisioning Profile: $APP_ID")" || die "Mac Store profile missing"
sign() { codesign --force --sign "$SIGN_ID" --timestamp=none "$@" 2>"$TMP/err" || { cat "$TMP/err" >&2; return 1; }; }
sign_all() { while IFS= read -r -d '' f; do sign "$f"; done; }

MARKETING_VERSION="${V%.*}" CURRENT_PROJECT_VERSION="$V" \
  bash "$PLATFORMS/iOS/sign-widget-store.sh" "$IOS/PlugIns/QuickExpenseWidget.appex" >"$TMP/widget" 2>&1 || { cat "$TMP/widget"; die "widget signing"; }
[ ! -d "$IOS/Frameworks" ] || find "$IOS/Frameworks" -maxdepth 1 \( -name '*.framework' -o -name '*.dylib' \) -print0 >"$TMP/fw"
[ ! -s "$TMP/fw" ] || sign_all <"$TMP/fw"
find "$IOS" -maxdepth 1 -name '*.dylib' -print0 >"$TMP/ios"; sign_all <"$TMP/ios"
cp "$IOS_PROFILE" "$IOS/embedded.mobileprovision"
sign --entitlements "$PLATFORMS/iOS/Entitlements.plist" "$IOS"

xattr -cr "$MAC"
cp "$MAC_PROFILE" "$MAC/Contents/embedded.provisionprofile"
cp "$PLATFORMS/MacCatalyst/Entitlements.plist" "$TMP/mac.plist"
/usr/libexec/PlistBuddy -c "Add :com.apple.application-identifier string $TEAM_ID.$APP_ID" \
  -c "Add :com.apple.developer.team-identifier string $TEAM_ID" "$TMP/mac.plist"
find "$MAC/Contents" -name '*.dylib' -print0 >"$TMP/macl"; sign_all <"$TMP/macl"
sign --entitlements "$TMP/mac.plist" "$MAC"

for A in "$IOS/PlugIns/QuickExpenseWidget.appex" "$IOS" "$MAC"; do
  codesign --verify --deep --strict "$A" || die "signature of $(basename "$A")"
  codesign -d --entitlements :- "$A" 2>/dev/null >"$TMP/ent.plist"
  security cms -D -i "$(find "$A" -maxdepth 2 -name 'embedded.*provision*' -print -quit)" 2>/dev/null >"$TMP/prof.plist"
  python3 - "$TMP/ent.plist" "$TMP/prof.plist" <<'PY' || die "entitlements of $(basename "$A") not covered by its profile"
import plistlib, sys
ent = plistlib.load(open(sys.argv[1], 'rb')); prof = plistlib.load(open(sys.argv[2], 'rb'))['Entitlements']
def covered(k, v):
    if k.startswith('com.apple.security.') and k != 'com.apple.security.application-groups': return True  # sandbox keys are not in profiles
    a = prof.get(k)
    if isinstance(a, list): return '*' in a or set(v if isinstance(v, list) else [v]) <= set(a)
    return a is not None and (a == '*' or a == v)
bad = {k: v for k, v in ent.items() if not covered(k, v)}
if not ent or bad: print('not covered:', bad or 'no entitlements at all'); sys.exit(1)
PY
  echo "$(basename "$A") signed"
done
