using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security;
using Microsoft.Win32;

internal sealed class RegisteredCpu
{
    public string name, id;
}

// The API is loaded only for the local virtual station, from Siemens' installation.
internal sealed class LocalRuntime
{
    internal const string Namespace = "Siemens.Simatic.Simulation.Runtime.";
    const string Library = "Siemens.Simatic.Simulation.Runtime.Api.x64.dll";
    internal readonly Assembly Api;
    readonly Type managerType;

    public static string FindSdk()
    {
        var roots = new List<string>();
        try
        {
            using (var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
            using (var key = machine.OpenSubKey(@"SOFTWARE\Siemens\Shared Tools\PLCSIMADV_SimRT"))
                if (key != null) roots.Add(key.GetValue("Path") as string);
        }
        catch (UnauthorizedAccessException) { }
        catch (SecurityException) { }
        string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFilesX86);
        if (!String.IsNullOrEmpty(common)) roots.Add(Path.Combine(common,"Siemens","PLCSIMADV"));
        foreach (string root in roots)
        {
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root)) continue;
            string path = Path.Combine(root,"API","8.0",Library);
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("Nedostaje lokalni API x64 za S7-PLCSIM Advanced V8.0. Provjeri instalaciju na ovom računalu.");
    }

    public LocalRuntime(string path)
    {
        Api = Assembly.LoadFrom(path);
        managerType = Api.GetType(Namespace + "SimulationRuntimeManager",true);
    }

    object BaseManager(out Type contract)
    {
        var property = managerType.GetProperty("LocalRuntimeManagerInstance",BindingFlags.Public | BindingFlags.Static);
        if (property == null) throw new MissingMemberException("API V8.0: lokalno sučelje Runtime Managera.");
        contract = Api.GetType(Namespace + "IBaseRuntimeManager",true);
        object manager = property.GetValue(null,null);
        if (manager == null) throw new InvalidOperationException("Lokalni Runtime Manager nije dostupan.");
        return manager;
    }

    public object Create(string name)
    {
        Type[] parameters = {typeof(string)};
        object manager = null;
        var create = managerType.GetMethod("CreateInterface",BindingFlags.Public | BindingFlags.Static,null,parameters,null);
        if (create == null)
        {
            Type contract;
            manager = BaseManager(out contract);
            create = contract.GetMethod("CreateInterface",parameters);
        }
        if (create == null) throw new MissingMethodException("API V8.0: CreateInterface(string)");
        object instance = create.Invoke(manager,new object[]{name});
        if (instance == null) throw new InvalidOperationException("Lokalna instanca nije pronađena. Provjeri naziv u popisu postaje.");
        return instance;
    }

    static string InfoValue(object record, string name)
    {
        var type = record.GetType();
        var field = type.GetField(name);
        if (field != null) return Convert.ToString(field.GetValue(record),CultureInfo.InvariantCulture).Trim();
        var property = type.GetProperty(name);
        if (property != null) return Convert.ToString(property.GetValue(record,null),CultureInfo.InvariantCulture).Trim();
        throw new MissingMemberException("API V8.0: SInstanceInfo." + name);
    }

    public List<RegisteredCpu> Registered()
    {
        object manager = null;
        var info = managerType.GetProperty("RegisteredInstanceInfo",BindingFlags.Public | BindingFlags.Static);
        if (info == null)
        {
            Type contract;
            manager = BaseManager(out contract);
            info = contract.GetProperty("RegisteredInstanceInfo");
        }
        if (info == null) throw new MissingMemberException("API V8.0: RegisteredInstanceInfo");
        var records = info.GetValue(manager,null) as IEnumerable;
        if (records == null) throw new InvalidOperationException("Runtime Manager nije vratio popis registriranih instanci.");
        var result = new List<RegisteredCpu>();
        foreach (object record in records)
            result.Add(new RegisteredCpu {name=InfoValue(record,"Name"),id=InfoValue(record,"ID")});
        return result;
    }
}

#if !R5_TIA_ONLY
internal sealed class StationRow
{
    public string label, status, detail;
}

internal sealed class StationReport
{
    public const string Target = "6ES7212-1HG50-0XB0";
    public bool ok = true;
    public string checkedAt = DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);
    public string requested, summary;
    public string level = "attention";
    public List<RegisteredCpu> instances = new List<RegisteredCpu>();
    public List<StationRow> steps = new List<StationRow>();

    void Add(string label, string status, string detail)
    {
        steps.Add(new StationRow {label=label,status=status,detail=detail});
    }

    static string ArticleKey(string text)
    {
        return String.Concat(text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries)).Replace("-","").ToUpperInvariant();
    }

    static bool IsRun(string state) {return String.Equals(state,"Run",StringComparison.OrdinalIgnoreCase);}

    LocalRuntime runtime;
    RegisteredCpu target;

    public static StationReport Discover(string requested)
    {
        var report=new StationReport {requested=(requested ?? "").Trim()};
        report.ReadManager();
        return report;
    }

    void ReadManager()
    {
        string part = "Datoteka API-ja", hint = "Provjeri instalaciju S7-PLCSIM Advanced V8.0 na računalu koje pokreće panel.";
        try
        {
            string path = LocalRuntime.FindSdk();
            Add(part,"ok",path);
            part = "Učitavanje API-ja";
            hint = "Provjeri x64 komponente instalacije. Nakon popravka ponovno pokreni PLCpanel.exe.";
            runtime = new LocalRuntime(path);
            Add(part,"ok","Proces " + (Environment.Is64BitProcess?"x64":"x86") + " · verzija sklopa " + runtime.Api.GetName().Version);
            part = "Registrirane instance";
            hint = "U S7-PLCSIM-u provjeri lokalni Runtime Manager i stanje Advanced instance pa ponovi očitanje.";
            instances = runtime.Registered();
            if (instances.Count == 0)
            {
                Add(part,"attention","Lokalni Runtime Manager vratio je prazan popis.");
                summary = "U prozoru Instances uključi lokalnu Advanced instancu pa ponovi provjeru.";
                return;
            }
            Add(part,"ok","Broj lokalnih instanci: " + instances.Count);
            part = "Odabrana instanca";
            target = instances.Find(cpu => String.Equals(cpu.name,requested,StringComparison.Ordinal));
            if (target == null)
            {
                Add(part,"attention",requested.Length==0?"Upiši naziv ili ga odaberi s popisa.":"U popisu nema instance s nazivom „"+requested+"”.");
                summary = "Odaberi naziv pronađene instance za novo očitanje.";
                return;
            }
        }
        catch (Exception error) {Fail(part,hint,error);}
    }

    void Fail(string part,string hint,Exception error)
    {
        Add(part,"error",error.GetBaseException().Message);
        level="error"; summary=hint;
    }

    public void ReadCpu(Plc active)
    {
        if (target==null) return;
        string part="Odabrana instanca";
        string hint="Osvježi popis lokalnih instanci. Instanca se mogla isključiti ili ponovno registrirati.";
        Plc probe=null;
        try
        {
            bool reuse = active != null && active.RequestedName == target.name;
            Plc link = reuse ? active : (probe=Plc.Open(runtime,target.name,true));
            var identity = link.Describe();
            if ((identity.id!="" && target.id!=identity.id) || (identity.name!="" && target.name!=identity.name))
            {
                Add(part,"attention","Identitet otvorenog sučelja razlikuje se od stavke u popisu.");
                summary = hint; return;
            }
            Add(part,"ok",target.name+" · ID "+target.id);
            part = "Model CPU";
            bool matches = ArticleKey(identity.article)==ArticleKey(Target);
            Add(part,matches?"ok":"attention",identity.article==""?"Kataloški broj nije dostupan. Očekuje se "+Target+".":
                "Očitano "+identity.article+(matches?" · CPU 1212C DC/DC/RLY":" · za panel se očekuje "+Target));
            part = "Radno stanje CPU";
            hint = "Provjeri stanje odabrane virtualne CPU u S7-PLCSIM-u pa ponovi očitanje.";
            string state = link.State;
            Add(part,IsRun(state)?"ok":"attention",state.ToUpperInvariant());
            if (!IsRun(state))
            {
                summary = "Za provjeru LAD programa prebaci odabranu virtualnu CPU u RUN. Tada možeš očitati I/Q.";
                return;
            }
            part = "Procesna slika I/Q";
            hint = "Provjeri RUN i konfiguraciju digitalnih ulaza i izlaza od bajta 0. Zatim ponovno očitaj postaju.";
            var sample = link.ReadInitialState();
            if (!IsRun(sample.state) || !IsRun(link.State))
            {
                Add(part,"attention","CPU je promijenila stanje tijekom očitanja.");
                summary = hint; return;
            }
            Add(part,"ok","%I0.0–2 = "+sample.inputs+" · %Q0.0–1 = "+(sample.h1.Value?"1":"0")+(sample.h2.Value?"1":"0"));
            level = matches?"ready":"attention";
            summary = matches?"Model odgovara panelu. Ulazi i izlazi očitani su u RUN-u.":
                "Ulazi i izlazi očitani su u RUN-u. Usporedi kataloški broj s uređajem u TIA projektu.";
        }
        catch (Exception error) {Fail(part,hint,error);}
        finally
        {
            if (probe != null)
            {
                try { probe.Dispose(); }
                catch (Exception error)
                {
                    Add("Otpuštanje sučelja","attention",error.GetBaseException().Message);
                    if (level!="error")
                    {
                        level="attention";
                        summary="Ponovno provjeri stanje lokalne instance.";
                    }
                }
            }
        }
    }
}
#endif
