"""Panel-side V14 checks. Expected Q values stand in for the operator's manual entries."""
import json
from pathlib import Path
from zipfile import ZipFile

from playwright.sync_api import expect

ROOT = Path(__file__).resolve().parents[1]
KIT = ROOT / "downloads/PLC700_R5_Provjera_V14_E06_E11.zip"

# S0, START pressed, STOP pressed, expected Rad. Keep one stable scan per row.
DIGITAL = (
    (0, 0, 0, 0), (1, 0, 0, 0), (1, 1, 0, 1),
    (1, 0, 0, 1), (1, 0, 1, 0), (1, 1, 1, 0),
    (1, 1, 0, 0), (1, 0, 0, 0), (1, 1, 0, 1),
)
# S0, P1 in tenths of a volt, observed panel word, enable set in SIM, expected H1.
ANALOG = (
    (1, 49, 13548, 1, 0), (1, 50, 13824, 1, 1), (1, 51, 14100, 1, 1),
    (1, 51, 14100, 0, 0), (1, 51, 14100, 1, 1), (1, 49, 13548, 1, 0),
    (0, 49, 0, 0, 0),
)


def check_panel(page):
    page.locator("#r5Example").select_option("e06")
    page.locator("#r5Files").evaluate("el => el.open = true")
    page.locator("#v14Manual").check()
    page.locator("#r5Power").click()
    branch = page.locator("#r5Branch")
    lamp = page.locator('#r5Loads [data-lamp="H1"]')
    q0 = page.locator("#v14Q0")
    snapshot = page.locator("#v14Snapshot")

    def supply(on):
        if (branch.get_attribute("aria-pressed") == "true") != bool(on):
            branch.click()

    def transfer(on, value):
        if on:
            q0.set_checked(bool(value))
        else:
            expect(q0).to_be_disabled()
            expect(q0).not_to_be_checked()
        expect(lamp).to_have_attribute("data-on", str(bool(value)).lower())

    for number, (on, start, stop, q) in enumerate(DIGITAL, 1):
        supply(on)
        branch.focus()
        (page.keyboard.down if start else page.keyboard.up)("a")
        (page.keyboard.down if stop else page.keyboard.up)("s")
        page.locator("#v14Capture").click()
        expect(snapshot).to_contain_text(f"%I0.0={int(on and start)}")
        expect(snapshot).to_contain_text(f"%I0.1={int(on and not stop)}")
        if number in (3, 5):
            # A change in the panel inputs must not execute a hidden local FB.
            expect(lamp).to_have_attribute("data-on", "false" if number == 3 else "true")
        transfer(on, q)
    page.keyboard.up("a")
    expect(snapshot).to_contain_text("%I0.0=1")
    expect(page.locator("#v14Inputs")).to_contain_text("%I0.0=0")
    supply(0)
    page.locator("#r5Example").select_option("e11")
    page.locator("#potDial1").press("Home")
    for number, (on, percent, word, sim_enable, q) in enumerate(ANALOG, 1):
        supply(on)
        if on:
            page.locator("#r5Range0").fill(str(percent))
        page.locator("#v14Capture").click()
        expect(snapshot).to_contain_text(f"%IW64={word} ")
        expect(snapshot).to_contain_text("%IW66=0")
        expect(snapshot).to_contain_text(f"%I1.4={on}")
        if number == 4:
            assert sim_enable == 0 and on == 1
            expect(q0).to_be_checked()
        transfer(on, q)
    expect(page.locator("#v14Q1")).not_to_be_checked()
    page.locator("#v14Manual").uncheck()
    page.locator("#r5Power").click()


def check_record(browser, folder):
    folder = Path(folder)
    sources = {"Provjera_V14.html": "Provjera_V14/Provjera_V14.html",
               "FB_E06.scl": "PLC700_R5/FB_E06.scl", "FB_E11.scl": "Analog/FB_E11.scl"}
    with ZipFile(KIT) as bundle:
        assert bundle.testzip() is None and set(bundle.namelist()) == set(sources)
        for name, source in sources.items():
            assert bundle.read(name) == (ROOT / "TIA" / source).read_text(encoding="utf-8").encode("utf-8")
        bundle.extractall(folder)
    with browser.new_context(accept_downloads=True, offline=True, viewport={"width": 1200, "height": 800}) as context:
        page = context.new_page()
        page.set_default_timeout(4500)
        errors = []
        page.on("pageerror", lambda error: errors.append(str(error)))
        page.goto((folder / "Provjera_V14.html").as_uri())
        expect(page.locator("#status")).to_have_text("Čeka školska očitanja.")
        expect(page.locator('[data-state="empty"]')).to_have_count(16)
        page.locator("#D1-q").select_option("0")
        expect(page.locator("#D1-status")).to_have_attribute("data-state", "partial")
        page.locator("#e06-phase").select_option("compile_error")
        expect(page.locator("#status")).to_contain_text("zapreka")
        page.locator("#notes").fill("Testni zapis preglednika")
        page.reload()
        expect(page.locator("#e06-phase")).to_have_value("compile_error")
        expect(page.locator("#notes")).to_have_value("Testni zapis preglednika")

        for i, (on, start, stop, q) in enumerate(DIGITAL, 1):
            page.locator(f"#D{i}-inputs").select_option(f"{int(on and start)}/{int(on and not stop)}")
            page.locator(f"#D{i}-q").select_option(str(q))
            page.locator(f"#D{i}-h1").select_option(str(q))
        for i, (on, percent, word, sim_enable, q) in enumerate(ANALOG, 1):
            page.locator(f"#A{i}-raw").fill(str(word) if i != 2 else "13 824")
            page.locator(f"#A{i}-enable").select_option(str(sim_enable))
            page.locator(f"#A{i}-q").select_option(f"{q}/0")
            page.locator(f"#A{i}-h1").select_option(str(q))
        expect(page.locator('[data-state="match"]')).to_have_count(16)
        for lesson in ("e06", "e11"):
            page.locator(f"#{lesson}-phase").select_option("run")
        expect(page.locator("#status")).to_contain_text("Dopuni podatke")
        page.locator("#panel").fill("Samostalni R5 v2.1")
        for field, value in {"step7":"V14 SP1", "plcsim":"V14 SP1", "cpu":"6ES7214-1BG40-0XB0",
                             "firmware":"V4.2", "date":"2026-01-15"}.items():
            page.locator("#" + field).fill(value)
        expect(page.locator("#status")).to_contain_text("Sva unesena očitanja podudaraju se")
        page.locator("#cpu").fill("6ES7214-1HG40-0XB0")
        expect(page.locator("#status")).to_contain_text("za drugi profil")
        page.locator("#cpu").fill("6ES7 214-1BG40-0XB0")
        expect(page.locator("#status")).to_contain_text("Sva unesena očitanja podudaraju se")
        page.locator("#D7-q").select_option("1")
        page.locator("#A2-h1").select_option("0")
        page.locator("#A4-enable").select_option("1")
        expect(page.locator('[data-state="mismatch"]')).to_have_count(3)

        with page.expect_download() as downloaded:
            page.locator("#save").click()
        file = downloaded.value
        data = json.loads(file.path().read_bytes())
        assert data["experiments"]["e06"]["steps"][6] == {
            "id": "D7", "observed": {"inputs":"1/1", "q":"1", "h1":"0"}, "state":"mismatch"}
        page.once("dialog", lambda dialog: dialog.accept())
        page.locator("#clear").click()
        expect(page.locator("#A2-raw")).to_have_value("")
        # Imported summaries are untrusted. Re-evaluate the original observations.
        data["experiments"]["e06"]["steps"][6]["state"] = "match"
        page.locator("#load").set_input_files({"name":"zapisnik.json","mimeType":"application/json","buffer":json.dumps(data).encode()})
        expect(page.locator("#ioMessage")).to_contain_text("Otvoren zapisnik")
        expect(page.locator('[data-state="mismatch"]')).to_have_count(3)
        page.locator("#load").set_input_files({"name":"neispravno.json","mimeType":"application/json","buffer":b"{}"})
        expect(page.locator("#ioMessage")).to_contain_text("nije učitan")
        expect(page.locator("#D7-q")).to_have_value("1")
        page.emulate_media(media="print")
        expect(page.locator("#A2-raw-print")).to_be_visible()
        expect(page.locator("#A2-raw-print")).to_have_text("13 824")
        expect(page.locator("#save")).to_be_hidden()
        page.emulate_media(media="screen")
        page.set_viewport_size({"width":390, "height":844})
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
        assert not errors, errors
