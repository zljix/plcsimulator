using System;
using System.Globalization;
using System.Reflection;

internal sealed class PlcIdentity
{
    public bool ok=true;
    public string name, id, article;
}

internal sealed class PlcSample
{
    public bool ok=true;
    public string state, inputs, inputBits, inputByteBits, outputBits;
    public bool? h1, h2, aiEnable;
    public int? ai0, ai1;
    public bool analogSupported;
    public long? beforeMs, afterMs;
}

internal sealed class Plc : IDisposable
{
    readonly bool readOnly;
    readonly Type instanceType;
    readonly PropertyInfo operatingState, systemTime;
    object instance, inputs, outputs;
    MethodInfo writeBit, readInputByte, readOutputByte;
    string previousBits;
    MethodInfo writeInputBytes;
    bool analog, analogOwned;
    int owned;
    public readonly string RequestedName;

    Plc(LocalRuntime runtime, string name, bool observing)
    {
        RequestedName=name; readOnly=observing;
        instanceType=runtime.Api.GetType(LocalRuntime.Namespace+"IInstance",true);
        operatingState=instanceType.GetProperty("OperatingState");
        systemTime=instanceType.GetProperty("SystemTime");
        if (operatingState==null) throw new MissingMemberException("API V8.0: OperatingState");
        instance=runtime.Create(name);
    }

    public static Plc Attach(string name)
    {
        if (String.IsNullOrWhiteSpace(name) || name.Length>80)
            throw new ArgumentException("Upiši naziv lokalne Advanced instance.");
        return Open(new LocalRuntime(LocalRuntime.FindSdk()),name.Trim(),false);
    }

    internal static Plc Open(LocalRuntime runtime, string name, bool observing)
    {
        var link=new Plc(runtime,name,observing);
        try
        {
            // An observation can report a stopped CPU even when its I/O areas are unavailable.
            if (!observing) link.BindAreas();
            return link;
        }
        catch {try {link.Dispose();} catch {} throw;}
    }

    void BindAreas()
    {
        if (readOutputByte!=null) return;
        var inProp=instanceType.GetProperty("InputArea");
        var outProp=instanceType.GetProperty("OutputArea");
        if (inProp==null || outProp==null) throw new MissingMemberException("API V8.0: procesna slika I/Q");
        var readIn=inProp.PropertyType.GetMethod("ReadByte",new Type[]{typeof(uint)});
        var readOut=outProp.PropertyType.GetMethod("ReadByte",new Type[]{typeof(uint)});
        var write=readOnly?null:inProp.PropertyType.GetMethod("WriteBit",new Type[]{typeof(uint),typeof(byte),typeof(bool)});
        if (readIn==null || readOut==null || (!readOnly && write==null))
            throw new MissingMethodException("API V8.0: "+(readOnly?"ReadByte":"WriteBit ili ReadByte"));
        object ins=inProp.GetValue(instance,null), outs=outProp.GetValue(instance,null);
        if (ins==null || outs==null) throw new InvalidOperationException("Procesna slika I/Q nije dostupna.");
        inputs=ins; outputs=outs; readInputByte=readIn; readOutputByte=readOut; writeBit=write;
    }

    void Write(int bit, bool value)
    {
        writeBit.Invoke(inputs,new object[]{(uint)0,(byte)bit,value});
    }

    internal void ConfigureAnalog()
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

    string InstanceDetail(string name)
    {
        var member=instanceType.GetProperty(name);
        if (member==null) return "";
        try {return Convert.ToString(member.GetValue(instance,null),CultureInfo.InvariantCulture).Trim();}
        catch (TargetInvocationException) {return "";}
    }

    public PlcIdentity Describe()
    {
        return new PlcIdentity {name=InstanceDetail("Name"),id=InstanceDetail("ID"),article=InstanceDetail("ArticleNumber")};
    }

    public string State
    {
        get {return Convert.ToString(operatingState.GetValue(instance,null),CultureInfo.InvariantCulture);}
    }

    void Apply(string bits)
    {
        // Remove the run permissive first, or enable it last, when bits change together.
        var order=bits.Length>1 && bits[1]=='0'?new int[]{1,0,2,3,4,5,6,7}:new int[]{0,2,3,4,5,6,7,1};
        foreach (int bit in order)
        {
            int mask=1<<bit;
            if (bit>=bits.Length)
            {
                if ((owned & mask)!=0) { Write(bit,false); owned &= ~mask; }
                continue;
            }
            if (previousBits!=null && bit<previousBits.Length && previousBits[bit]==bits[bit]) continue;
            owned |= mask;
            Write(bit,bits[bit]=='1');
        }
        previousBits=bits;
    }

    long? ReadVirtualMs()
    {
        if (systemTime==null || systemTime.PropertyType!=typeof(DateTime)) return null;
        try
        {
            var value=(DateTime)systemTime.GetValue(instance,null);
            if (value.Year<1970) return null;
            return value.Ticks/TimeSpan.TicksPerMillisecond;
        }
        catch (TargetInvocationException) { return null; }
    }

    public PlcSample Exchange(string bits, bool timed=false)
    {
        if (readOnly || analog) throw new InvalidOperationException("Pogrešan način razmjene.");
        if (bits==null || (bits.Length!=1 && bits.Length!=3 && bits.Length!=4 && bits.Length!=8) || bits.Trim('0','1').Length!=0)
            throw new ArgumentException("Očekuje se jedan, tri, četiri ili osam digitalnih ulaza.");
        return Sample(bits,timed);
    }

    public PlcSample ReadInitialState(bool timed=false) {return Sample(null,timed);}

    PlcSample Sample(string bits,bool timed,int a=0,int b=0,bool enable=false)
    {
        var result=new PlcSample {state=State,analogSupported=analog};
        if (!String.Equals(result.state,"Run",StringComparison.OrdinalIgnoreCase))
        {
            if (bits!=null)
            {
                if (String.Equals(result.state,"Stop",StringComparison.OrdinalIgnoreCase))
                {
                    if(analog) ClearAnalog();
                    Apply(new string('0',bits.Length));
                }
                previousBits=null;
            }
            return result;
        }
        BindAreas();
        // Bracket writes and both image reads with the instance's own virtual clock.
        if (timed) result.beforeMs=ReadVirtualMs();
        if (bits!=null) {
            if(analog && !enable) ClearAnalog();
            Apply(bits);
            if(analog && enable) { WriteAnalog(a,b); EnableAnalog(true); }
        }
        if(analog) {
            result.ai0=(ReadInput(64)<<8)|ReadInput(65);
            result.ai1=(ReadInput(66)<<8)|ReadInput(67);
            result.aiEnable=(ReadInput(1)&16)!=0;
        }
        var offset=new object[]{(uint)0};
        byte inputImage=Convert.ToByte(readInputByte.Invoke(inputs,offset));
        byte outputImage=Convert.ToByte(readOutputByte.Invoke(outputs,offset));
        if (timed)
        {
            result.afterMs=ReadVirtualMs();
            result.state=State;
            if (!String.Equals(result.state,"Run",StringComparison.OrdinalIgnoreCase)) return result;
        }
        result.inputByteBits=Levels(inputImage,8);
        result.inputBits=result.inputByteBits.Substring(0,4);
        result.inputs=result.inputBits.Substring(0,3);
        result.outputBits=Levels(outputImage,6);
        result.h1=(outputImage & 1)!=0; result.h2=(outputImage & 2)!=0;
        return result;
    }

    static string Levels(byte image,int count)
    {
        var levels=new char[count];
        for (int bit=0;bit<count;bit++) levels[bit]=(image & (1<<bit))!=0?'1':'0';
        return new string(levels);
    }

    public void Dispose()
    {
        if (instance==null) return;
        var old=instance; instance=null;
        try
        {
            if (!readOnly && inputs!=null && writeBit!=null)
            {
                Exception failure=null;
                if(analogOwned) try { ClearAnalog(); } catch(Exception e) { failure=e; }
                foreach (int bit in new int[]{1,0,2,3,4,5,6,7})
                    if ((owned & (1<<bit))!=0)
                    try {Write(bit,false);} catch (Exception e) {if (failure==null) failure=e;}
                if (failure!=null) throw failure;
            }
        }
        finally
        {
            var disposable=old as IDisposable;
            if (disposable!=null) disposable.Dispose();
            inputs=null; outputs=null; previousBits=null;
        }
    }
}

#if !R5_TIA_ONLY
// A virtual WLAN bridge for the two local PLCSIM instances in the road experiment.
// Read both senders before updating either receiver. The lamp outputs belong to the CPUs.
internal sealed class WorksPair : IDisposable
{
    readonly Plc a, b;
    readonly System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();
    long lastPacket = -2000, resumeAfter;
    bool linkUp;
    string toA = "0000", toB = "0000";

    WorksPair(Plc first, Plc second) { a=first; b=second; }

    internal static WorksPair Attach(string names)
    {
        string[] pair=names.Split('\n');
        if(pair.Length!=2 || String.Equals(pair[0].Trim(),pair[1].Trim(),StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Upiši dva različita naziva lokalnih Advanced instanci.");
        var first=Plc.Attach(pair[0]);
        try { return new WorksPair(first,Plc.Attach(pair[1])); }
        catch { first.Dispose(); throw; }
    }

    static string Telegram(PlcSample peer,long now)
    {
        bool beat=((peer.afterMs ?? now)/500)%2==1;
        return "1"+peer.outputBits[0]+peer.outputBits[3]+(beat?"1":"0");
    }

    internal object Tick(bool online)
    {
        long now=time.ElapsedMilliseconds;
        // An expired host poll or a new radio association starts a fresh session.
        if(online && (!linkUp || now-lastPacket>=2000 && lastPacket>=0))
        {
            toA=toB="0000"; lastPacket=-2000; resumeAfter=now+500;
        }
        linkUp=online;
        var fromA=a.ReadInitialState(true);
        var fromB=b.ReadInitialState(true);
        if(fromA.outputBits==null || fromB.outputBits==null)
        {
            toA=toB="0000"; lastPacket=-2000; resumeAfter=now+500;
        }
        else if(online && now>=resumeAfter)
        {
            toA=Telegram(fromB,now); toB=Telegram(fromA,now); lastPacket=now;
        }
        bool fresh=now-lastPacket<2000;
        var sampleA=a.Exchange(fresh?toA:"0000",true);
        var sampleB=b.Exchange(fresh?toB:"0000",true);
        return new {ok=true,a=sampleA,b=sampleB,online=linkUp,fresh=fresh};
    }

    public void Dispose()
    {
        try { a.Dispose(); }
        finally { b.Dispose(); }
    }
}
#endif
