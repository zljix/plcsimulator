"""Regression test for the published ZIP using Windows .NET Framework and Edge."""
import json
import math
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


def check_roadworks(page):
    page.locator("#openRoad").click()
    page.locator('[data-road="works"]').click()
    page.locator("#roadPause").click()
    lamps = page.locator("#roadHeads span")
    next_phase = page.locator("#roadNext")

    def expect_lamps(a, b):
        expect(lamps.nth(0)).to_have_text("PLC A · Smjer A · " + a)
        expect(lamps.nth(1)).to_have_text("PLC B · Smjer B · " + b)

    expect_lamps("crveno", "crveno")
    for timestamp, a, b in [
        ("0:12,0", "zeleno", "crveno"),
        ("4:57,0", "žuto", "crveno"),
        ("5:00,0", "crveno", "crveno"),
        ("5:12,0", "crveno", "zeleno"),
        ("9:57,0", "crveno", "žuto"),
        ("10:00,0", "crveno", "crveno"),
        ("10:12,0", "zeleno", "crveno"),
    ]:
        next_phase.click()
        expect(page.locator("#roadTime")).to_have_text(timestamp)
        expect_lamps(a, b)
    page.locator("#worksMessages summary").click()
    received = page.locator("#worksMessages tbody tr")
    expect(received.nth(0)).to_contain_text("5:12")
    expect(received.nth(1)).to_contain_text("10:12")

    for _ in range(3):
        next_phase.click()
    expect_lamps("crveno", "zeleno")
    page.locator('#roadDialog [data-reference="wire"]').click()
    board = page.locator("#mountBoard")
    for side, green in [("A", "0"), ("B", "1")]:
        expect(board.locator(f'[data-address="PLC {side} · %Q0.2"] .pale')).to_have_text(green)
    page.locator("#refLad").click()
    for cpu, tag in [("0", "PartnerZavrsio"), ("1", "DozvolaOdA")]:
        page.locator("#refCpu").select_option(cpu)
        expect(page.locator("#refGrid")).to_contain_text(tag)
    page.locator("#refClose").click()

    page.locator("#worksToggle").click()
    next_phase.click()
    expect(next_phase).to_be_disabled()
    expect_lamps("crveno", "crveno")
    page.locator("#worksToggle").click()
    expect(page.locator("#roadRemain")).to_contain_text("0:12")
    expect_lamps("crveno", "crveno")
    next_phase.click()
    expect_lamps("zeleno", "crveno")
    page.locator("#roadTia").click()
    expect(page.locator("#tiaProfile")).to_have_value("works")
    expect(page.locator("#instance")).to_have_value("RADOVI_A")
    expect(page.locator("#instanceB")).to_have_value("RADOVI_B")


def check_potentiometers(page):
    page.locator("#r5Power").click()
    switch = page.locator('#r5Face [data-r5-key="S0"]')
    branch = page.locator("#r5Branch")
    for lesson, dial_index in [("e11", 0), ("e12", 1)]:
        page.locator("#r5Example").select_option(lesson)
        switch.click()
        expect(branch).to_have_attribute("aria-pressed", "true")
        dial = page.locator(f"#potDial{dial_index}")
        dial.scroll_into_view_if_needed()
        lamp = page.locator('#r5Loads [data-lamp="H1"]')

        def move_to(angle):
            angle = math.radians(angle)
            x, y = dial.evaluate(
                "(dial, xy) => {const p = new DOMPoint(...xy).matrixTransform(dial.getScreenCTM()); return [p.x, p.y];}",
                [24 * math.sin(angle), -24 * math.cos(angle)],
            )
            page.mouse.move(x, y)

        move_to(135)
        page.mouse.down()
        expect(dial).to_have_attribute("aria-valuenow", "10")
        for angle in [165, 179, -179, -135]:
            move_to(angle)
            expect(dial).to_have_attribute("aria-valuenow", "10")
            if lesson == "e11":
                expect(lamp).to_have_attribute("data-on", "true")
        page.mouse.up()

        move_to(-135)
        page.mouse.down()
        expect(dial).to_have_attribute("aria-valuenow", "0")
        for angle in [-179, 179, 135]:
            move_to(angle)
            expect(dial).to_have_attribute("aria-valuenow", "0")
        page.mouse.up()

        move_to(0)
        page.mouse.down()
        page.mouse.up()
        expect(dial).to_have_attribute("aria-valuenow", "5")
        dial.press("ArrowDown")
        expect(dial).to_have_attribute("aria-valuenow", "4.9")
        dial.press("End")
        expect(dial).to_have_attribute("aria-valuenow", "10")
        reading = page.locator(f"#potRead{dial_index}")
        expect(reading).to_have_text("10,00 V")
        switch.press("Space")
        expect(branch).to_have_attribute("aria-pressed", "false")
        expect(reading).to_have_text("0,00 V")
    page.locator("#r5Power").click()


def check_analog_bridge_mock(page):
    # Browser-to-host protocol test: route replies are synthetic, NOT Siemens SDK.
    seen = []
    def reply(route):
        command = route.request.url.rsplit("/", 1)[-1]
        if command == "connect-ai":
            seen.append(("connect", route.request.post_data))
            a = b = 0
            en = False
        elif command == "tick-ai":
            q = json.loads(route.request.post_data)
            assert len(q["bits"]) == 8
            assert 0 <= q["ai0"] <= 27648 and 0 <= q["ai1"] <= 27648
            a, b, en = q["ai0"], q["ai1"], q["aiEnable"]
            seen.append(("tick", q))
        else:
            seen.append(("disconnect", None))
            route.fulfill(json={"ok": True})
            return
        h1 = en and 6912 <= a < 20736
        h2 = en and a >= 20736
        route.fulfill(json={"ok": True, "state": "Run", "analogSupported": True,
                            "inputByteBits": "00000000",
                            "outputBits": f"{int(h1)}{int(h2)}0000",
                            "ai0": a, "ai1": b, "aiEnable": en})

    routes = ["**/api/connect-ai", "**/api/tick-ai", "**/api/disconnect"]
    for pattern in routes:
        page.route(pattern, reply)
    try:
        page.locator("#r5Example").select_option("e13")
        page.locator("#r5EditOpen").click()
        page.locator("#r5EdApply").click()
        expect(page.locator("#r5Example")).to_have_value("student")
        page.locator("#r5Power").click()
        page.locator("#r5Files").evaluate("(e) => e.open = true")
        expect(page.locator("#r5Scl")).to_contain_text("FB_E13.scl")
        page.locator("#r5Link").click()
        expect(page.locator("#r5AnalogStatus")).to_contain_text("API AI0 0 / AI1 0 / dozvola 0")
        page.locator("#r5Branch").click()
        dial = page.locator("#potDial0")
        dial.press("Home")
        expect(page.locator("#r5AnalogStatus")).to_contain_text("API AI0 0 /")
        dial.press("End")
        expect(page.locator("#r5AnalogStatus")).to_contain_text("API AI0 27648 /")
        expect(page.locator('#r5Loads [data-lamp="H2"]')).to_have_attribute("data-on", "true")
        page.locator("#r5Branch").click()
        expect(page.locator("#r5AnalogStatus")).to_contain_text("API AI0 0 / AI1 0 / dozvola 0")
        page.locator("#r5Unlink").click()
        expect(page.locator("#r5AnalogStatus")).to_contain_text("API: —")
        assert any(k == "connect" for k, v in seen)
        assert any(k == "tick" and v["ai0"] == 27648 and v["aiEnable"] for k, v in seen)
        assert any(k == "disconnect" for k, v in seen)
        page.locator("#r5Power").click()
    finally:
        for pattern in routes:
            page.unroute(pattern, reply)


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
            if run == 1:
                page.locator("#r5Example").select_option("e06")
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
            if run == 3:
                check_potentiometers(page)
                check_analog_bridge_mock(page)
                check_roadworks(page)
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
        subprocess.run(['powershell.exe', '-NoProfile', '-File', str(Path(__file__).with_name('windows-analog-encoding.ps1')), str(exe)], check=True)
        with driver.chromium.launch(channel="msedge") as browser:
            check_restart(browser, exe, folder, 1, expanded=False, change=True)
            check_restart(browser, exe, folder, 2, expanded=True, change=True)
            check_restart(browser, exe, folder, 3, expanded=False, change=False)


if __name__ == "__main__":
    main()
