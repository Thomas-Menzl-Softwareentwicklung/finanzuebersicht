#!/bin/bash
# Runs on the build host: starts the Mac app three times and the iOS app in the simulator.
# No "cmd | grep -q" here: grep ends early, cmd dies of SIGPIPE and pipefail reports a failure.
# HOME is redirected because an app without entitlements would open the real user data.
set -uo pipefail
cd "$(dirname "$0")" || exit 1
export DOTNET_ROOT="$HOME/.dotnet11" PATH="$HOME/.dotnet11:/opt/homebrew/bin:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
APP_ID=de.thomasmenzl.finanzuebersicht; rc=0
mkdir -p smoke && ditto -x -k mac.zip smoke
A="$(find "$PWD/smoke" -maxdepth 1 -name '*.app')"; ok=0
for i in 1 2 3; do
  H="$PWD/smoke/home$i"; mkdir -p "$H"
  HOME="$H" CFFIXED_USER_HOME="$H" "$A/Contents/MacOS/Finanzuebersicht" >/dev/null 2>&1 & p=$!
  sleep 8; kill -0 $p 2>/dev/null && ok=$((ok+1)); kill $p 2>/dev/null; wait $p 2>/dev/null
done
echo "mac starts $ok/3"; [ $ok = 3 ] || rc=1

( cd ios && dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net11.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-arm64 -nodeReuse:false ) > sim.log 2>&1 \
  || { echo "simulator build FAILED"; grep -E "error " sim.log | sort -u | cut -c1-300 | head; exit 1; }
U="${SIM_UDID:-$(xcrun simctl list devices available | grep -E '^ +iPhone [0-9]+ \(' | tail -1 | grep -oE '[0-9A-F-]{36}')}"
[ -n "$U" ] || { echo "no iPhone simulator"; exit 1; }
case "$(xcrun simctl list devices booted)" in *"$U"*) was=1;; *) was=0;; esac
[ $was = 1 ] || xcrun simctl boot "$U"
xcrun simctl bootstatus "$U" >/dev/null
xcrun simctl install "$U" "$(find ios/Finanzuebersicht/bin/Debug/net11.0-ios/iossimulator-arm64 -maxdepth 1 -name '*.app')" && xcrun simctl launch "$U" $APP_ID >/dev/null
sleep 18
case "$(xcrun simctl spawn "$U" launchctl list)" in *"UIKitApplication:$APP_ID"*) echo "iOS start ok";; *) echo "iOS start FAILED"; rc=1;; esac
xcrun simctl io "$U" screenshot sim.png >/dev/null 2>&1
[ $was = 1 ] || xcrun simctl shutdown "$U"
exit $rc
