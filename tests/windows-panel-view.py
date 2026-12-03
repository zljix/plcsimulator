"""Regression test for the published ZIP using Windows .NET Framework and Edge."""
import re
import subprocess
import tempfile
import time
from pathlib import Path
from zipfile import ZipFile

from playwright.sync_api import expect, sync_playwright


ROOT = Path(__file__).resolve().parents[1]
HOST = Path(__file__).with_name("windows-panel-host.ps1")


def launch_host(executable, endpoint):
    process = subprocess.Popen([
        "powershell.exe", "-NoProfile", "-STA", "-File", str(HOST),
        str(executable), str(endpoint),
    ])
    for _ in range(150):
        if process.poll() is not None:
            raise RuntimeError(f"Windows host exited with {process.returncode}")
        if endpoint.is_file() and (url := endpoint.read_text(encoding="utf-8-sig").strip()):
            return process, url
        time.sleep(0.2)
    process.kill()
    process.wait()
    raise TimeoutError("Windows host did not open the panel")


def check_restart(browser, executable, folder, run, expanded, change):
    endpoint = folder / f"address-{run}"
    process, url = launch_host(executable, endpoint)
    try:
        # A fresh browser context cannot inherit storage from the previous host.
        with browser.new_context() as context:
            page = context.new_page()
            with page.expect_response(lambda r: r.url.endswith("/api/panel-view")) as initial:
                page.goto(url)
            assert initial.value.json() == {"ok": True, "expanded": expanded}
            toggle = page.locator("#r5Full")
            expect(toggle).to_have_attribute("aria-pressed", str(expanded).lower())
            expect(page.locator("#r5Power")).to_have_attribute("aria-pressed", "false")
            if change:
                with page.expect_response(lambda r: r.url.endswith("/api/panel-view")) as saved:
                    toggle.click()
                assert saved.value.json() == {"ok": True, "expanded": not expanded}
                expect(toggle).to_have_attribute("aria-pressed", str(not expanded).lower())
            if run == 1:
                page.locator("#r5Power").click()
                page.locator("#r5Branch").click()
                page.locator("#r5Face [data-r5-key=START]").click()
                lamp = page.locator('#r5Loads [data-lamp="H1"]')
                expect(lamp).to_have_attribute("data-on", "true")
                page.locator("#r5Face [data-r5-key=STOP]").click()
                expect(lamp).to_have_attribute("data-on", "false")
    finally:
        Path(str(endpoint) + ".stop").touch()
        try:
            assert process.wait(timeout=20) == 0
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait()
            raise


def main():
    readme = (ROOT / "README.md").read_text(encoding="utf-8")
    archive = re.search(r"\[Windows x64\]\((downloads/[^)]+\.zip)\)", readme).group(1)
    with tempfile.TemporaryDirectory() as work, sync_playwright() as driver:
        folder = Path(work)
        with ZipFile(ROOT / archive) as package:
            package.extractall(folder)
        exe = folder / "PLC_panel_1212C" / "PLCpanel.exe"
        with driver.chromium.launch(channel="msedge") as browser:
            check_restart(browser, exe, folder, 1, expanded=False, change=True)
            check_restart(browser, exe, folder, 2, expanded=True, change=True)
            check_restart(browser, exe, folder, 3, expanded=False, change=False)


if __name__ == "__main__":
    main()
