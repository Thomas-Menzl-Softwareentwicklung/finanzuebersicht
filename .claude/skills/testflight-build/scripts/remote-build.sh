#!/bin/bash
# Runs on the build host: unsigned Store builds for iOS and Mac Catalyst, in parallel.
# Clones from a git bundle, because the version number comes from the git history.
set -uo pipefail
cd "$(dirname "$0")" || exit 1
export DOTNET_ROOT="$HOME/.dotnet11" PATH="$HOME/.dotnet11:/opt/homebrew/bin:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
xcodebuild -version | tr '\n' ' '; echo
for p in ios mac; do git clone -q -b develop src.bundle $p || exit 1; done
P=Finanzuebersicht/Finanzuebersicht.csproj; B=Finanzuebersicht/bin/Release; HERE="$PWD"
( cd ios && dotnet build $P -f net11.0-ios -c Release -p:RuntimeIdentifier=ios-arm64 -p:AppDistribution=Store -p:BuildIpa=false \
    -p:EnableCodeSigning=false -p:CodesignEntitlements= -p:SkipWidgetStoreResign=true -nodeReuse:false > "$HERE/ios.log" 2>&1 \
  && ditto -c -k --keepParent $B/net11.0-ios/ios-arm64/Finanzuebersicht.app "$HERE/ios.zip" ) & ios=$!
( cd mac && dotnet build $P -f net11.0-maccatalyst -c Release -p:AppDistribution=Store -p:CodesignKey=- \
    -p:CodesignEntitlements= -nodeReuse:false > "$HERE/mac.log" 2>&1 \
  && ditto -c -k --keepParent $B/net11.0-maccatalyst/Finanz*.app "$HERE/mac.zip" ) & mac=$!
rc=0
wait $ios && echo "ios build ok" || { echo "ios build FAILED"; rc=1; }
wait $mac && echo "mac build ok" || { echo "mac build FAILED"; rc=1; }
[ $rc = 0 ] || grep -hE "(^| |: )error " ios.log mac.log | sed 's/ \[.*//' | sort -u | cut -c1-300 | head -20
exit $rc
