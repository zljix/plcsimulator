"""User-facing regressions for the classroom layout, transfers, and offline downloads."""
import io
import json
import os
import sys
from pathlib import Path
import tempfile
from zipfile import ZipFile

from playwright.sync_api import expect, sync_playwright

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from build_release import classroom_html
HTML = ROOT / "index.html"
URL = HTML.as_uri()


def download(page, selector):
    with page.expect_download() as result:
        page.locator(selector).click()
    item = result.value
    return item.suggested_filename, item.path().read_bytes()


def power(page, lesson):
    page.goto(URL + "?pokus=" + lesson)
    page.locator("#r5Power").click()
    page.locator("#r5Branch").click()


def lamp(page, label, on):
    expect(page.locator(f'#r5Loads [data-lamp="{label}"]')).to_have_attribute("data-on", str(bool(on)).lower())


def set_dial(page, channel, tenths):
    slider = page.locator(f"#r5Range{channel}")
    slider.press("Home")
    # Use the same input event a native range dispatches while dragging.
    slider.fill(str(tenths))
    expect(page.locator(f"#potDial{channel}")).to_have_attribute("aria-valuenow", f"{tenths / 10:g}")


def test_digital(page):
    page.goto(URL)
    expect(page.locator("#r5Example")).to_have_value("e01")
    expect(page.locator("#r5SmallScreen")).to_have_attribute("aria-label", "KTP700 bez napajanja")
    page.locator("#r5Power").click()
    expect(page.locator("#r5SmallScreen")).to_contain_text("Ulazi i izlazi")
    expect(page.locator("#r5Example")).to_be_enabled()
    page.locator("#r5Branch").click()
    expect(page.locator("#r5Lock")).to_contain_text("S0 na 0")
    page.keyboard.down("a")
    lamp(page, "H1", True)
    page.keyboard.up("a")
    lamp(page, "H1", False)
    power(page, "e06")
    page.keyboard.press("a")
    lamp(page, "H1", True)
    expect(page.locator("#r5Inputs")).to_contain_text("%I0.0 = 0")
    page.keyboard.down("a")
    page.keyboard.press("s")
    lamp(page, "H1", False)
    page.keyboard.up("a")
    page.keyboard.press("a")
    lamp(page, "H1", True)
    page.locator("#r5Branch").click()
    page.locator("#r5Wiring summary").click()
    page.get_by_role("button", name="Odspoji H1- – M7", exact=True).click()
    page.locator("#r5Branch").click()
    page.keyboard.press("a")
    lamp(page, "H1", False)
    expect(page.locator('[data-lamp="H1"]')).to_contain_text("%Q0.0 = 1")
    power(page, "e07")
    move = page.locator('.r5-side [data-r5-key="B1"]')
    for count in range(1, 4):
        move.click()
        lamp(page, "H3", count == 3)
        if count == 1:
            page.wait_for_timeout(200)
            lamp(page, "H3", False)
        move.click()
    page.locator('.r5-side [data-r5-key="S1"]').click()
    lamp(page, "H3", False)


def test_r5_shortcut_release(page):
    power(page, "e01")
    branch = page.locator("#r5Branch")
    branch.focus()
    page.keyboard.down("a")
    lamp(page, "H1", True)
    page.locator("#r5NoteJump").click()
    expect(page.locator("#r5Prediction")).to_be_focused()
    page.keyboard.up("a")
    lamp(page, "H1", False)
    page.keyboard.type("as")
    expect(page.locator("#r5Prediction")).to_have_value("as")
    lamp(page, "H1", False)
    branch.focus()
    page.keyboard.down("a")
    page.keyboard.down("Control")
    page.keyboard.up("a")
    lamp(page, "H1", False)
    page.keyboard.up("Control")


def test_switches_and_sensors(page):
    # Each record distinguishes the held contact from the state after release.
    for lesson, key, label, after_release in [
        ("e02", "d", "H2", False), ("e02", "f", "H2", False),
        ("e05", "l", "H1", True), ("e09", "l", "H3", True), ("e10", "l", "H3", False),
    ]:
        power(page, lesson)
        page.keyboard.down(key)
        lamp(page, label, True)
        page.keyboard.up(key)
        lamp(page, label, after_release)
        if lesson == "e05":
            lamp(page, label, False)  # TOF expires after 3 s.
        if lesson == "e09":
            page.keyboard.press("f")
            lamp(page, label, False)
    power(page, "e03")
    page.locator('.r5-side [data-r5-key="SW1"]').click()
    lamp(page, "H1", True)
    page.keyboard.down("l")
    lamp(page, "H1", False)
    page.keyboard.up("l")
    lamp(page, "H1", True)
    power(page, "e04")
    page.locator('.r5-side [data-r5-key="B1"]').click()
    lamp(page, "H2", False)
    lamp(page, "H2", True)  # 2 s continuous detection.
    page.locator("#r5DetailJump").click()
    page.locator("#r5Target").select_option("plastic")
    lamp(page, "H2", False)
    power(page, "e08")
    page.keyboard.down("a")
    lamp(page, "H2", True)
    lamp(page, "H2", False)  # One 800 ms pulse even with START held.
    page.keyboard.up("a")


def test_analog(page):
    trials = {
        "e11": [(49, 0, 13548, 0, 0), (50, 0, 13824, 1, 0), (51, 0, 14100, 1, 0)],
        "e12": [(59, 60, 16312, 0, 0), (60, 60, 16589, 1, 0), (61, 60, 16865, 1, 0), (0, 0, 0, 1, 0)],
        "e13": [(24, 0, 6636, 0, 0), (25, 0, 6912, 1, 0), (74, 0, 20460, 1, 0), (75, 0, 20736, 0, 1)]
    }
    for lesson, samples in trials.items():
        power(page, lesson)
        for dial0, dial1, raw, h1, h2 in samples:
            if lesson == "e12":
                set_dial(page, 1, dial1)
            set_dial(page, 0, dial0)
            lamp(page, "H1", h1)
            lamp(page, "H2", h2)
            expect(page.locator("#r5SmallScreen")).to_contain_text("AI0  " + str(raw), use_inner_text=False)
        page.locator("#r5Branch").click()
        expect(page.locator("#potRead0")).to_have_text("0,00 V")
        lamp(page, "H1", False)
        lamp(page, "H2", False)


def test_projects(page, url=URL, windows=False):
    for lesson in ("e11", "e12", "e13"):
        page.goto(url + f"?pokus={lesson}&uredi=lad")
        if lesson == "e11":
            page.locator("#r5EdAddr").select_option("%I1.3")
            page.locator("#r5EdSet").click()
        name, raw = download(page, "#r5EdSave")
        bundle = json.loads(raw.decode("utf-8-sig"))
        assert bundle["origin"] == bundle["template"] == lesson
        if windows:
            assert [(s["address"], s["type"]) for s in bundle["tia"]["signals"][:2]] == [("%IW64", "Int"), ("%IW66", "Int")]
        page.locator("#r5EdApply").click()
        for stage in ("transferred", "reopened", "legacy"):
            if stage != "transferred":
                page.goto(url + "?pokus=e01&uredi=fbd")
                if stage == "legacy":
                    bundle.pop("origin")
                    bundle.pop("tia", None)
                    raw = json.dumps(bundle).encode()
                page.locator("#r5EdFile").set_input_files({"name": name, "mimeType": "application/json", "buffer": raw})
                expect(page.locator("#r5EdMsg")).to_contain_text("Otvoreno")
                page.locator("#r5EdApply").click()
            expect(page.locator("#r5Example")).to_have_value("student")
            page.locator("#r5Files summary").click()
            expect(page.locator("#r5AnalogGuide")).to_be_visible()
            if windows:
                file, scl = download(page, "#r5Scl")
                assert file == f"FB_{lesson.upper()}.scl"
                assert scl.decode("utf-8-sig") == (ROOT / "TIA/Analog" / file).read_text(encoding="utf-8-sig")
                _, csv = download(page, "#r5Tags")
                assert b"%IW64" in csv and b"%IW66" in csv
            else:
                expect(page.locator("#r5Scl")).to_be_hidden()
                assert "tia" not in bundle
            if lesson == "e11":
                page.locator("#r5Power").click()
                page.locator("#r5Branch").click()
                set_dial(page, 0, 74)
                lamp(page, "H1", False)
                set_dial(page, 0, 75)
                lamp(page, "H1", True)
    page.goto(url + "?pokus=e01")
    page.locator("#r5Files summary").click()
    expect(page.locator("#r5Scl")).to_be_hidden()


def test_classroom_work(page):
    page.goto(URL + "?pokus=e11")
    page.locator("#r5Files summary").click()
    for selector in ("#r5TiaPackage", "#v14Manual", "#r5Scl"):
        expect(page.locator(selector)).to_be_hidden()
    assert page.get_by_role("link", name="Windows izdanja").count() == 1
    page.locator("#r5Power").click()
    page.locator("#r5Branch").click()
    set_dial(page, 0, 50)
    page.locator("#r5LadOpen").click()
    expect(page.locator("#r5CompareLive")).to_contain_text("13824 ≥ 13 824 → 1")
    page.keyboard.press("Escape")
    page.locator("#r5NoteJump").click()
    page.locator("#r5Prediction").fill("Na pragu očekujem H1.")
    page.locator("#r5Conclusion").fill("Izmjereno 5 V.")
    page.locator("#r5CaptureWork").click()
    name, raw = download(page, "#r5Submit")
    bundle = json.loads(raw.decode("utf-8-sig"))
    assert "AI0=13824" in bundle["work"]["readings"][0]
    page.reload()
    expect(page.locator("#r5Conclusion")).to_have_value("Izmjereno 5 V.")
    page.locator("#r5Review summary").click()
    bundle["wiring"] = []
    files = [{"name": n, "mimeType": "application/json", "buffer": data}
             for n, data in [(name, raw), ("otvoren.plcprog.json", json.dumps(bundle).encode()), ("greska.json", b"{}")]]
    page.locator("#r5Batch").set_input_files(files)
    page.locator("#r5ReviewRun").click()
    results = page.locator("#r5ReviewResults summary")
    expect(results.nth(0)).to_contain_text("Odziv se podudara")
    expect(results.nth(1)).to_contain_text("Odstupanje")
    expect(results.nth(2)).to_contain_text("Odaberi projekt")
    page.goto(URL + "?pokus=e01&uredi=fbd")
    page.locator("#r5EdFile").set_input_files(files[0])
    expect(page.locator("#r5EdMsg")).to_contain_text("Otvoreno")
    page.locator("#r5EdApply").click()
    expect(page.locator("#r5Conclusion")).to_have_value("Izmjereno 5 V.")
    page.set_viewport_size({"width":390,"height":844})
    page.locator("#stationChoiceMobile").select_option("manualStation")
    page.locator('#mainRefLinks [data-reference="wire"]').click()
    page.locator("#mountFit").click()
    assert page.locator(".mount-scroll").evaluate("e => e.scrollWidth <= e.clientWidth+1")
    expect(page.locator('#mountBoard [data-cpu-layout="front-open"]')).to_have_count(1)
    page.goto(URL + "?upute=dva")
    page.wait_for_url("**/windows-izdanja/index.html")
    expect(page.get_by_role("heading", name="Windows izdanja")).to_be_visible()


def test_first_double_lesson(page):
    submissions = []

    def submit():
        name, raw = download(page, "#r5Submit")
        project = json.loads(raw.decode("utf-8-sig"))
        assert project["origin"] in ("e01", "e06") and project["work"]["readings"]
        submissions.append({"name": name, "mimeType": "application/json", "buffer": raw})

    def observe(q, h1, held=False):
        if held:
            page.keyboard.down("a")
        expect(page.locator('#r5Loads [data-lamp="H1"]')).to_contain_text("%Q0.0 = " + str(q))
        lamp(page, "H1", h1)
        page.locator("#r5CaptureWork").click()
        if held:
            page.keyboard.up("a")

    for lesson in ("e01", "e06", "h1a", "h1b"):
        page.goto(URL + "?pokus=" + lesson + "&dvosat=1")
        expect(page.locator("#r5FirstLesson > ol > li")).to_have_count(7)
        expect(page.locator("#r5FirstLesson > ol")).to_be_visible()
        page.locator("#r5Power").click()
        page.locator("#r5Branch").click()
        observe(int(lesson != "h1a"), lesson in ("e01", "e06"), held=True)
        observe(int(lesson in ("e06", "h1b")), lesson == "e06")
        page.locator("#r5NoteJump").click()
        page.locator("#r5Conclusion").fill("Mjerenje " + lesson)
        submit()
        if lesson not in ("h1a", "h1b"):
            continue
        page.locator("#r5Branch").click()
        if lesson == "h1a":
            page.locator("#r5EditOpen").click()
            page.locator("#r5EdNode").select_option(label="  ↳ %I0.2")
            page.locator("#r5EdAddr").select_option("%I0.0")
            page.locator("#r5EdSet").click()
            page.locator("#r5EdApply").click()
        else:
            page.locator("#r5Wiring summary").click()
            page.locator("#r5WireA").select_option("H1-")
            page.locator("#r5WireB").select_option("M7")
            page.locator("#r5ConnectWire").click()
        page.locator("#r5Branch").click()
        page.keyboard.press("a")
        observe(1, True)
        page.keyboard.press("s")
        observe(0, False)
        submit()

    assert len({f["name"] for f in submissions}) == 6
    page.locator("#r5Review summary").click()
    page.locator("#r5Batch").set_input_files(submissions)
    page.locator("#r5ReviewRun").click()
    rows = page.locator("#r5ReviewResults details")
    for i in (0, 1, 3, 5):
        expect(rows.nth(i).locator("summary")).to_contain_text("Odziv se podudara")
    for i, q in ((2, 0), (4, 1)):
        expect(rows.nth(i).locator("summary")).to_contain_text("Odstupanje")
        rows.nth(i).locator("summary").click()
        expect(rows.nth(i).locator("pre")).to_contain_text(f"%Q0.0 = {q}, H1 = 0")


def test_timer_analog_courses(page, url=URL):
    submissions, originals, references = {}, {}, {}
    samples = {
        # A lamp pair gives the physical H1/H2 state. Each row is an independently expected sequence.
        "e04": ("00 00 00 00 00 00 00 01 00", "00 00 00 00 00 01 01 01 00"),
        "e05": ("00 10 10 10 10 10 10 00", "00 10 10 10 10 10 10 00"),
        "e08": ("00 01 01 01 01 01 00 00 00 01 01 00 00 00 00 01", "00 01 01 01 01 01 01 01 00 01 01 01 01 00 00 01"),
        "e11": ("00 00 10 10 10 10 10 10", "00 00 00 00 00 10 10 10"),
        "e12": ("00 10 10 00 10 10 10", "10 00 00 10 00 00 00"),
        "e13": ("00 00 10 10 10 10 10 10 01 01 01", "00 00 00 00 00 10 10 10 01 01 01")
    }
    raw = {
        "e11": [0, 13548, 13824, 14100, 20460, 20736, 21012, 27648],
        "e12": [16312, 16589, 16865, 16589, 16589, 0, 27648],
        "e13": [0, 6636, 6912, 7188, 13548, 13824, 14100, 20460, 20736, 21012, 27648]
    }

    def project_file(selector):
        name, buffer = download(page, selector)
        return {"name": name, "mimeType": "application/json", "buffer": buffer}

    def measure(key, final=False):
        page.locator("#r5SeriesRun").click()
        rows = page.locator("#r5SeriesTable tbody tr").evaluate_all("(rows) => rows.map(row => [...row.cells].map(c => c.textContent))")
        expected = ["/".join(pair) for pair in samples[key][int(final)].split()]
        assert [row[5] for row in rows] == expected, (key, final, rows)
        assert [row[4] for row in rows] == expected
        if key in raw:
            assert [int(row[2]) for row in rows] == raw[key]
            if key == "e12":
                assert [int(row[3]) for row in rows] == [16589, 16589, 16589, 16865, 16312, 0, 27648]
        else:
            by_time = {int(row[0]): row[3] for row in rows}
            if key == "e04":
                pt = 1000 if final else 2000
                assert by_time[600] == f"TON 0/{pt}" and by_time[1699] == f"TON 999/{pt}"
            elif key == "e05":
                assert by_time[2200] == "TOF 0/3000" and by_time[5399] == "TOF 2999/3000"
            else:
                assert by_time[899] == ("TP 799/1500" if final else "TP 799/800")
        page.locator("#r5SeriesSave").click()
        expect(page.locator("#r5SeriesStatus")).to_contain_text("spremljen")
        return len(rows)

    def review(files, good):
        page.locator("#r5Batch").set_input_files(files)
        page.locator("#r5ReviewRun").click()
        rows = page.locator("#r5ReviewResults details")
        for i, matches in enumerate(good):
            expect(rows.nth(i).locator("summary")).to_contain_text("Odziv se podudara" if matches else "Odstupanje")
        expect(rows).to_have_count(len(good))
        return rows

    page.goto(url)
    page.locator("#r5Courses > summary").click()
    page.locator('[data-course-start="e04"]').click()
    expect(page.locator("#r5Example")).to_have_value("e04")
    expect(page.locator("#r5TimerLesson > ol")).to_be_visible()
    page.locator("#r5TimerLesson > summary").click()
    page.locator("#r5CourseJump").click()
    expect(page.locator("#r5TimerLesson > summary")).to_be_focused()

    for key in samples:
        timed = key in ("e04", "e05", "e08")
        number, guide = (2, "#r5TimerLesson") if timed else (3, "#r5AnalogLesson")
        page.goto(url + f"?pokus={key}&dvosat={number}")
        expect(page.locator(guide + " > ol")).to_be_visible()
        expect(page.locator(guide + " > ol > li")).to_have_count(6)
        page.locator(guide + " details > summary").click()
        references[key] = project_file(guide + " [data-r5-solution]")
        page.locator("#r5NoteJump").click()
        page.locator("#r5Prediction").fill("Predviđanje " + key)
        page.locator("#r5Series > summary").click()
        n = measure(key)
        originals[key] = project_file("#r5Submit")
        if key != "e05":
            page.locator("#r5EditOpen").click()
            if key in ("e04", "e08"):
                page.locator("#r5EdNode").select_option("block")
                page.locator("#r5EdParam").fill("1000" if key == "e04" else "1500")
                page.locator("#r5EdParam").press("Tab")
            elif key == "e12":
                page.locator("#r5EdFbd").click()
                page.locator("#r5EdNode").select_option("")
                page.locator("#r5EdNot").click()
            else:
                page.locator("#r5EdNode").select_option("0" if key == "e13" else "")
                page.locator("#r5EdAddr").select_option("%I1.0" if key == "e13" else "%I1.3")
                page.locator("#r5EdSet").click()
            page.locator("#r5EdApply").click()
            expect(page.locator("#r5Example")).to_have_value("student")
            expect(page.locator("#r5SeriesSave")).to_be_hidden()
            measure(key, final=True)
        page.locator("#r5NoteJump").click()
        expect(page.locator("#r5Prediction")).to_have_value("Predviđanje " + key)
        page.locator("#r5Conclusion").fill("Zaključak " + key)
        submissions[key] = project_file("#r5Submit")
        pkg = json.loads(submissions[key]["buffer"].decode("utf-8-sig"))
        assert pkg["origin"] == key and pkg["work"]["conclusion"] == "Zaključak " + key
        notes = pkg["work"]["readings"]
        assert sum(" · osnovni program · " in r for r in notes) == n
        assert sum(" · učenički program · " in r for r in notes) == (0 if key == "e05" else n)

    page.locator("#r5Review > summary").click()
    page.locator("#r5ReviewMode").select_option("course")
    rows = review(list(submissions.values()) + list(originals.values()), [True]*6 + [k == "e05" for k in samples])
    rows.nth(1).locator("summary").click()
    expect(rows.nth(1).locator("pre")).to_contain_text("TOF 2999/3000")
    expect(rows.nth(1).locator("pre")).to_contain_text("Zaključak e05")
    review(list(references.values()), [True]*6)
    close_times = []
    for pt in (2999, 3001):
        pkg = json.loads(submissions["e05"]["buffer"].decode("utf-8-sig"))
        pkg["program"]["networks"][0]["fn"]["value"] = pt
        close_times.append({"name": f"TOF-{pt}.json", "mimeType": "application/json", "buffer": json.dumps(pkg).encode()})
    rows = review(close_times, [False,False])
    for i, t in enumerate((5399, 5400)):
        expect(rows.nth(i).locator("summary")).to_contain_text(f"Odstupanje pri {t} ms")
    page.locator("#r5ReviewMode").select_option("original")
    review([originals["e11"],submissions["e11"]], [True,False])
    page.locator("#r5Reference").set_input_files(references["e11"])
    review([originals["e11"],submissions["e11"]], [False,True])

    # The same voltages with an open lamp return produce a different physical result.
    page.set_viewport_size({"width":390,"height":844})
    page.goto(url + "?pokus=e12&uredi=fbd")
    page.locator("#r5EdFile").set_input_files(submissions["e12"])
    expect(page.locator("#r5EdMsg")).to_contain_text("Otvoreno")
    page.locator("#r5EdApply").click()
    expect(page.locator("#r5Conclusion")).to_have_value("Zaključak e12")
    page.locator("#r5Wiring > summary").click()
    wire = page.locator("#r5WireList li").filter(has_text="H1-")
    wire.get_by_role("button").click()
    page.locator("#r5Series > summary").click()
    page.locator("#r5SeriesRun").click()
    first = page.locator("#r5SeriesTable tbody tr").first.locator("td")
    expect(first.nth(4)).to_have_text("1/0")
    expect(first.nth(5)).to_have_text("0/0")
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
    broken = project_file("#r5Submit")
    page.locator("#r5Review > summary").click()
    page.locator("#r5ReviewMode").select_option("course")
    review([broken], [False])


def test_packages(page, folder):
    import re
    version = re.search(r"^const PANEL_VERSION='([\d.]+)'", HTML.read_text(encoding="utf-8"), re.M)[1]
    name = f"PLC_TIA_PLCSIM_{version}.zip"
    expected = (ROOT / "downloads" / name).read_bytes()
    with ZipFile(ROOT / "downloads" / f"PLC_panel_S7-1200_1214C_v{version}_Windows_x64.zip") as windows:
        prefix = "PLC_panel_1212C/"
        assert windows.testzip() is None
        assert windows.read(prefix + name) == expected
        portable = classroom_html(HTML.read_bytes())
        assert windows.read(prefix + "Panel.html") == portable
        assert portable in windows.read(prefix + "PLCpanel.exe")
        intro = windows.read(prefix + "POCETAK.txt").decode("utf-8-sig")
        assert intro.startswith("PLC PANEL " + version + " ") and name in intro
        windows.extract(prefix + "Panel.html", folder)
    with ZipFile(io.BytesIO(expected)) as package:
        for i in ("11", "12", "13"):
            f = "FB_E" + i + ".scl"
            assert package.read("analog/" + f).decode("utf-8").splitlines() == (ROOT / "TIA/Analog" / f).read_text(encoding="utf-8").splitlines()
        assert "PLC700_R5/FB_E06.scl" in package.namelist()
    portable_url = (folder / prefix / "Panel.html").as_uri()
    test_timer_analog_courses(page, portable_url)
    page.set_viewport_size({"width":1366,"height":768})
    test_projects(page, portable_url, windows=True)
    for url in (portable_url,):
        page.goto(url)
        page.locator("#r5Files summary").click()
        assert download(page, "#r5TiaPackage") == (name, expected)
        page.locator("#manualStation").click()
        page.locator("#live").click()
        page.locator("#tiaSetup summary").click()
        assert download(page, "#tiaAll") == (name, expected)


def test_layout(page):
    for width, height in ((390, 844), (768, 1024), (1366, 768), (1920, 1080)):
        page.set_viewport_size({"width": width, "height": height})
        page.goto(URL + "?pokus=e12")
        if width <= 768:
            expect(page.locator("#stationChoiceMobile")).to_be_visible()
            for selector in ("#r5Example", "#r5Task", "#r5Range0", "#r5Range1", "#r5Loads"):
                box = page.locator(selector).bounding_box()
                assert 0 <= box["y"] and box["y"] + box["height"] <= height, (width, selector, box)
            assert page.locator("#r5Dials output").first.evaluate("n=>parseFloat(getComputedStyle(n).fontSize)") >= 16
            minus = page.get_by_role("button", name="Smanji P1 za 0,1 V").bounding_box()
            assert min(minus["width"], minus["height"]) >= 44
        else:
            page.locator("#r5Fit").click()
            rect = page.locator("#r5Face").bounding_box()
            assert rect["y"] + rect["height"] <= height
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
        assert page.locator("#r5Example").evaluate("(e)=>!!(e.compareDocumentPosition(document.querySelector('[data-jack]'))&Node.DOCUMENT_POSITION_FOLLOWING)")
        assert not page.locator('#r5Face [data-jack][tabindex="0"]').count()
    page.set_viewport_size({"width": 390, "height": 844})
    power(page, "e11")
    page.get_by_role("button", name="Povećaj P1 za 0,1 V").click()
    page.locator("#r5Zoom").click()
    expect(page.locator("#r5Zone")).to_have_value("analog")
    page.locator("#potDial0").press("ArrowUp")
    page.keyboard.press("Escape")
    expect(page.locator("#r5Zoom")).to_be_focused()
    expect(page.locator("#r5Range0")).to_have_value("2")
    expect(page.locator("#r5Branch")).to_have_attribute("aria-pressed", "true")
    page.locator("#r5NoteJump").click()
    page.locator("#r5Prediction").fill("Predviđam 1 na pragu.")
    page.locator("#r5Branch").click()
    page.locator("#r5Example").select_option("e01")
    page.locator("#r5Example").select_option("e11")
    expect(page.locator("#r5Prediction")).to_have_value("Predviđam 1 na pragu.")
    page.locator("#r5Wiring summary").click()
    page.locator("#r5JackEntry").click()
    page.keyboard.press("ArrowRight")
    expect(page.locator("#r5Face [data-jack]").nth(1)).to_be_focused()
    page.keyboard.press("Escape")
    expect(page.locator("#r5JackEntry")).to_be_focused()
    page.locator("#stationChoiceMobile").select_option("manualStation")
    page.locator("#start").click()
    expect(page.locator("#quickRead")).to_contain_text("%Q0.0 = 1 · H1 svijetli")
    page.locator("#return").uncheck()
    expect(page.locator("#quickRead")).to_contain_text("%Q0.0 = 1 · H1 ugašena")
    expect(page.locator("#quickH2")).to_contain_text("%Q0.1")


def test_stations(page):
    page.set_viewport_size({"width": 1280, "height": 720})
    page.goto(URL + "?pokus=radovi")
    page.locator("#roadPause").click()
    expect(page.locator("#roadHeads")).to_contain_text("PLC B")
    expect(page.locator("#roadRemain")).to_contain_text("0:12")
    page.locator('#roadDialog [data-reference="lad"]').click()
    page.locator("#refProject").click()
    for cpu in ("0", "1"):
        page.locator("#refCpu").select_option(cpu)
        nets = page.locator("#refGrid section")
        assert nets.count() == 14
        pick = nets.nth(4).locator(".net-pick")
        pick.click()
        expect(page.locator("#refDialog .net-detail h3")).to_contain_text("PLC " + ("A" if cpu == "0" else "B"))
        size = page.locator("#refDialog .net-detail .lad-name").first.evaluate(
            "n=>parseFloat(getComputedStyle(n).fontSize)*n.getScreenCTM().a")
        assert size >= 16, (cpu, size)
        for rect in nets.evaluate_all("ns=>ns.map(n=>n.getBoundingClientRect().toJSON())"):
            assert rect["y"] >= 0 and rect["bottom"] <= 721
        page.locator("#refDialog .net-detail button").click()
        expect(pick).to_be_focused()
    page.locator("#refClose").click()
    page.locator("#roadNext").click()
    expect(page.locator("#roadHeads span").first).to_contain_text("zeleno")
    page.locator("#worksToggle").click()
    page.locator("#roadNext").click()
    for lamp_node in page.locator("#roadHeads span").all():
        expect(lamp_node).to_contain_text("crveno")
    page.locator("#worksToggle").click()
    expect(page.locator("#roadRemain")).to_contain_text("0:12")
    page.locator("#roadClose").click()
    page.locator("#sortStation").click()
    expect(page.locator("#preset")).to_have_value("A")
    page.locator("#startSortG").click()
    expect(page.locator("#preset")).to_have_value("G")
    page.locator("#placeMetal").click()
    expect(page.locator("#pieceState")).to_contain_text("Metalni")
    page.locator("#openHouse").click()
    expect(page.locator("#homeRoomT")).to_contain_text("zadano")
    page.locator("#plantClose").click()
    page.locator("#openTraffic").click()
    page.locator("#plantPause").click()
    expect(page.locator("#trRemaining")).to_contain_text("Čeka se")
    page.locator("#trCall").click()
    expect(page.locator("#trRemaining")).to_contain_text("Do promjene")


def test_physical_cpu_wiring(page):
    expected = {f"X10.{i}" for i in range(1,21)} | {f"X11.{i}" for i in range(1,4)} | {f"X12.{i}" for i in range(1,13)}
    def verify_map(node):
        pins = node.locator("[data-cpu-pin]")
        assert pins.count() == 35
        assert set(pins.evaluate_all("ns=>ns.map(n=>n.dataset.cpuPin)")) == expected
        expect(node.locator('[data-cpu-pin="X11.2"]')).to_have_attribute("data-cpu-address", "%IW64")
        expect(node.locator('[data-cpu-pin="X11.3"]')).to_have_attribute("data-cpu-address", "%IW66")
        expect(node.locator('[data-cpu-pin="X12.12"]')).to_have_attribute("data-cpu-address", "%Q1.1")
        expect(node.locator('[data-cpu-pin="X10.20"]')).to_have_attribute("data-terminal-state", "reserve")
    def open_map(selector, count=1):
        page.locator(selector).click()
        maps=page.locator("#mountBoard [data-cpu-terminal-map]")
        expect(maps).to_have_count(count)
        for i in range(count):
            verify_map(maps.nth(i))
        return maps
    def state(node,pin,value):
        expect(node.locator(f'[data-cpu-pin="{pin}"]')).to_have_attribute("data-terminal-state",value)
    page.goto(URL+"?pokus=e06")
    page.locator("#r5Wiring summary").click()
    assert page.locator("#r5Station [data-cpu-pin]").count()==0
    assert page.locator("#r5Face [data-jack]").count()==76
    for station in ("#manualStation","#beltStation","#sortStation"):
        page.locator(station).click()
        if station=="#sortStation":
            page.locator("#startSortG").click()
        maps=open_map('#mainRefLinks [data-reference="wire"]')
        state(maps.first,"X10.7","connected")
        state(maps.first,"X12.2","connected")
        state(maps.first,"X11.2","reserve")
        if station=="#manualStation":
            page.locator("#mountPractice").click()
            state(maps.first,"X10.7","free")
            page.locator('#mountBoard [data-port="cpu%I0.0"]').click()
            page.locator('#mountBoard [data-port="field%I0.0"]').click()
            state(maps.first,"X10.7","connected")
            page.locator("#mountUndo").click()
            state(maps.first,"X10.7","free")
            page.locator("#mountView").click()
            state(maps.first,"X10.7","connected")
            page.locator("#mountSymbols summary").click()
            verify_map(page.locator("#wireSheets [data-cpu-terminal-map]").first)
        page.locator("#refClose").click()
    for station in ("#openTraffic","#openHouse"):
        page.locator(station).click()
        maps=open_map('#plantDialog [data-reference="wire"]')
        state(maps.first,"X10.7","connected")
        state(maps.first,"X12.2","connected")
        page.locator("#refClose").click()
        page.locator("#plantClose").click()
    page.locator("#openRoad").click()
    for kind in ("simple","cross","works"):
        page.locator(f'#roadDialog [data-road="{kind}"]').click()
        maps=open_map('#roadDialog [data-reference="wire"]',2 if kind=="works" else 1)
        for i in range(2 if kind=="works" else 1):
            state(maps.nth(i),"X12.2","connected")
            state(maps.nth(i),"X10.7","virtual" if kind=="works" else "reserve")
            state(maps.nth(i),"X12.1","fixed")
        if kind=="cross":
            state(maps.first,"X12.7","fixed")
            state(maps.first,"X12.8","connected")
        page.locator("#mountPractice").click()
        for i in range(2 if kind=="works" else 1):
            state(maps.nth(i),"X12.2","free")
        page.locator("#mountView").click()
        page.locator("#refProject").click()
        assert page.locator("#mountBoard").bounding_box()["width"] >= 900
        page.locator("#refClose").click()
    page.locator("#roadClose").click()


def main():
    with tempfile.TemporaryDirectory() as work, sync_playwright() as driver:
        exe = os.getenv("PLC_CHROMIUM")
        launch = {"executable_path": exe} if exe else {"channel": "msedge"} if os.name == "nt" else {}
        with driver.chromium.launch(**launch) as browser:
            errors = []
            for check in (test_digital, test_r5_shortcut_release, test_switches_and_sensors, test_analog, test_projects, test_layout, test_classroom_work, test_first_double_lesson, test_timer_analog_courses, test_packages, test_stations, test_physical_cpu_wiring):
                with browser.new_context(viewport={"width": 1366, "height": 768}, accept_downloads=True) as context:
                    page = context.new_page()
                    page.set_default_timeout(4500)
                    page.on("pageerror", lambda e: errors.append(str(e)))
                    if check is test_packages:
                        check(page, Path(work))
                    else:
                        check(page)
                    assert not errors, errors
                    print(check.__name__, "OK", flush=True)


if __name__ == "__main__":
    main()
