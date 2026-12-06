"""Package the school record with the exact two project sources used by the panel."""
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile

from build_release import ROOT, put

ARCHIVE = ROOT / "downloads" / "PLC700_R5_Provjera_V14_E06_E11.zip"
SOURCES = (
    ROOT / "TIA/Provjera_V14/Provjera_V14.html",
    ROOT / "TIA/PLC700_R5/FB_E06.scl",
    ROOT / "TIA/Analog/FB_E11.scl",
)


def build():
    with TemporaryDirectory(dir=ARCHIVE.parent) as temp:
        target = Path(temp) / ARCHIVE.name
        with ZipFile(target, "w") as archive:
            for source in SOURCES:
                # Keep repository line endings even on a CRLF checkout. Preserve the SCL BOM.
                put(archive, source.name, source.read_text(encoding="utf-8").encode("utf-8"))
        target.replace(ARCHIVE)


if __name__ == "__main__":
    build()
