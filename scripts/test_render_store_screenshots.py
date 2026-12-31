import importlib.util
import tempfile
import unittest
from pathlib import Path
from PIL import Image, ImageDraw

spec = importlib.util.spec_from_file_location("renderer", Path(__file__).with_name("render-store-screenshots.py"))
renderer = importlib.util.module_from_spec(spec)
spec.loader.exec_module(renderer)


def capture(size):
    """Grey page with a title bar and white cards, like the real app screens."""
    image = Image.new("RGB", size, "#f2f2f7")
    draw = ImageDraw.Draw(image)
    w, h = size
    draw.rectangle((0, 0, w, h * 0.06), fill="#ffffff")
    for card in range(6):
        top = h * (0.1 + card * 0.14)
        draw.rectangle((w * 0.03, top, w * 0.97, top + h * 0.1), fill="#ffffff")
    return image


class StoreScreenshotTests(unittest.TestCase):
    def captures(self, root):
        for locale in renderer.LOCALES:
            folder = root / locale
            folder.mkdir(parents=True)
            for name in ["01-dashboard", "10-month-review", "11-fixed-costs", "08-accounts", "09-import", "02-transactions", "06-savings"]:
                capture((1280, 800)).save(folder / (name + ".png"))

    def test_renders_all_languages_and_keeps_raw_dimensions_and_content(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            self.captures(root / "raw")
            count = renderer.render(root / "raw", root / "store")
            self.assertEqual(count, 28)
            for locale in renderer.LOCALES:
                files = sorted((root / "store" / locale).glob("*.png"))
                self.assertEqual(len(files), 7)
                self.assertIn("fixed-costs", files[1].name)
                self.assertIn("transactions", files[2].name)
                self.assertIn("fixed-costs", files[5].name)
                self.assertFalse(any("accounts" in f.name for f in files))
                self.assertFalse(any("settings" in f.name for f in files))
                with Image.open(files[0]) as image:
                    self.assertEqual(image.size, (1280, 800))
                    self.assertEqual(image.getpixel((2, 798)), renderer.background(image.size).getpixel((2, 798)))
            with Image.open(root / "raw/de-DE/01-dashboard.png") as raw:
                self.assertEqual(raw.getpixel((0, 100)), (242, 242, 247))

    def test_cashflow_is_labelled_as_pro_only_where_it_is_visible(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            for prefix in ("iPhone 17-", "iPad Pro 13-inch (M5)-", ""):
                for locale in renderer.LOCALES:
                    (root / locale).mkdir(exist_ok=True)
                    for source in ["01-dashboard", "10-month-review", "11-fixed-costs", "08-accounts", "09-import", "02-transactions", "06-savings"]:
                        Image.new("RGB", (64, 40)).save(root / locale / f"{prefix}{source}.png")
            storyboard = renderer.json.loads((renderer.ROOT / "fastlane/screenshot-storyboard.json").read_text())
            for _, file, _, caption in renderer.prepare_jobs(root, storyboard):
                if "fixed-costs" in file.name:
                    # The hint cards are Pro on every device; the cash flow column only exists on iPad and Mac.
                    self.assertIn("feature", caption, file.name)
                    cashflow = any(word in caption["feature"] for word in ("CASH", "CAJA", "TRÉSORERIE"))
                    self.assertEqual(cashflow, not file.name.startswith("iPhone"), file.name)

    def test_transparent_window_corners_use_composition_background(self):
        with tempfile.TemporaryDirectory() as temp:
            raw = Path(temp) / "window.png"
            Image.new("RGBA", (1280, 800), (0, 0, 0, 0)).save(raw)
            image = renderer.compose(raw, {"title": "Overview", "detail": "Real app capture"}, renderer.find_font())
            self.assertEqual(image.getpixel((640, 780)), renderer.background(image.size).getpixel((640, 780)))

    def test_focus_finds_the_requested_cards(self):
        image = capture((1000, 2000))
        left, top, right, bottom = renderer.find_card(image, 0.046, 2, 4)
        self.assertEqual((left, right), (30, 971))
        self.assertAlmostEqual(top, 480, delta=1)
        self.assertAlmostEqual(bottom, 1241, delta=1)

    def test_focus_fails_when_the_screen_has_fewer_cards(self):
        with self.assertRaisesRegex(ValueError, "adjust FOCUS"):
            renderer.find_card(capture((1000, 2000)), 0.046, 9, 9)

    def test_incomplete_capture_does_not_replace_existing_outputs(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            self.captures(root / "raw")
            (root / "raw/en-US/09-import.png").unlink()
            old = root / "store/de-DE/old.png"
            old.parent.mkdir(parents=True)
            old.write_bytes(b"previous-output")
            with self.assertRaisesRegex(ValueError, "Incomplete"):
                renderer.render(root / "raw", root / "store")
            self.assertEqual(old.read_bytes(), b"previous-output")

    def test_refuses_an_entire_device_missing_from_one_language(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            self.captures(root / "raw")
            for source in list((root / "raw/de-DE").glob("*.png")):
                (source.parent / ("iPhone-" + source.name)).write_bytes(source.read_bytes())
            with self.assertRaisesRegex(ValueError, "Device groups differ"):
                renderer.render(root / "raw", root / "store")

    def test_refuses_output_inside_raw_capture_tree(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            with self.assertRaisesRegex(ValueError, "separate"):
                renderer.render(root, root / "store")


if __name__ == "__main__":
    unittest.main()
