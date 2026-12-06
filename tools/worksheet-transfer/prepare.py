from pathlib import Path
import base64, lzma, hashlib, subprocess, sys, tempfile, shutil, zipfile, io
from PIL import Image

root = Path.cwd()
transfer = root / "tools/worksheet-transfer"
sources = {
    "build.py": "349fdaf201d3f34fd2301bde29af32af865810a944947789d29db118adb39cea",
    "extra_diagrams.py": "c10183bfa9479eca2e5dfc9b8d2d5edb10f19d911ca569b8bce9389fa6e8a051",
}
expected = {
    "ucenicka": "c238b12af82f386d36c51b385da7c586b22ec888206fae1d07fbf9d17a00fd91",
    "nastavnicka": "ece92825ae4fa009e396f225cb437925c8b29af5c70bef4a5974a06e97798150",
}
pixels = {
    "word/media/image1.png": "2b56e1b9a86bb195ab8d6a9d54c13aeb6d819e6d0d3e837b31eee684852cde34",
    "word/media/image2.png": "58fecb5d4db62c40e8e7e0b9eab07bc7f36c5026ea3099831f6b6dd662cfb3a3",
    "word/media/image3.png": "601f2c3d511d67ca5f21e4fbe6581d61d3b5724d24a94575f6bf4caf6f394d0e",
    "word/media/image4.png": "cebd521db2f12b7279aaee3c4a0e0b65d52c96cb2036b2b12b2c5ebc6edd311d",
    "word/media/image5.png": "dd2c36f8ff68fe6e659a3b640089f4190d0189efdfffd1ea2e8827eb0b7997b5",
}
with tempfile.TemporaryDirectory() as tmp:
    work = Path(tmp)
    (work / "plc_work").mkdir()
    for name, sha in sources.items():
        raw = lzma.decompress(base64.b64decode("".join(p.read_text(encoding="ascii") for p in sorted(transfer.glob(name + ".part*")))))
        assert hashlib.sha256(raw).hexdigest() == sha, name
        (work / "plc_work" / name).write_bytes(raw.replace(b"/mnt/data", str(work).encode()))
    subprocess.run([sys.executable, str(work / "plc_work/extra_diagrams.py")], check=True)
    subprocess.run([sys.executable, str(work / "plc_work/build.py")], check=True)
    for role, digest in expected.items():
        filename = f"PLC700_R5_V14_{role}_vjezba_0.55.docx"
        file = work / filename
        with zipfile.ZipFile(file) as z:
            assert z.testzip() is None
            names = sorted(n for n in z.namelist() if n.endswith((".xml", ".rels")))
            actual = hashlib.sha256(b"".join(n.encode() + b"\x00" + hashlib.sha256(z.read(n)).digest() for n in names)).hexdigest()
            assert actual == digest, (role, actual, digest)
            assert set(n for n in z.namelist() if n.startswith("word/media/")) == set(pixels)
            for name, sha in pixels.items():
                with Image.open(io.BytesIO(z.read(name))) as im:
                    assert hashlib.sha256(im.tobytes()).hexdigest() == sha, (role, name)
        shutil.copyfile(file, root / "TIA/PLC700_R5" / filename.replace("_0.55", ""))
    bundle = work / "PLC700_R5_Vjezbe_0.55.zip"
    with zipfile.ZipFile(bundle) as z:
        assert z.testzip() is None
        assert set(z.namelist()) == {f"PLC700_R5_V14_{role}_vjezba_0.55.docx" for role in expected}
        for name in z.namelist():
            assert z.read(name) == (work / name).read_bytes()
    shutil.copyfile(bundle, root / "downloads" / bundle.name)
print("Both approved documents: XML and diagram pixel hashes match; ZIP verified.")
