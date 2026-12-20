# Shared settings for the TestFlight scripts. Sourced, not executed.
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(git -C "$HERE" rev-parse --show-toplevel)"
# Gems live in the main checkout, also when the skill runs from a worktree.
MAIN="$(cd "$(git -C "$HERE" rev-parse --path-format=absolute --git-common-dir)/.." && pwd)"
APP_ID="de.thomasmenzl.finanzuebersicht"
TEAM_ID="XY663DU933"
SIGN_ID="Apple Distribution: Thomas Menzl ($TEAM_ID)"
INSTALLER_ID="3rd Party Mac Developer Installer: Thomas Menzl ($TEAM_ID)"
ASC_KEY="$HOME/.appstoreconnect/api_key.json"
BUILD_HOST="${BUILD_HOST:-air}"
REMOTE_DIR="dev/finanzuebersicht-tf"            # relative to $HOME on the build host, recreated per run
WORK="${TF_WORK:-$HOME/dev/finanzuebersicht-testflight}"
OUT="$WORK/current"                             # artifacts of the last run, recreated per run
LOG="$WORK/uploads.log"                         # date, version, commit of every upload

step() { printf '\n== %s\n' "$*"; }
die() { printf 'FAILED: %s\n' "$*" >&2; exit 1; }
remote() { ssh -o ConnectTimeout=10 -o ServerAliveInterval=30 "$BUILD_HOST" "$@"; }

# Ruby tools need Homebrew's portable Ruby and UTF-8 (the checkout path contains an umlaut).
bundled() {
  local ruby=/usr/local/Homebrew/Library/Homebrew/vendor/portable-ruby/current/bin
  local bundler; bundler="$(tail -1 "$ROOT/Gemfile.lock" | tr -d ' ')"
  (cd "$ROOT" && PATH="$ruby:$PATH" LC_ALL=en_US.UTF-8 LANG=en_US.UTF-8 FASTLANE_SKIP_UPDATE_CHECK=1 \
    BUNDLE_PATH="$MAIN/vendor/bundle" bundle "_${bundler}_" exec "$@")
}
asc_status() { bundled ruby "$HERE/asc-status.rb"; }

# find_profile <profile name> -> path of the installed provisioning profile
find_profile() {
  local f
  for f in "$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"/*.*provision* \
           "$HOME/Library/MobileDevice/Provisioning Profiles"/*.*provision*; do
    [ -f "$f" ] || continue
    [ "$(security cms -D -i "$f" 2>/dev/null | plutil -extract Name raw -o - - 2>/dev/null)" = "$1" ] && { echo "$f"; return 0; }
  done
  return 1
}
