import hashlib
import importlib.util
import tempfile
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location("release_check", Path(__file__).with_name("release-check.py"))
rc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rc)

FIELDS = {
    "description": "Beschreibung mit 3 Konten, 8 Buchungen, 1 Sparziel und 3 Vorlagen.\nhttps://www.apple.com/legal/internet-services/itunes/dev/stdeula/",
    "keywords": "geld,sparen",
    "promotional_text": "Werbung",
    "release_notes": "Neu",
    "marketing_url": "https://example.test/",
    "support_url": "https://example.test/en/",
}


def write_metadata(root: Path, locale: str, fields: dict) -> None:
    folder = root / locale
    folder.mkdir(parents=True, exist_ok=True)
    for key, value in fields.items():
        (folder / f"{key}.txt").write_text(value + "\n", encoding="utf-8")


def shot(md5: str, state: str = "COMPLETE") -> dict:
    return {"file": "x.png", "md5": md5, "w": 10, "h": 10, "state": state}


class TextTests(unittest.TestCase):
    def test_identical_texts_have_no_findings(self):
        with tempfile.TemporaryDirectory() as temp:
            write_metadata(Path(temp), "de-DE", FIELDS)
            self.assertEqual(rc.compare_texts("IOS", {"de-DE": dict(FIELDS)}, Path(temp)), [])

    def test_changed_field_is_reported_with_locale_and_platform(self):
        with tempfile.TemporaryDirectory() as temp:
            write_metadata(Path(temp), "de-DE", FIELDS)
            asc = dict(FIELDS, keywords="anders")
            findings = rc.compare_texts("MAC_OS", {"de-DE": asc}, Path(temp))
            self.assertEqual(len(findings), 1)
            self.assertIn("MAC_OS de-DE keywords", findings[0])

    def test_locale_missing_in_asc_is_reported(self):
        with tempfile.TemporaryDirectory() as temp:
            write_metadata(Path(temp), "de-DE", FIELDS)
            write_metadata(Path(temp), "fr-FR", FIELDS)
            findings = rc.compare_texts("IOS", {"de-DE": dict(FIELDS)}, Path(temp))
            self.assertTrue(any("fr-FR" in f and "missing in ASC" in f for f in findings))

    def test_app_info_subtitle_and_privacy_url_are_compared(self):
        with tempfile.TemporaryDirectory() as temp:
            write_metadata(Path(temp), "en-US", {"subtitle": "Sub", "privacy_url": "https://example.test/en/privacy.html"})
            info = [{"locale": "en-US", "name": "App", "subtitle": "Sub", "privacy_url": "https://example.test/privacy.html"}]
            findings = rc.compare_app_info(info, Path(temp))
            self.assertEqual(len(findings), 1)
            self.assertIn("en-US privacy_url", findings[0])


class FreeTierTests(unittest.TestCase):
    LIMITS_CS = "MaxAccounts = 3;\nMaxRecurringTransactions = 8;\nMaxSparZiele = 1;\nMaxTemplates = 3;"

    def test_description_with_code_limits_passes(self):
        self.assertEqual(rc.check_free_tier({"de-DE": FIELDS["description"]}, self.LIMITS_CS), [])

    def test_description_with_outdated_limit_is_reported(self):
        text = "Nutze bis zu 3 Konten, 5 Buchungen, 1 Sparziel und 3 Vorlagen."
        findings = rc.check_free_tier({"en-US": text}, self.LIMITS_CS)
        self.assertEqual(len(findings), 1)
        self.assertIn("en-US", findings[0])


class LimitTests(unittest.TestCase):
    def test_keywords_over_100_chars_are_reported(self):
        locs = {"es-ES": dict(FIELDS, keywords="a" * 101)}
        findings = rc.check_limits(locs)
        self.assertEqual(len(findings), 1)
        self.assertIn("es-ES keywords", findings[0])

    def test_description_without_eula_is_reported(self):
        findings = rc.check_limits({"fr-FR": dict(FIELDS, description="ohne")})
        self.assertTrue(any("EULA" in f for f in findings))


class ScreenshotTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        folder = self.root / "de-DE"
        folder.mkdir()
        self.md5 = {}
        for name in ["iPhone 17-01-a.png", "iPhone 17-02-b.png"]:
            (folder / name).write_bytes(name.encode())
            self.md5[name] = hashlib.md5(name.encode()).hexdigest()

    def tearDown(self):
        self.temp.cleanup()

    def test_matching_checksums_in_order_pass(self):
        shots = {"APP_IPHONE_61": [shot(self.md5["iPhone 17-01-a.png"]), shot(self.md5["iPhone 17-02-b.png"])]}
        self.assertEqual(rc.compare_screenshots("IOS", {"de-DE": {"shots": shots}}, self.root, expected_count=2), [])

    def test_wrong_order_is_reported(self):
        shots = {"APP_IPHONE_61": [shot(self.md5["iPhone 17-02-b.png"]), shot(self.md5["iPhone 17-01-a.png"])]}
        findings = rc.compare_screenshots("IOS", {"de-DE": {"shots": shots}}, self.root, expected_count=2)
        self.assertTrue(any("order" in f for f in findings))

    def test_unknown_checksum_count_and_state_are_reported(self):
        shots = {"APP_IPHONE_61": [shot("deadbeef", state="UPLOAD_COMPLETE")]}
        findings = rc.compare_screenshots("IOS", {"de-DE": {"shots": shots}}, self.root, expected_count=2)
        text = "\n".join(findings)
        self.assertIn("not a local file", text)
        self.assertIn("1 screenshots, expected 2", text)
        self.assertIn("UPLOAD_COMPLETE", text)


class BuildTests(unittest.TestCase):
    def test_newest_valid_build_matching_version_passes(self):
        builds = [{"v": "1.28.10", "state": "VALID", "expired": False}, {"v": "1.28.2", "state": "VALID", "expired": False}]
        self.assertEqual(rc.check_builds("IOS", builds, "1.28.10"), [])

    def test_newer_build_than_expected_is_reported(self):
        builds = [{"v": "1.28.11", "state": "VALID", "expired": False}]
        findings = rc.check_builds("MAC_OS", builds, "1.28.10")
        self.assertIn("MAC_OS newest build 1.28.11", findings[0])

    def test_processing_build_is_reported(self):
        findings = rc.check_builds("IOS", [{"v": "1.28.10", "state": "PROCESSING", "expired": False}], "1.28.10")
        self.assertTrue(any("PROCESSING" in f for f in findings))

    def test_stamps_must_all_carry_the_same_version_and_sha(self):
        findings, sha = rc.check_stamps({"ios": {"1.28.10+5db09029fa"}, "mac": {"1.28.10+1111111111"}}, "1.28.10")
        self.assertEqual(len(findings), 1)
        self.assertIn("mac", findings[0])
        self.assertEqual(sha, "5db09029fa")

    def test_missing_stamp_is_reported(self):
        findings, sha = rc.check_stamps({"ios": set()}, "1.28.10")
        self.assertIn("ios", findings[0])
        self.assertIsNone(sha)

    def test_only_app_files_count_as_changes_since_the_build(self):
        changed = ["docs/APP_STORE.md", "fastlane/Fastfile", "fastlane/metadata/en-US/support_url.txt",
                   "scripts/release-check.py", ".gitignore", "README.md",
                   "Finanzuebersicht.Core/Licensing/FreeTierLimits.cs", "Finanzuebersicht/Pages/Dashboard.xaml"]
        self.assertEqual(rc.app_changes(changed),
                         ["Finanzuebersicht.Core/Licensing/FreeTierLimits.cs", "Finanzuebersicht/Pages/Dashboard.xaml"])

    def test_ipa_stamps_come_only_from_app_assemblies(self):
        with tempfile.TemporaryDirectory() as temp:
            ipa = Path(temp) / "a.ipa"
            import zipfile
            with zipfile.ZipFile(ipa, "w") as z:
                z.writestr("Payload/Finanzuebersicht.app/Finanzuebersicht.Core.dll", b"x1.28.10+5db09029fax")
                z.writestr("Payload/Finanzuebersicht.app/Microsoft.Maui.dll", b"x10.0.3+c2435c3e0f00x")
            self.assertEqual(rc.stamps_in_ipa(ipa), {"1.28.10+5db09029fa"})


class UrlTests(unittest.TestCase):
    def test_shared_url_keeps_every_listing_locale(self):
        info = [{"locale": "de-DE", "privacy_url": "https://example.test/privacy.html"},
                {"locale": "en-US", "privacy_url": "https://example.test/privacy.html"}]
        locs = {"en-US": dict(FIELDS)}
        urls = rc.collect_urls(info, locs)
        self.assertEqual(urls["https://example.test/privacy.html"], {"de-DE", "en-US"})
        self.assertEqual(urls["https://example.test/"], set())
        self.assertNotIn("en-US", urls["https://www.apple.com/legal/internet-services/itunes/dev/stdeula/"])


if __name__ == "__main__":
    unittest.main()
