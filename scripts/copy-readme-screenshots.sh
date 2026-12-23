#!/usr/bin/env bash
# Copy German demo screenshots (Mac, iPhone, iPad) into docs/screenshots/ for the README.
# Prerequisite: bundle exec fastlane screenshots and ./scripts/capture-mac-screenshots.sh
# (see docs/APP_STORE.md). The Windows image comes from the "Windows Starttest" workflow.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SHOTS="${FASTLANE_DIR:-${ROOT}/fastlane}"
IOS="${SHOTS}/screenshots/de-DE"
MAC="${SHOTS}/screenshots-mac/de-DE"
DEST="${ROOT}/docs/screenshots"

declare -a PAIRS=(
  "${MAC}/01-dashboard.png:mac-dashboard.png"
  "${MAC}/02-transactions.png:mac-transaktionen.png"
  "${MAC}/11-fixed-costs.png:mac-fixkosten.png"
  "${MAC}/06-savings.png:mac-sparziele.png"
  "${IOS}/iPhone 17-01-dashboard.png:iphone-dashboard.png"
  "${IOS}/iPhone 17-02-transactions.png:iphone-transaktionen.png"
  "${IOS}/iPhone 17-11-fixed-costs.png:iphone-fixkosten.png"
  "${IOS}/iPhone 17-10-month-review.png:iphone-monatsrueckblick.png"
  "${IOS}/iPad Pro 13-inch (M5)-01-dashboard.png:ipad-dashboard.png"
)

mkdir -p "$DEST"

missing=0
for pair in "${PAIRS[@]}"; do
  src_file="${pair%:*}"
  dest_name="${pair##*:}"
  if [[ ! -f "$src_file" ]]; then
    echo "Fehlt: ${src_file}" >&2
    missing=$((missing + 1))
    continue
  fi
  cp "$src_file" "${DEST}/${dest_name}"
  echo "  $(basename "$src_file") → ${dest_name}"
done

if [[ "$missing" -gt 0 ]]; then
  echo "${missing} Aufnahme(n) fehlen, siehe docs/APP_STORE.md (Screenshot-Automatisierung)." >&2
  exit 1
fi
