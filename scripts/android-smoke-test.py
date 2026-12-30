#!/usr/bin/env python3
"""Starts the Android app in a running emulator and takes a screenshot per main screen.

1. Release build: does the app start and stay open on a fresh device, and is an expense
   that is saved like a person would do it still there after a restart?
2. Debug build with --screenshot-demo: opens each demo scene and waits for the marker file
   that ScreenshotDemoBootstrap writes once the screen is loaded.
Exits with 1 if a start, a scene or an expected text is missing. All checks run before that.
"""
import argparse
import os
import pathlib
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

PACKAGE = "de.thomasmenzl.finanzuebersicht"
ACTIVITY = f"{PACKAGE}/{PACKAGE}.MainActivity"
SCENES = ["dashboard", "transactions", "recurring", "fixed-costs", "management", "accounts", "savings",
          "settings", "month-review", "quick-expense", "import", "create-transaction"]
# A list can stay empty although its data is loaded, so these scenes must also show a known demo entry.
EXPECTED = {"transactions": "REWE", "recurring": "Netflix", "management": "Lebensmittel",
            "accounts": "Sparkonto", "savings": "Notgroschen"}
# Apple-only features must not show up on Android.
UNEXPECTED = {"settings": ["iCloud", "Käufe", "Mitteilungen", "App-Sperre", "Widgets"]}


def adb(*args, check=True, binary=False):
    result = subprocess.run(["adb", *args], capture_output=True, timeout=180)
    if check and result.returncode:
        raise RuntimeError(f"adb {' '.join(args)}: {result.stderr.decode(errors='replace').strip()}")
    return result.stdout if binary else result.stdout.decode(errors="replace").strip()


def wait_until(condition, what, seconds=90):
    deadline = time.time() + seconds
    while time.time() < deadline:
        value = condition()
        if value:
            return value
        time.sleep(1)
    raise RuntimeError(f"Timeout after {seconds} s waiting for {what}")


def nodes():
    adb("shell", "uiautomator", "dump", "/sdcard/ui.xml", check=False)
    dump = adb("exec-out", "cat", "/sdcard/ui.xml", check=False)
    try:
        return list(ET.fromstring(dump).iter("node"))
    except ET.ParseError:
        return []


def texts():
    return [value for node in nodes() for value in (node.get("text"), node.get("content-desc")) if value]


def tap(node):
    left, top, right, bottom = map(int, re.findall(r"\d+", node.get("bounds")))
    adb("shell", "input", "tap", str((left + right) // 2), str((top + bottom) // 2))


def find(text):
    """The elements with this text, description or AutomationId."""
    return [node for node in nodes() if text in (
        node.get("text"), node.get("content-desc"), node.get("resource-id").split("/")[-1])]


def tap_text(text):
    tap(wait_until(lambda: find(text), f"'{text}'", 30)[0])
    time.sleep(2)


class Test:
    def __init__(self, output):
        self.output = output
        self.results = []

    def screenshot(self, name):
        (self.output / f"{name}.png").write_bytes(adb("exec-out", "screencap", "-p", binary=True))
        (self.output / f"{name}.txt").write_text("\n".join(texts()), encoding="utf-8")

    def start(self, arguments=""):
        adb("shell", "am", "force-stop", PACKAGE)
        adb("shell", f"setprop debug.finanzuebersicht.args '{arguments}'")
        adb("logcat", "-c", check=False)
        adb("shell", "am", "start", "-W", "-n", ACTIVITY)

    def run(self, name, steps):
        started = time.time()
        detail = ""
        try:
            steps()
            if not adb("shell", "pidof", PACKAGE, check=False):
                raise RuntimeError("App is no longer running")
        except Exception as error:  # every scene is reported, also after a failure
            detail = str(error).replace("\n", " ")
            self.screenshot(f"{name}-failed")
            print(f"Visible in {name}: {' | '.join(texts())}")
        (self.output / f"{name}.log").write_text(adb("logcat", "-d", check=False), encoding="utf-8")
        self.results.append((name, not detail, round(time.time() - started, 1), detail))
        print(f"{'FAILED' if detail else 'OK    '} {name} {detail}", flush=True)

    def install(self, apk):
        adb("uninstall", PACKAGE, check=False)
        adb("install", apk)

    def first_start(self):
        self.start()
        time.sleep(20)
        self.screenshot("release-first-start")
        if not texts():
            raise RuntimeError("No text found")

    def booking(self):
        """Needs the English device language of a new emulator."""
        tap_text("Skip")
        tap_text("fab.schnell")
        inputs = wait_until(lambda: [n for n in nodes() if n.get("class") == "android.widget.EditText"], "the form", 30)
        tap(inputs[0])
        adb("shell", "input", "text", "12.34")
        tap(inputs[1])
        adb("shell", "input", "text", "Smoketest")
        time.sleep(1)
        # The first press may only close the keyboard.
        for _ in range(2):
            if not find("Keep editing"):
                adb("shell", "input", "keyevent", "BACK")
                time.sleep(2)
        self.screenshot("booking-back")
        tap_text("Keep editing")
        self.screenshot("booking-form")
        tap_text("Save")
        self.screenshot("booking-saved")
        for step in ("booking-list", "booking-after-restart"):
            if step == "booking-after-restart":
                self.start()
                time.sleep(10)
            tap_text("Transactions")
            wait_until(lambda: any("Smoketest" in text for text in texts()), f"the expense ({step})", 30)
            self.screenshot(step)
            print(f"Visible in {step}: {' | '.join(texts())}")

    def dark(self):
        """In the Release build, because the demo mode always uses the light theme."""
        adb("shell", "cmd", "uimode", "night", "yes")
        try:
            self.start()
            time.sleep(10)
            self.screenshot("release-dark")
        finally:
            adb("shell", "cmd", "uimode", "night", "no")

    def scene(self, scene):
        self.start(f"--screenshot-demo --screenshot-scene {scene} -AppleLanguages (de)")
        marker = f"capture-ready-de-DE-{scene}"

        def ready():
            if not adb("shell", "pidof", PACKAGE, check=False):
                raise RuntimeError("App exited")
            return adb("shell", "run-as", PACKAGE, "find", ".", "-name", marker, check=False)

        wait_until(ready, marker)
        time.sleep(3)
        self.screenshot(scene)
        visible = "\n".join(texts())
        if scene in EXPECTED and EXPECTED[scene] not in visible:
            raise RuntimeError(f"'{EXPECTED[scene]}' is not visible")
        for text in UNEXPECTED.get(scene, []):
            if text in visible:
                raise RuntimeError(f"'{text}' must not appear on Android")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--release-apk", required=True)
    parser.add_argument("--debug-apk", required=True)
    parser.add_argument("--output", type=pathlib.Path, required=True)
    options = parser.parse_args()
    options.output.mkdir(parents=True, exist_ok=True)

    test = Test(options.output)
    test.install(options.release_apk)
    test.run("release-first-start", test.first_start)
    test.run("booking", test.booking)
    test.run("release-dark", test.dark)
    test.install(options.debug_apk)
    for scene in SCENES:
        test.run(scene, lambda: test.scene(scene))

    table = ["| Ansicht | Ergebnis | Sekunden | Details |", "|---|---|---|---|"]
    table += [f"| {name} | {'✅' if ok else '❌'} | {seconds} | {detail} |" for name, ok, seconds, detail in test.results]
    (options.output / "summary.md").write_text("\n".join(table), encoding="utf-8")
    if summary := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(summary, "a", encoding="utf-8") as file:
            file.write("\n".join(table) + "\n")
    return 0 if all(ok for _, ok, _, _ in test.results) else 1


if __name__ == "__main__":
    sys.exit(main())
