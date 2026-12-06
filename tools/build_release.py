"""Build the standalone HTML and both classroom packages from the same release."""
import argparse
import base64
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
DOWNLOADS = ROOT / "downloads"
BASE = "0.48"  # Immutable classroom assets and the digital lessons from the previous release.


def classroom_html(web_html, payload=None):
    text = web_html.decode("utf-8")
    version = re.search(r"^const PANEL_VERSION='([\d.]+)'", text, re.M)[1]
    if payload is None:
        payload = (DOWNLOADS / f"PLC_TIA_PLCSIM_{version}.zip").read_bytes()
    text = web_panel(text, payload).replace('data-edition="web">', 'data-edition="windows">', 1)
    return re.sub(r'<p class="web-only editions-link">.*?</p>', '', text).encode("utf-8")


def put(archive, name, data):
    entry = ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
    entry.compress_type = ZIP_DEFLATED
    entry.external_attr = 0o644 << 16
    archive.writestr(entry, data)


def tia_package(version):
    buffer = io.BytesIO()
    with ZipFile(DOWNLOADS / f"PLC_TIA_PLCSIM_{BASE}.zip") as base, ZipFile(buffer, "w") as archive:
        for name in sorted(base.namelist()):
            if name.startswith(("analog/", "PLC700_R5/")) or name == "POCETAK.txt" or name.lower().endswith(".docx"):
                continue
            put(archive, name, base.read(name))
        intro = (ROOT / "TIA/POCETAK.txt.in").read_text(encoding="utf-8").replace("{version}", version)
        put(archive, "POCETAK.txt", intro.encode("utf-8-sig"))
        for directory, prefix in [("TIA/Analog", "analog"), ("TIA/PLC700_R5", "PLC700_R5")]:
            for path in sorted((ROOT / directory).iterdir()):
                if path.is_file() and path.suffix.lower() != ".docx":
                    put(archive, prefix + "/" + path.name, path.read_bytes())
    return buffer.getvalue()


def unique_replace(text, pattern, replacement):
    result, count = re.subn(pattern, lambda _: replacement, text)
    if count != 1:
        raise ValueError(f"Expected one match of {pattern[:70]}, found {count}")
    return result


def web_panel(source, payload):
    anchor = 'id="tiaAll" href="data:application/zip;base64,'
    encoded = base64.b64encode(payload).decode("ascii")
    source = unique_replace(source, re.escape(anchor) + '[^"]*', anchor + encoded)
    folder = ROOT / "TIA/Analog"
    blocks = {f.stem.removeprefix("FB_").lower(): f.read_text(encoding="utf-8-sig")
              for f in sorted(folder.glob("FB_*.scl"))}
    for key, value in [("analogScl", blocks), ("analogTags", (folder / "PLC_oznake_referenca.csv").read_text(encoding="utf-8-sig"))]:
        source = unique_replace(source, rf"(?m)^    const {key}=.*;$",
                                f"    const {key}=" + json.dumps(value, ensure_ascii=False, separators=(",", ":")) + ";")
    return source


def compile_host(panel, version):
    info = ('using System.Reflection;\n' +
            ''.join(f'[assembly: {name}("{version}.0.0")]\n' for name in ("AssemblyVersion", "AssemblyFileVersion")))
    (panel / "Windows/ReleaseVersion.cs").write_text(info, encoding="utf-8")
    (panel / "PLCpanel.exe").unlink()
    if os.name == "nt":
        csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
        subprocess.run([str(csc), "/nologo", "/target:winexe", "/platform:x64", "/optimize+", "/codepage:65001",
                        "/out:PLCpanel.exe", "/resource:Panel.html,PanelHTML", "/r:System.Windows.Forms.dll",
                        "/r:System.Drawing.dll", "/r:System.Web.Extensions.dll",
                        *map(str, sorted((panel / "Windows").glob("*.cs")))], cwd=panel, check=True)
    else:
        subprocess.run(["sh", "Windows/build-mono.sh"], cwd=panel, check=True)


def windows_package(version, html, tia_name, tia_bytes, destination):
    with tempfile.TemporaryDirectory() as work:
        root = Path(work)
        panel = root / "PLC_panel_1212C"
        with ZipFile(DOWNLOADS / f"PLC_panel_S7-1200_G2_v{BASE}_Windows_x64.zip") as base:
            base.extractall(root)
        shutil.copytree(ROOT / "Windows", panel / "Windows", ignore=shutil.ignore_patterns("*.in"), dirs_exist_ok=True)
        for directory, prefix in [("TIA/Analog", "PLC700_R5/Analog"), ("TIA/PLC700_R5", "PLC700_R5")]:
            shutil.copytree(ROOT / directory, panel / prefix, dirs_exist_ok=True, ignore=shutil.ignore_patterns("*.docx"))
        for obsolete in (panel / "PLC700_R5").rglob("*.docx"):
            obsolete.unlink()
        intro = (ROOT / "Windows/POCETAK.txt.in").read_text(encoding="utf-8")
        (panel / "POCETAK.txt").write_bytes(intro.replace("{version}", version).replace("\n", "\r\n").encode("utf-8-sig"))
        (panel / f"PLC_TIA_PLCSIM_{BASE}.zip").unlink()
        (panel / tia_name).write_bytes(tia_bytes)
        (panel / "Panel.html").write_bytes(html)
        compile_host(panel, version)
        with ZipFile(destination, "w") as archive:
            for path in sorted(panel.rglob("*")):
                if path.is_file():
                    put(archive, path.relative_to(root).as_posix(), path.read_bytes())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--web-only", action="store_true", help="Update the TIA archive and its offline copy in index.html.")
    args = parser.parse_args()
    index = ROOT / "index.html"
    source = index.read_text(encoding="utf-8")
    version = re.search(r"^const PANEL_VERSION='(\d+\.\d+)';", source, re.M)[1]
    tia_name = f"PLC_TIA_PLCSIM_{version}.zip"
    win_name = f"PLC_panel_S7-1200_1214C_v{version}_Windows_x64.zip"
    payload = tia_package(version)
    html = source.encode("utf-8")
    # Build all requested outputs before replacing existing release files.
    with tempfile.TemporaryDirectory(dir=DOWNLOADS) as tmp:
        if not args.web_only:
            path = Path(tmp) / win_name
            windows_package(version, classroom_html(html, payload), tia_name, payload, path)
            path.replace(DOWNLOADS / win_name)
        index.write_bytes(html)
        (DOWNLOADS / tia_name).write_bytes(payload)


if __name__ == "__main__":
    main()
