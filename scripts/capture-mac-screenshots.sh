#!/usr/bin/env bash
# Capture Mac Catalyst App Store screenshots (16:10) into fastlane/screenshots-mac/.
# Uses Debug app + --screenshot-demo, opens isolated real demo scenes, captures the app window.
#
# Prerequisite (or pass --build):
#   dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net10.0-maccatalyst -c Debug
#
# Output (gitignored):
#   fastlane/screenshots-mac/<locale>/<shot>.png
# ASC accepts 1280×800 or Retina 2560×1600 (this script keeps the native capture size).
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
# SCREENSHOT_MAC_APP: capture another Debug build (not the Store channel, it has no demo scenes).
APP="${SCREENSHOT_MAC_APP:-${HOME}/Applications/Finanzübersicht.app}"
# SCREENSHOT_MAC_ONLY: recapture single shots, e.g. "de-DE/dashboard fr-FR/month-review".
OUT="${ROOT}/fastlane/screenshots-mac"
BUILD=0

for arg in "$@"; do
  case "$arg" in
    --build) BUILD=1 ;;
    -h|--help)
      echo "Usage: $0 [--build]"
      exit 0
      ;;
  esac
done

if [[ "$BUILD" -eq 1 ]] || [[ ! -d "$APP" ]]; then
  echo "Building Mac Catalyst Debug → ~/Applications…"
  (cd "$ROOT" && dotnet build Finanzuebersicht/Finanzuebersicht.csproj -f net10.0-maccatalyst -c Debug --nologo)
fi

if [[ ! -d "$APP" ]]; then
  echo "App not found at ${APP}" >&2
  exit 1
fi

# Only the demo instance: an installed App Store copy has the same name and bundle id.
quit_app() {
  pkill -f "Contents/MacOS/Finanzuebersicht --screenshot-demo" 2>/dev/null || true
  sleep 1.5
}

# CGWindowID of the front Finanzübersicht window (for screencapture -l).
window_id() {
  /usr/bin/swift -e '
import Cocoa
let opts: CGWindowListOption = [.optionOnScreenOnly, .excludeDesktopElements]
guard let info = CGWindowListCopyWindowInfo(opts, kCGNullWindowID) as? [[String: Any]] else { exit(1) }
// Ignore tooltips and transient controls; the first layer-0 window may be tiny.
let windows = info.filter { w in
  guard w[kCGWindowOwnerName as String] as? String == "Finanzübersicht",
        w[kCGWindowLayer as String] as? Int == 0,
        let bounds = w[kCGWindowBounds as String] as? [String: Any],
        let width = bounds["Width"] as? Double,
        let height = bounds["Height"] as? Double else { return false }
  return width >= 600 && height >= 400
}.sorted { lhs, rhs in
  let a = lhs[kCGWindowBounds as String] as! [String: Any]
  let b = rhs[kCGWindowBounds as String] as! [String: Any]
  return (a["Width"] as! Double) * (a["Height"] as! Double) >
         (b["Width"] as! Double) * (b["Height"] as! Double)
}
if let w = windows.first, let id = w[kCGWindowNumber as String] as? Int {
  print(id)
  exit(0)
}
exit(2)
'
}

# An inactive window has grey buttons and a faded toolbar, so never capture one.
activate_app() {
  local pid i
  pid="$(pgrep -f "Contents/MacOS/Finanzuebersicht --screenshot-demo" | head -1)"
  for i in $(seq 1 20); do
    if [[ "$(lsappinfo info -only pid "$(lsappinfo front)")" == *"=${pid}" ]]; then
      return 0
    fi
    osascript -e "tell application \"System Events\" to set frontmost of (first process whose unix id is ${pid}) to true" >/dev/null 2>&1 || open "$APP"
    sleep 0.5
  done
  echo "Could not bring the demo app to the front" >&2
  return 1
}

# The app can lose focus between activation and capture, so check the image itself:
# only an active window has a red close button.
shows_active_window() {
  SHOT="$1" /usr/bin/swift -e '
import Cocoa
guard let data = try? Data(contentsOf: URL(fileURLWithPath: ProcessInfo.processInfo.environment["SHOT"]!)),
      let image = NSBitmapImageRep(data: data) else { exit(2) }
for y in stride(from: 0, to: 80, by: 2) {
  for x in stride(from: 0, to: 100, by: 2) {
    guard let c = image.colorAt(x: x, y: y)?.usingColorSpace(.sRGB) else { continue }
    if c.redComponent > 0.8 && c.greenComponent < 0.5 && c.blueComponent < 0.5 { exit(0) }
  }
}
exit(1)
'
}

capture_shot() {
  local attempt
  for attempt in 1 2 3 4 5; do
    capture_window "$1"
    if shows_active_window "$1"; then
      return 0
    fi
    echo "  Window was inactive, retrying ($attempt)" >&2
  done
  echo "Only inactive windows captured for $1" >&2
  return 1
}

capture_window() {
  local dest="$1"
  activate_app
  # The toolbar fades in after the window buttons turn active.
  sleep 2.5
  local wid
  wid="$(window_id)" || {
    echo "Could not resolve CGWindowID for Finanzübersicht" >&2
    return 1
  }
  mkdir -p "$(dirname "$dest")"
  # -x silent, -l window id, -o no shadow
  screencapture -x -o -l"$wid" "$dest"
  # ASC Mac sizes: 1280×800, 1440×900, 2560×1600, 2880×1800 — normalize Retina 16:10.
  sips -z 1600 2560 "$dest" >/dev/null
  echo "  → $(basename "$dest") ($(sips -g pixelWidth -g pixelHeight "$dest" 2>/dev/null | awk '/pixel/{printf $2" "}'))"
}

launch_demo() {
  local lang="$1" scene="$2"
  local marker="${HOME}/Library/Application Support/Finanzuebersicht/screenshot-demo/capture-ready-${lang}-${scene}"
  quit_app
  rm -f "$marker"
  open "$APP" --args --screenshot-demo --screenshot-scene "$scene" -AppleLanguages "(${lang})"
  local i
  for i in $(seq 1 120); do
    if [[ -f "$marker" ]] && window_id >/dev/null 2>&1; then
      sleep 0.5
      return 0
    fi
    sleep 0.5
  done
  echo "Timed out waiting for screenshot scene ${lang}/${scene}; check crash.log" >&2
  return 1
}

capture_locale() {
  local lang="$1"
  local dir="${OUT}/${lang}"
  mkdir -p "$dir"
  # Stage a complete run before replacing previous raw screenshots.
  local staging
  staging="$(mktemp -d "${OUT}/.capture-${lang}.XXXXXX")"
  local pair scene name
  for pair in \
    "dashboard:01-dashboard" \
    "transactions:02-transactions" \
    "quick-expense:03-quick-expense" \
    "recurring:04-recurring" \
    "management:05-management" \
    "savings:06-savings" \
    "settings:07-settings" \
    "accounts:08-accounts" \
    "import:09-import" \
    "month-review:10-month-review" \
    "fixed-costs:11-fixed-costs"; do
    scene="${pair%%:*}"
    name="${pair#*:}"
    if [[ -n "${SCREENSHOT_MAC_ONLY:-}" && " ${SCREENSHOT_MAC_ONLY} " != *" ${lang}/${scene} "* ]]; then
      continue
    fi
    launch_demo "$lang" "$scene"
    capture_shot "${staging}/${name}.png"
  done
  if compgen -G "${staging}/*.png" >/dev/null; then
    cp "${staging}/"*.png "$dir/"
  fi
  rm -r "$staging"
  quit_app
}

mkdir -p "$OUT"
capture_locale "de-DE"
capture_locale "en-US"
capture_locale "es-ES"
capture_locale "fr-FR"

echo "Done. Raw PNGs under ${OUT}/{de-DE,en-US,es-ES,fr-FR}/"
echo "Render store images: bundle exec fastlane render_store_screenshots_mac"
echo "README: ./scripts/copy-readme-screenshots-mac.sh"
