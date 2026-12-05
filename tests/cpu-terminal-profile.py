import csv, json, re
from pathlib import Path
from collections import Counter
ROOT=Path(__file__).resolve().parents[1]
html=(ROOT/"index.html").read_text(encoding="utf-8-sig")
pins=json.loads(re.search(r"const CPU_TERMINALS=(\[.*\]);",html).group(1))
with (ROOT/"TIA/PLC700_R5/CPU1214C_stezaljke.csv").open(encoding="utf-8-sig",newline="") as f:
    rows=list(csv.reader(f,delimiter=";"))[1:]
assert [[bank,str(pin),name,address,jack] for bank,pin,name,address,jack in pins]==rows
assert Counter(p[0] for p in pins)=={"X10":20,"X11":3,"X12":12}
assert len({(p[0],p[1]) for p in pins})==35
assert sum(p[2].startswith("DI ") for p in pins)==14
assert sum(p[2].startswith("DQ ") for p in pins)==10
assert {p[3] for p in pins if p[2].startswith("AI")}=={"%IW64","%IW66"}
assert [p[1] for p in pins if p[2] in ("1L","2L")]==[1,7]
assert "r5CpuTerminals" not in html
assert "PLC700_R5_TIA_V14_v2.1_Windows_x64.zip" in (ROOT/"windows-izdanja/index.html").read_text(encoding="utf-8")
assert not (ROOT/"WindowsV2/TerminalOverview.cs").exists()
print("35 terminals verified; R5 extra display absent, native v2.1 retained")
