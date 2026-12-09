#!/usr/bin/env python3
"""Final read-only check before submitting a release for App Store review.

Compares what App Store Connect holds (dumped by `fastlane release_check`)
with the repository: build = develop commit, store texts = fastlane/metadata,
store screenshots = the rendered files in fastlane/screenshots-store and
fastlane/screenshots-mac-store. Exits 1 when anything differs.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import subprocess
import sys
import tempfile
import urllib.request
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
METADATA = REPO / "fastlane" / "metadata"
SHOTS = {"IOS": REPO / "fastlane" / "screenshots-store", "MAC_OS": REPO / "fastlane" / "screenshots-mac-store"}
LIMITS_CS = REPO / "Finanzuebersicht.Core" / "Licensing" / "FreeTierLimits.cs"
TEXT_FIELDS = ["description", "keywords", "promotional_text", "release_notes", "marketing_url", "support_url"]
APP_INFO_FIELDS = ["subtitle", "privacy_url"]
CHAR_LIMITS = {"keywords": 100, "promotional_text": 170, "description": 4000, "release_notes": 4000}
EULA = "itunes/dev/stdeula"
SHOTS_PER_SET = 7


def _read(path: Path) -> str | None:
    return path.read_text(encoding="utf-8").strip() if path.is_file() else None


def _locales(metadata: Path) -> list[str]:
    return sorted(p.name for p in metadata.iterdir() if p.is_dir() and re.fullmatch(r"[a-z]{2}-[A-Z]{2}", p.name))


def compare_texts(platform: str, asc_locs: dict, metadata: Path) -> list[str]:
    findings = []
    for locale in _locales(metadata):
        if locale not in asc_locs:
            findings.append(f"{platform} {locale}: missing in ASC")
            continue
        for field in TEXT_FIELDS:
            local = _read(metadata / locale / f"{field}.txt")
            if local is None:
                continue
            remote = (asc_locs[locale].get(field) or "").strip()
            if local != remote:
                findings.append(f"{platform} {locale} {field}: ASC differs from fastlane/metadata")
    return findings


def compare_app_info(app_info: list, metadata: Path) -> list[str]:
    findings = []
    for entry in app_info:
        for field in APP_INFO_FIELDS:
            local = _read(metadata / entry["locale"] / f"{field}.txt")
            if local is not None and local != (entry.get(field) or "").strip():
                findings.append(f"app info {entry['locale']} {field}: ASC {entry.get(field)!r}, local {local!r}")
    return findings


def check_limits(asc_locs: dict) -> list[str]:
    findings = []
    for locale, fields in sorted(asc_locs.items()):
        for field, limit in CHAR_LIMITS.items():
            length = len(fields.get(field) or "")
            if length > limit:
                findings.append(f"{locale} {field}: {length} chars > {limit}")
        if EULA not in (fields.get("description") or ""):
            findings.append(f"{locale} description: missing Apple Standard EULA link")
    return findings


def check_free_tier(descriptions: dict, limits_cs: str) -> list[str]:
    names = ["MaxAccounts", "MaxRecurringTransactions", "MaxSparZiele", "MaxTemplates"]
    values = [re.search(rf"{n}\s*=\s*(\d+)", limits_cs).group(1) for n in names]
    sequence = re.compile(r".*?".join(rf"(?<!\d){v}(?!\d)" for v in values))
    findings = []
    for locale, text in sorted(descriptions.items()):
        if not any(sequence.search(line) for line in (text or "").splitlines()):
            findings.append(f"{locale} description: free tier numbers {'/'.join(values)} from FreeTierLimits.cs not found")
    return findings


def compare_screenshots(platform: str, asc_locs: dict, shots_root: Path, expected_count: int = SHOTS_PER_SET) -> list[str]:
    findings = []
    for locale, loc in sorted(asc_locs.items()):
        folder = shots_root / locale
        local = {}
        if folder.is_dir():
            local = {hashlib.md5(p.read_bytes()).hexdigest(): p.name for p in sorted(folder.glob("*.png"))}
        for display, shots in sorted(loc.get("shots", {}).items()):
            where = f"{platform} {locale} {display}"
            if len(shots) != expected_count:
                findings.append(f"{where}: {len(shots)} screenshots, expected {expected_count}")
            states = {s.get("state") for s in shots} - {"COMPLETE"}
            if states:
                findings.append(f"{where}: states {sorted(map(str, states))}")
            names = []
            for s in shots:
                name = local.get(s.get("md5"))
                if name is None:
                    findings.append(f"{where}: {s.get('file')} is not a local file (checksum {s.get('md5')})")
                else:
                    names.append(name)
            if names != sorted(names):
                findings.append(f"{where}: order differs from local file order")
    return findings


def check_builds(platform: str, builds: list, expected_version: str) -> list[str]:
    if not builds:
        return [f"{platform}: no builds in ASC"]
    newest = builds[0]
    findings = []
    if newest["v"] != expected_version:
        findings.append(f"{platform} newest build {newest['v']}, expected {expected_version}")
    if newest.get("state") != "VALID":
        findings.append(f"{platform} build {newest['v']} is {newest.get('state')}")
    if newest.get("expired"):
        findings.append(f"{platform} build {newest['v']} is expired")
    return findings


def check_stamps(stamps: dict, expected_version: str) -> tuple[list[str], str | None]:
    """All binaries must carry one stamp <version>+<sha>; returns findings and that sha."""
    findings = []
    shas = []
    for name, found in sorted(stamps.items()):
        ok = [s for s in found if s.startswith(f"{expected_version}+")]
        if len(found) != 1 or not ok:
            findings.append(f"{name}: version stamp {sorted(found) or 'missing'}, expected {expected_version}+<sha>")
        shas += [s.split("+", 1)[1] for s in ok]
    sha = shas[0] if shas else None
    for name, found in sorted(stamps.items()):
        if sha and found and found != {f"{expected_version}+{sha}"} and not any(name in f for f in findings):
            findings.append(f"{name}: version stamp {sorted(found)}, other binaries {expected_version}+{sha}")
    return findings, sha


NON_APP_PREFIXES = ("docs/", "fastlane/", "scripts/", ".github/", ".claude/")


def app_changes(changed: list[str]) -> list[str]:
    """Files that end up in the app binary (everything except docs, tooling, store listing and tests)."""
    return [
        f for f in changed
        if not f.startswith(NON_APP_PREFIXES) and not f.endswith(".md") and "/" in f and "Tests" not in f.split("/")[0]
    ]


STAMP = re.compile(rb"\d+\.\d+\.\d+\+[0-9a-f]{10}(?![0-9a-f])")


def stamps_in_ipa(ipa: Path) -> set[str]:
    found = set()
    with zipfile.ZipFile(ipa) as z:
        for name in z.namelist():
            if name.endswith(".dll") and name.rsplit("/", 1)[-1].startswith("Finanzuebersicht"):
                found.update(m.decode() for m in STAMP.findall(z.read(name)))
    return found


def stamps_in_dir(root: Path) -> set[str]:
    found = set()
    for dll in root.rglob("Finanzuebersicht*.dll"):
        found.update(m.decode() for m in STAMP.findall(dll.read_bytes()))
    return found


def stamps_in_pkg(pkg: Path) -> set[str]:
    with tempfile.TemporaryDirectory() as temp:
        out = Path(temp) / "x"
        subprocess.run(["pkgutil", "--expand-full", str(pkg), str(out)], check=True, capture_output=True)
        return stamps_in_dir(out)


def collect_urls(app_info: list, asc_locs: dict) -> dict[str, set[str]]:
    """Every URL in the listing, with the locales whose page language it must match."""
    urls: dict[str, set[str]] = {}
    for entry in app_info:
        urls.setdefault(entry["privacy_url"], set()).add(entry["locale"])
    for locale, fields in asc_locs.items():
        urls.setdefault(fields["support_url"], set()).add(locale)
        urls.setdefault(fields["marketing_url"], set())
        for url in re.findall(r"https://\S+", fields.get("description") or ""):
            urls.setdefault(url, set())
            if EULA not in url:
                urls[url].add(locale)
    return urls


def check_urls(app_info: list, asc_locs: dict) -> list[str]:
    urls = collect_urls(app_info, asc_locs)
    findings = []
    for url, locales in sorted(urls.items()):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "release-check"}), timeout=20) as r:
                html = r.read(4096).decode("utf-8", "replace")
                status = r.status
        except Exception as error:  # noqa: BLE001 - report any network failure
            findings.append(f"{url}: {error}")
            continue
        if status != 200:
            findings.append(f"{url}: HTTP {status}")
        lang = re.search(r'<html[^>]*\blang="([a-z]{2})', html)
        for locale in sorted(locales):
            if lang and lang.group(1) != locale[:2]:
                findings.append(f"{url}: page language {lang.group(1)}, used by listing {locale}")
    return findings


def contact_sheets(out: Path) -> list[Path]:
    from PIL import Image

    out.mkdir(parents=True, exist_ok=True)
    written = []
    for platform, root in SHOTS.items():
        for folder in sorted(p for p in root.iterdir() if p.is_dir()):
            files = sorted(folder.glob("*.png"))
            groups = {}
            for f in files:
                groups.setdefault(f.name.rsplit("-0", 1)[0] if platform == "IOS" else "mac", []).append(f)
            rows = []
            for group in groups.values():
                width = 330 if platform == "IOS" else 620
                images = [Image.open(f).convert("RGB") for f in group]
                rows.append([i.resize((width, round(i.height * width / i.width))) for i in images])
            sheet_w = max(sum(i.width + 10 for i in r) for r in rows)
            sheet_h = sum(max(i.height for i in r) + 10 for r in rows)
            sheet = Image.new("RGB", (sheet_w, sheet_h), "#888")
            y = 0
            for r in rows:
                x = 0
                for i in r:
                    sheet.paste(i, (x, y))
                    x += i.width + 10
                y += max(i.height for i in r) + 10
            path = out / f"{platform.lower()}-{folder.name}.jpg"
            sheet.save(path, quality=85)
            written.append(path)
    return written


def git(*args: str) -> str:
    return subprocess.run(["git", "-C", str(REPO), *args], check=True, capture_output=True, text=True).stdout.strip()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--asc", type=Path, required=True, help="JSON written by `fastlane release_check`")
    parser.add_argument("--ipa", type=Path, help="uploaded iOS .ipa")
    parser.add_argument("--mac-pkg", type=Path, help="uploaded Mac .pkg")
    parser.add_argument("--version", help="expected build version, e.g. 1.28.10 (default: from the stamps)")
    parser.add_argument("--branch", default="origin/develop")
    parser.add_argument("--sheets", type=Path, help="write contact sheets of all store screenshots here")
    parser.add_argument("--no-network", action="store_true")
    args = parser.parse_args()

    asc = json.loads(args.asc.read_text(encoding="utf-8"))
    develop = git("rev-parse", "--short=10", args.branch)
    findings = []
    if git("rev-parse", "HEAD") != git("rev-parse", args.branch):
        findings.append(f"working tree HEAD is not {args.branch}; local metadata may not be the release state")

    stamps = {}
    if args.ipa:
        stamps["ios"] = stamps_in_ipa(args.ipa)
    if args.mac_pkg:
        stamps["mac"] = stamps_in_pkg(args.mac_pkg)
    version = args.version
    if not version:
        versions = {s.split("+")[0] for found in stamps.values() for s in found}
        if len(versions) != 1:
            print("pass --version or --ipa/--mac-pkg so the expected build version is known", file=sys.stderr)
            return 2
        version = versions.pop()
    stamp_findings, build_sha = check_stamps(stamps, version)
    findings += stamp_findings
    build_note = "unknown (pass --ipa/--mac-pkg)"
    if build_sha is None:
        findings.append("build commit unknown: pass the uploaded --ipa and --mac-pkg")
    elif build_sha == develop:
        build_note = f"{build_sha} = {args.branch}"
    else:
        changed = git("diff", "--name-only", build_sha, args.branch).splitlines()
        app = app_changes(changed)
        build_note = f"{build_sha}; {args.branch} is {develop} with {len(changed)} changed files since, {len(app)} in the app"
        if app:
            findings.append(f"app code changed since build commit {build_sha}: " + ", ".join(app[:10]))

    findings += compare_app_info(asc["app_info"], METADATA)
    limits_cs = LIMITS_CS.read_text(encoding="utf-8")
    for platform, data in asc["platforms"].items():
        locs = data["locs"]
        findings += check_builds(platform, data["builds"], version)
        if data["version"].get("assigned") not in (None, version):
            findings.append(f"{platform}: build {data['version']['assigned']} assigned, expected {version}")
        findings += compare_texts(platform, locs, METADATA)
        findings += check_limits({f"{platform} {k}": v for k, v in locs.items()})
        findings += check_free_tier({f"{platform} {k}": v.get("description") for k, v in locs.items()}, limits_cs)
        findings += compare_screenshots(platform, locs, SHOTS[platform])
        if not args.no_network and platform == "IOS":
            findings += check_urls(asc["app_info"], locs)

    print(f"build {version} from {build_note}")
    for platform, data in asc["platforms"].items():
        v = data["version"]
        print(f"{platform}: version {v['string']} {v['state']} release={v['release']} assigned={v['assigned']} newest build={data['builds'][0]['v'] if data['builds'] else None}")
        for locale, loc in sorted(data["locs"].items()):
            print(f"  {locale}: " + ", ".join(f"{d}={len(s)}" for d, s in sorted(loc['shots'].items())))
    if args.sheets:
        for path in contact_sheets(args.sheets):
            print(f"sheet {path}")
    if findings:
        print("\nFINDINGS:")
        print("\n".join(f"- {f}" for f in findings))
        return 1
    print("\nRelease check passed: ASC matches develop.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
