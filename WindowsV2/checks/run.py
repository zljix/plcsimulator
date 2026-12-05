"""Exercise the downloadable assembly with a loopback S7 data block."""
import os
from pathlib import Path
import subprocess
import tempfile
import zipfile

from s7_fixture import virtual_db

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PACKAGE = ROOT / "downloads" / "PLC700_R5_STEP7_Basic_V14_v2.1_Windows_x64.zip"
EXE = "PLC700_R5_Basic_V14.exe"

with tempfile.TemporaryDirectory() as work:
    folder = Path(work)
    with zipfile.ZipFile(PACKAGE) as z:
        assert set(z.namelist()) == {EXE, "Upute.txt", "S7.Net.dll", "S7.Net-LICENSE.txt", "TIA/R5_V14.scl"} and z.testzip() is None
        assert z.read("TIA/R5_V14.scl").decode("utf-8-sig").splitlines() == (ROOT / "WindowsV2/TIA/R5_V14.scl").read_text(encoding="utf-8").splitlines()
        assert z.read("Upute.txt").decode("utf-8-sig").splitlines() == (ROOT / "WindowsV2/Upute.txt").read_text(encoding="utf-8").splitlines()
        assert z.read("S7.Net.dll") == (ROOT / "WindowsV2/lib/S7.Net.dll").read_bytes()
        z.extractall(folder)
    if os.name == "nt":
        profile = Path(os.environ["WINDIR"]) / "Microsoft.NET" / "Framework64" / "v4.0.30319"
        compiler = [str(profile / "csc.exe"), "/nologo"]
        runner = []
    else:
        profile = Path(os.environ.get("PLC_FRAMEWORK_REF_DIR", "/usr/lib/mono/4.5.2-api"))
        compiler = [os.environ.get("PLC_MCS", "mcs"), "-noconfig", "-nostdlib"]
        runner = [os.environ.get("PLC_MONO", "mono")]
    names = ["System", "System.Core", "System.Drawing", "System.Windows.Forms"]
    refs = ["/r:" + name + ".dll" for name in names] if os.name == "nt" else [
        "/r:" + str(profile / (name + ".dll")) for name in ["mscorlib", *names]]
    subprocess.run(compiler + refs + ["/r:" + EXE, "/r:S7.Net.dll", "/platform:x64", "/codepage:65001",
                   "/out:PanelChecks.exe", str(HERE / "PanelChecks.cs")], cwd=folder, check=True)
    with virtual_db(folder) as port:
        subprocess.run(runner + [str(folder / "PanelChecks.exe"), str(port)], cwd=folder, check=True, timeout=60)
    if os.name == "nt":
        subprocess.run(["powershell", "-NoProfile", "-Command", r"""
            $ErrorActionPreference='Stop'
            $p=Start-Process -FilePath '.\PLC700_R5_Basic_V14.exe' -PassThru
            try {
                for ($i=0; $i -lt 100; $i++) {
                    Start-Sleep -Milliseconds 100
                    $p.Refresh()
                    if ($p.MainWindowHandle -ne 0) { break }
                    if ($p.HasExited) { throw 'Window closed during startup' }
                }
                if ($p.MainWindowTitle -notlike '*PLC-700 R5*') { throw 'Native window missing' }
                if (-not $p.CloseMainWindow() -or -not $p.WaitForExit(6000) -or $p.ExitCode -ne 0) { throw 'Normal window close failed' }
            } finally { if (-not $p.HasExited) { $p.Kill() } }
        """], cwd=folder, check=True, timeout=25)
