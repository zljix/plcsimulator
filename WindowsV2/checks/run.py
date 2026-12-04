"""Exercise the actual, published Windows assembly. The test double lives only in PanelChecks."""
import os
from pathlib import Path
import subprocess
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PACKAGE = ROOT / "downloads" / "PLC700_R5_TIA_v2.0_Windows_x64.zip"
EXE = "PLC700_R5_TIA_v2.exe"

with tempfile.TemporaryDirectory() as work:
    folder = Path(work)
    with zipfile.ZipFile(PACKAGE) as z:
        assert set(z.namelist()) == {EXE, "Upute.txt"} and z.testzip() is None
        z.extractall(folder)
    if os.name == "nt":
        profile = Path(os.environ["WINDIR"]) / "Microsoft.NET" / "Framework64" / "v4.0.30319"
        compiler = [str(profile / "csc.exe"), "/nologo"]
        runner = []
    else:
        profile = Path(os.environ.get("PLC_FRAMEWORK_REF_DIR", "/usr/lib/mono/4.0-api"))
        compiler = [os.environ.get("PLC_MCS", "mcs"), "-noconfig", "-nostdlib"]
        runner = [os.environ.get("PLC_MONO", "mono")]
    names = ["System", "System.Core", "System.Drawing", "System.Windows.Forms"]
    refs = ["/r:" + name + ".dll" for name in names] if os.name == "nt" else [
        "/r:" + str(profile / (name + ".dll")) for name in ["mscorlib", *names]]
    subprocess.run(compiler + refs + ["/target:library", "/platform:x64", "/codepage:65001",
                   "/out:SiemensFixture.dll", str(HERE / "SiemensFixture.cs")], cwd=folder, check=True)
    subprocess.run(compiler + refs + ["/r:" + EXE, "/r:SiemensFixture.dll", "/platform:x64", "/codepage:65001",
                   "/out:PanelChecks.exe", str(HERE / "PanelChecks.cs")], cwd=folder, check=True)
    subprocess.run(runner + [str(folder / "PanelChecks.exe")], cwd=folder, check=True, timeout=60)
    if os.name == "nt":
        subprocess.run(["powershell", "-NoProfile", "-Command", r"""
            $ErrorActionPreference='Stop'
            $p=Start-Process -FilePath '.\PLC700_R5_TIA_v2.exe' -PassThru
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
