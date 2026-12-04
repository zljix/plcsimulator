using System;
using System.IO;

// This test fixture is never included in the application or its ZIP.
namespace Siemens.Simatic.Simulation.Runtime
{
    public sealed class ImageArea
    {
        public readonly byte[] Bytes=new byte[68];
        public int AnalogWrites; public bool Fail;
        public byte ReadByte(uint n){if(Fail)throw new IOException("test loss");lock(Bytes)return Bytes[n];}
        public void WriteBit(uint n,byte bit,bool value)
        {lock(Bytes){int mask=1<<bit;Bytes[n]=(byte)(value?(Bytes[n]|mask):(Bytes[n]&~mask));}}
        public uint WriteBytes(uint start,byte[] values)
        {lock(Bytes){Array.Copy(values,0,Bytes,start,values.Length);AnalogWrites++;return (uint)values.Length;}}
    }
    public interface IInstance : IDisposable
    {
        string OperatingState{get;} ImageArea InputArea{get;} ImageArea OutputArea{get;}
    }
    public sealed class VirtualCpu:IInstance
    {
        public volatile string Mode="Run"; public volatile bool Released;
        readonly ImageArea ins=new ImageArea(),outs=new ImageArea();
        public string OperatingState{get{return Mode;}}
        public ImageArea InputArea{get{return ins;}}
        public ImageArea OutputArea{get{return outs;}}
        public void Dispose(){Released=true;}
    }
    public static class SimulationRuntimeManager
    {
        static VirtualCpu Cpu;
        public static IInstance Reset(){return Cpu=new VirtualCpu();}
        public static IInstance CreateInterface(string name)
        {if(name!="PLC_1")throw new ArgumentException("Pogrešan naziv");return Cpu;}
    }
}
