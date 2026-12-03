using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

internal static class ClassroomPackage
{
    static readonly string[] Codes={"A","B","C","D","E","F","Alarm","G","H","I"};
    static readonly string[] Folders={"TIA","TIA_B","TIA_C","TIA_D","TIA_E","TIA_F","Lokalno_Alarm","Lokalno_G","Lokalno_H","Lokalno_I"};

    const int ScenarioLimit=256*1024;
    static readonly string[] ScenarioFiles={"A_Samodrzanje","I_Impuls","G_Izlazni_senzor"};

    // Only the three lesson files distributed with the executable belong to the classroom check.
    static object ReadScenario(string directory,string name)
    {
        string relative="Provjere/"+name+".plctest.json",source=null,problem=null;
        try
        {
            using(var file=new FileStream(Path.Combine(directory,"Provjere",name+".plctest.json"),FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(file.Length>ScenarioLimit) throw new InvalidDataException("Datoteka provjere veća je od 256 kB.");
                using(var reader=new BinaryReader(file))
                    source=LadDocument.Utf8.GetString(reader.ReadBytes((int)file.Length));
            }
        }
        catch(System.Text.DecoderFallbackException) {problem="Spremi JSON datoteku u kodiranju UTF-8.";}
        catch(Exception error) {problem=ReadError(error);}
        return new {code=name.Substring(0,1),file=relative,source=source,error=problem};
    }

    internal static int MaximumJsonLength { get { return ((Codes.Length+6)*LadDocument.Limit+ScenarioFiles.Length*ScenarioLimit)*6+65536; } }

    static string ReadError(Exception error)
    {
        if(error is FileNotFoundException || error is DirectoryNotFoundException) return "Datoteka nedostaje u paketu.";
        if(error is UnauthorizedAccessException) return "Korisnički račun nema dopuštenje za čitanje datoteke.";
        if(error is InvalidDataException) return error.Message;
        if(error is IOException) return "Datoteku nije moguće pročitati.";
        throw error;
    }

    static string CheckPanel(Assembly host,string directory)
    {
        try
        {
            using(var embedded=host.GetManifestResourceStream("PanelHTML"))
            using(var disk=File.OpenRead(Path.Combine(directory,"Panel.html")))
            using(var hash=SHA256.Create())
            {
                if(embedded.Length==disk.Length &&
                   BitConverter.ToString(hash.ComputeHash(embedded))==BitConverter.ToString(hash.ComputeHash(disk))) return null;
                return "Panel.html se razlikuje od sučelja ugrađenog u PLCpanel.exe.";
            }
        }
        catch(Exception error) {return ReadError(error);}
    }

    static object ReadProgram(string directory,string code,string folder,string name)
    {
        string source=null,problem=null;
        try {source=LadDocument.Open(Path.Combine(directory,folder,name)).Source;}
        catch(Exception error){problem=ReadError(error);}
        return new {code=code,file=folder+"/"+name,source=source,error=problem};
    }

    // Read only the bundled examples in the directory containing this executable.
    internal static object Read()
    {
        var host=Assembly.GetExecutingAssembly();
        string directory=Path.GetDirectoryName(host.Location);
        var samples=new object[Codes.Length];
        for(int i=0;i<Codes.Length;i++) samples[i]=ReadProgram(directory,Codes[i],Folders[i],"FB_Panel.s7dcl");
        var stations=new object[]{ReadProgram(directory,"traffic","Postaje","Prometni_semafor.s7dcl"),
                                  ReadProgram(directory,"house","Postaje","Pametna_kuca.s7dcl"),
                                  ReadProgram(directory,"simple","Postaje","Jedan_semafor.s7dcl"),
                                  ReadProgram(directory,"worksA","Postaje","Radovi_PLC_A.s7dcl"),
                                  ReadProgram(directory,"worksB","Postaje","Radovi_PLC_B.s7dcl"),
                                  ReadProgram(directory,"cross","Postaje","Raskrizje_cetiri_prilaza.s7dcl")};
        var scenarios=Array.ConvertAll(ScenarioFiles,name=>ReadScenario(directory,name));
        var version=host.GetName().Version;
        return new {ok=true,version=version.ToString(version.Build > 0 ? 3 : 2),
                    platform=Environment.OSVersion.Platform==PlatformID.Win32NT?"Windows":Environment.OSVersion.Platform.ToString(),
                    runtime=Type.GetType("Mono.Runtime")==null?".NET Framework":"Mono",
                    bits=Environment.Is64BitProcess?64:32,panelError=CheckPanel(host,directory),samples=samples,scenarios=scenarios,stations=stations};
    }
}
