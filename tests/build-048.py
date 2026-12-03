"""Build from 0.47, apply exact source changes and compile a NEW Windows EXE."""
from pathlib import Path
import tempfile, shutil, subprocess, os
from zipfile import ZipFile, ZIP_DEFLATED
root=Path(__file__).resolve().parents[1]
dl=root/'downloads'
def replace(t,a,b):
    if t.count(a)!=1: raise RuntimeError('Missing/ambiguous anchor: '+a[:100])
    return t.replace(a,b)
def patch_plc(t):
    r=replace
    t=r(t,'public bool? h1, h2;','public bool? h1, h2, aiEnable;\n    public int? ai0, ai1;\n    public bool analogSupported;')
    t=r(t,'string previousBits;','string previousBits;\n    MethodInfo writeInputBytes;\n    bool analog, analogOwned;')
    t=r(t,'    string InstanceDetail(string name)','''    internal void ConfigureAnalog()
    {
        if(readOnly || !String.Equals(State,"Run",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Za analogne pokuse CPU mora biti RUN.");
        BindAreas();
        writeInputBytes=instanceType.GetProperty("InputArea").PropertyType.GetMethod("WriteBytes",new Type[]{typeof(uint),typeof(byte[])});
        if(writeInputBytes==null) throw new MissingMethodException("InputArea.WriteBytes");
        ReadInput(67); ReadInput(1);
        analog=true; analogOwned=true; ClearAnalog();
    }
    byte ReadInput(uint address)
    {
        return Convert.ToByte(readInputByte.Invoke(inputs,new object[]{address}));
    }
    void EnableAnalog(bool value)
    {
        writeBit.Invoke(inputs,new object[]{(uint)1,(byte)4,value});
    }
    internal static byte[] EncodeAnalog(int a,int b)
    {
        if(a<0 || a>27648 || b<0 || b>27648) throw new ArgumentOutOfRangeException("AI 0–27648");
        return new byte[]{(byte)(a>>8),(byte)a,(byte)(b>>8),(byte)b};
    }
    void WriteAnalog(int a,int b)
    {
        if(Convert.ToUInt32(writeInputBytes.Invoke(inputs,new object[]{(uint)64,EncodeAnalog(a,b)}))!=4)
            throw new InvalidOperationException("Nepotpun upis AI.");
    }
    void ClearAnalog()
    {
        try { EnableAnalog(false); }
        finally { WriteAnalog(0,0); }
    }
    public PlcSample ExchangeAnalog(string bits,int a,int b,bool enable)
    {
        if(!analog || bits==null || bits.Length!=8 || bits.Trim('0','1').Length!=0)
            throw new ArgumentException("Neispravan analogni zahtjev.");
        EncodeAnalog(a,b);
        if(!enable && (a!=0 || b!=0)) throw new ArgumentException("Isključeni AI moraju biti nula.");
        return Sample(bits,false,a,b,enable);
    }

    string InstanceDetail(string name)''')
    t=r(t,'if (readOnly) throw new InvalidOperationException("Sučelje je otvoreno samo za očitanje.");','if (readOnly || analog) throw new InvalidOperationException("Pogrešan način razmjene.");')
    t=r(t,'PlcSample Sample(string bits,bool timed)','PlcSample Sample(string bits,bool timed,int a=0,int b=0,bool enable=false)')
    t=r(t,'var result=new PlcSample {state=State};','var result=new PlcSample {state=State,analogSupported=analog};')
    t=r(t,'if (String.Equals(result.state,"Stop",StringComparison.OrdinalIgnoreCase)) Apply(new string(\'0\',bits.Length));\n                else previousBits=null;', '''if (String.Equals(result.state,"Stop",StringComparison.OrdinalIgnoreCase))
                {
                    if(analog) ClearAnalog();
                    Apply(new string('0',bits.Length));
                }
                previousBits=null;''')
    t=r(t,'if (bits!=null) Apply(bits);','''if (bits!=null) {
            if(analog && !enable) ClearAnalog();
            Apply(bits);
            if(analog && enable) { WriteAnalog(a,b); EnableAnalog(true); }
        }
        if(analog) {
            result.ai0=(ReadInput(64)<<8)|ReadInput(65);
            result.ai1=(ReadInput(66)<<8)|ReadInput(67);
            result.aiEnable=(ReadInput(1)&16)!=0;
        }''')
    return r(t,'Exception failure=null;\n                foreach','Exception failure=null;\n                if(analogOwned) try { ClearAnalog(); } catch(Exception e) { failure=e; }\n                foreach')
def patch_host(t):
    r=replace
    t=t.replace('0.47.0.0','0.48.0.0')
    t=r(t,'internal sealed class PanelHost : ApplicationContext','''internal sealed class AnalogRequest
{
    public string bits {get;set;}
    public int? ai0 {get;set;}
    public int? ai1 {get;set;}
    public bool? aiEnable {get;set;}
}
internal sealed class PanelHost : ApplicationContext''')
    t=r(t,'if(command=="connect" || command=="connect-works")','if(command=="connect" || command=="connect-works" || command=="connect-ai")')
    t=r(t,'else {plc=Plc.Attach(body);sample=plc.ReadInitialState();}','else {plc=Plc.Attach(body);if(command=="connect-ai")plc.ConfigureAnalog();sample=plc.ReadInitialState();}')
    return r(t,'if(command=="identity")return plc.Describe();','''if(command=="identity")return plc.Describe();
            if(command=="tick-ai")
            {
                try {
                    var q=new JavaScriptSerializer().Deserialize<AnalogRequest>(body);
                    if(q==null || !q.ai0.HasValue || !q.ai1.HasValue || !q.aiEnable.HasValue)
                        throw new ArgumentException("Nedostaju AI podaci.");
                    var sample=plc.ExchangeAnalog(q.bits,q.ai0.Value,q.ai1.Value,q.aiEnable.Value);
                    lastIO=DateTime.UtcNow;return sample;
                } catch { try {Release();} catch {} throw; }
            }''')
def main():
    with tempfile.TemporaryDirectory() as t:
        p=Path(t)
        with ZipFile(dl/'PLC_panel_S7-1200_G2_v0.47_Windows_x64.zip') as z: z.extractall(p)
        base=p/'PLC_panel_1212C'
        for name,patch in [('Plc.cs',patch_plc),('PanelHost.cs',patch_host)]:
            f=base/'Windows'/name
            f.write_text(patch(f.read_text(encoding='utf-8-sig')),encoding='utf-8-sig')
        out=root/'Windows'
        shutil.copytree(base/'Windows',out,dirs_exist_ok=True)
        shutil.copy2(root/'index.html',base/'Panel.html')
        analog=base/'PLC700_R5'/'Analog'
        shutil.copytree(root/'TIA'/'Analog',analog)
        with (base/'POCETAK.txt').open('ab') as intro:
            intro.write('\n\n0.48: Analogni pokusi E-11–E-13; upute u PLC700_R5/Analog/README.md. Siemens integracija nije testirana.\n'.encode('utf-8'))
        tia=dl/'PLC_TIA_PLCSIM_0.48.zip'
        with ZipFile(dl/'PLC_TIA_PLCSIM_0.42.zip') as old, ZipFile(tia,'w',ZIP_DEFLATED) as new:
            for i in old.infolist(): new.writestr(i,old.read(i))
            for f in analog.iterdir(): new.write(f,'analog/'+f.name)
        shutil.copy2(tia,base/tia.name)
        (base/'PLC_TIA_PLCSIM_0.42.zip').unlink()
        (base/'PLCpanel.exe').unlink()
        csc=Path(os.environ['WINDIR'])/'Microsoft.NET'/'Framework64'/'v4.0.30319'/'csc.exe'
        subprocess.run([str(csc),'/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/out:PLCpanel.exe','/resource:Panel.html,PanelHTML','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll']+[str(f) for f in (base/'Windows').glob('*.cs')],cwd=base,check=True)
        with ZipFile(dl/'PLC_panel_S7-1200_G2_v0.48_Windows_x64.zip','w',ZIP_DEFLATED) as z:
            for f in base.rglob('*'):
                if f.is_file(): z.write(f,f.relative_to(p))
if __name__=='__main__': main()
