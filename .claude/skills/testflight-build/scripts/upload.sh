#!/bin/bash
# Uploads the last successful build.sh result to TestFlight and waits until Apple has processed it.
# Assigns and submits nothing. Can be repeated: a platform already in App Store Connect is skipped.
set -euo pipefail
. "$(dirname "$0")/lib.sh"
[ -f "$OUT/READY" ] || die "no finished build in $OUT, run build.sh first"
read -r V SHA <"$OUT/READY"
caffeinate -i -w $$ &
before="$(asc_status)" || die "App Store Connect not reachable"
has() { grep -qE "^BUILD $1 ${V%.*} ${V//./\\.} $3" <<<"$2"; }
up() { # <name> <ASC platform> <fastlane platform> <artifact arg>
  if has "$2" "$before" ""; then echo "$1: $V is already in App Store Connect, skipped"; return 0; fi
  if bundled fastlane run upload_to_testflight "api_key_path:$ASC_KEY" "$4" "app_identifier:$APP_ID" "app_platform:$3" \
      skip_waiting_for_build_processing:true skip_submission:true >"$OUT/logs/upload-$1.log" 2>&1; then echo "$1: uploaded"
  else echo "$1: upload FAILED"; grep -iE "error|90[0-9]{3}" "$OUT/logs/upload-$1.log" | cut -c1-300 | tail -5; return 1; fi
}
step "Upload $V"
up ios IOS ios "ipa:$OUT/Finanzuebersicht.ipa" & a=$!
up mac MAC_OS osx "pkg:$OUT/Finanzuebersicht.pkg" & b=$!
rc=0; wait $a || rc=1; wait $b || rc=1
[ $rc = 0 ] || die "upload (logs in $OUT/logs). Run upload.sh again, finished platforms are skipped."
step "Wait for processing"
for _ in $(seq 1 30); do
  s="$(asc_status || true)"
  if has IOS "$s" VALID && has MAC_OS "$s" VALID; then
    grep -F " $V " <<<"$s"
    grep -qF " $V " "$LOG" 2>/dev/null || echo "$(date '+%Y-%m-%d %H:%M') $V $SHA" >>"$LOG"
    step "DONE: $V is VALID for iOS and macOS, not assigned, not submitted"; exit 0
  fi
  if grep -qE " ${V//./\\.} (INVALID|FAILED) " <<<"$s"; then grep -F " $V " <<<"$s"; die "Apple rejected the build"; fi
  sleep 30
done
die "still processing after 15 minutes. Run upload.sh again later, it only checks then."
