"""Build the standalone Windows R5 panel. Requires resvg-py and Pillow only at build time."""
import argparse
import hashlib
import io
import json
import math
import os
from pathlib import Path
import re
import struct
import subprocess
import tempfile
import wave
import xml.etree.ElementTree as ET
import zipfile

from PIL import Image
from resvg_py import svg_to_bytes

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
NAME = "PLC700_R5_Basic_V14"
ARCHIVE = ROOT / "downloads" / "PLC700_R5_STEP7_Basic_V14_v2.1_Windows_x64.zip"
SVG = "http://www.w3.org/2000/svg"


def panel_assets(build):
    text = (ROOT / "index.html").read_text(encoding="utf-8-sig")
    match = re.search(r'<svg\b[^>]*\bid="r5Face".*?</svg>', text, re.S)
    face = ET.fromstring(match.group())
    pos = text.index("const data =", match.end()) + len("const data =")
    data, _ = json.JSONDecoder().raw_decode(text[pos:].lstrip())
    ports = data["ports"]
    assert len(ports) == 76 and all(a in ports and b in ports for a, b in data["sensors"]["wires"])
    rows = ["P\t%s\t%s\t%s" % (name, *xy) for name, xy in ports.items()]
    rows += ["W\t%s\t%s" % tuple(wire) for wire in data["sensors"]["wires"]]
    (build / "wiring.tsv").write_text("\n".join(rows), encoding="utf-8")

    # The moving parts will be painted over the original R5 front plate by WinForms.
    dynamic = {"r5LeverS0", "r5LeverSW1", "r5LeverSW2", "r5RunLed", "r5LsArm",
               "r5TargetShape", "r5RelayR1", "r5RelayR2", "potPointer0", "potPointer1"}
    for parent in face.iter():
        for child in list(parent):
            if child.get("class") == "r5-hit" or child.get("id") in dynamic:
                parent.remove(child)
    for node in face.iter():
        if "font-family" in node.attrib:
            node.set("font-family", "monospace" if "Mono" in node.get("font-family") else "sans-serif")
    labels = {"S7-1200 G2  /  MTP700": "S7-1200  /  KTP700 Basic PN",
              "S7-1200 G2": "S7-1200", "MTP700 Unified Comfort": "KTP700 Basic PN"}
    for node in face.iter("{%s}text" % SVG):
        if node.text in labels:
            node.text = labels.pop(node.text)
    if labels:
        raise ValueError("Missing R5 device labels: " + ", ".join(labels))
    # KTP700 Basic has eight function keys below the unprogrammed display.
    hmi = face.find(".//*[@id='r5Hmi']")
    ET.SubElement(hmi, "{%s}rect" % SVG, dict(x="30.8", y="30", width="152.4",
                  height="91.44", rx="1", fill="#152328", stroke="#47565a"))
    for key in range(8):
        x = 33 + key * 19
        ET.SubElement(hmi, "{%s}rect" % SVG, dict(x=str(x), y="124", width="15",
                      height="10", rx="1", fill="#52656b", stroke="#849397"))
        key_label = ET.SubElement(hmi, "{%s}text" % SVG, {"x": str(x + 7.5), "y": "131.1",
                                  "text-anchor": "middle", "font-size": "5.5", "fill": "#ffffff"})
        key_label.text = "F" + str(key + 1)
    ET.register_namespace("", SVG)
    font = "Arial" if os.name == "nt" else "DejaVu Sans"
    mono = "Consolas" if os.name == "nt" else "DejaVu Sans Mono"
    image = svg_to_bytes(svg_string=ET.tostring(face, encoding="unicode"), width=2100,
                         sans_serif_family=font, monospace_family=mono, font_family=font)
    with Image.open(io.BytesIO(image)) as plate:
        plate.convert("RGB").quantize(256, dither=Image.Dither.NONE).save(build / "plate.png", optimize=True)


def compile_exe(build):
    if os.name == "nt":
        framework = Path(os.environ["WINDIR"]) / "Microsoft.NET" / "Framework64" / "v4.0.30319"
        compiler = [str(framework / "csc.exe"), "/nologo", "/utf8output"]
    else:
        framework = Path(os.environ.get("PLC_FRAMEWORK_REF_DIR", "/usr/lib/mono/4.5.2-api"))
        compiler = [os.environ.get("PLC_MCS", "mcs"), "-noconfig", "-nostdlib"]
    refs = ["System", "System.Core", "System.Drawing", "System.Windows.Forms"]
    args = ["/r:" + ref + ".dll" for ref in refs] if os.name == "nt" else [
        "/r:" + str(framework / (ref + ".dll")) for ref in ["mscorlib", *refs]]
    args += ["/target:winexe", "/platform:x64", "/optimize+", "/codepage:65001",
             "/out:" + str(build / (NAME + ".exe"))]
    if os.name == "nt":
        args.append("/win32manifest:" + str(HERE / "app.manifest"))
    with wave.open(str(build / "buzzer.wav"), "wb") as buzzer:
        buzzer.setparams((1, 2, 8000, 0, "NONE", "not compressed"))
        buzzer.writeframes(b"".join(struct.pack("<h", round(1450 * math.sin(i*2*math.pi*660/8000)))
                                    for i in range(1600)))
    for path, key in [(build / "plate.png", "Plate"), (build / "wiring.tsv", "Wiring"), (build / "buzzer.wav", "Buzzer"),
                      (HERE / "Upute.txt", "Guide")]:
        args.append("/resource:" + str(path) + "," + key)
    driver = HERE / "lib" / "S7.Net.dll"
    if hashlib.sha256(driver.read_bytes()).hexdigest() != "47d841729d07958675ff2162874b434f9b18d8d5d6c897e61294039b2219d80d":
        raise ValueError("Unexpected S7.Net Plus 0.16.0 net452 assembly")
    args.append("/r:" + str(driver))
    sources = sorted(HERE.glob("*.cs"))
    subprocess.run(compiler + args + list(map(str, sources)), check=True)


def build_to(build):
    build.mkdir(parents=True, exist_ok=True)
    panel_assets(build)
    compile_exe(build)
    ARCHIVE.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(ARCHIVE, "w", zipfile.ZIP_DEFLATED) as z:
        z.write(build / (NAME + ".exe"), NAME + ".exe")
        z.write(HERE / "lib" / "S7.Net.dll", "S7.Net.dll")
        z.write(HERE / "lib" / "S7.Net-LICENSE.txt", "S7.Net-LICENSE.txt")
        z.writestr("Upute.txt", (HERE / "Upute.txt").read_text(encoding="utf-8").replace("\n", "\r\n").encode("utf-8-sig"))
        scl = (HERE / "TIA" / "R5_V14.scl").read_text(encoding="utf-8")
        z.writestr("TIA/R5_V14.scl", scl.replace("\n", "\r\n").encode("utf-8-sig"))
    print(ARCHIVE)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--build-dir", type=Path)
    folder = parser.parse_args().build_dir
    if folder:
        build_to(folder.resolve())
    else:
        with tempfile.TemporaryDirectory() as temp:
            build_to(Path(temp))
