using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;

// Electrical model of the PLC-700 R5. The CPU program runs in PLCSIM Advanced.
internal sealed class PatchLead
{
    internal readonly string A, B;
    internal PatchLead(string a, string b) { A = a; B = b; }
    internal bool Matches(string a, string b) { return A == a && B == b || A == b && B == a; }
}

internal sealed class Frame
{
    internal readonly string Bits;
    internal readonly int A, B;
    internal readonly bool Enabled;
    internal Frame(string bits, int a, int b, bool enabled) { Bits = bits; A = a; B = b; Enabled = enabled; }
    internal bool SameDigital(Frame other) { return Bits == other.Bits && Enabled == other.Enabled; }
    internal static readonly Frame Zero = new Frame("00000000", 0, 0, false);
}

internal sealed class Circuit
{
    internal readonly Dictionary<string, PointF> Ports = new Dictionary<string, PointF>();
    readonly List<PatchLead> defaults = new List<PatchLead>();
    internal readonly List<PatchLead> Wires = new List<PatchLead>();
    internal readonly HashSet<string> Keys = new HashSet<string>();
    internal readonly int[] Pots = new int[2]; // 0..100, one step is 0.1 V
    internal bool Main, S0, Tripped, Unstable, Sensor, Metal = true;
    internal int Gap = 12;
    internal int Inputs, Commands, Loads, Relays;
    internal bool Branch { get { return Main && S0 && !Tripped; } }

    internal Circuit()
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Wiring"))
        using (var reader = new StreamReader(stream))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string[] cells = line.Split('\t');
                if (cells[0] == "P")
                    Ports.Add(cells[1], new PointF(float.Parse(cells[2], CultureInfo.InvariantCulture),
                                                  float.Parse(cells[3], CultureInfo.InvariantCulture)));
                else defaults.Add(new PatchLead(cells[1], cells[2]));
            }
        }
        Restore();
    }

    internal bool Restore()
    {
        if (S0) return false;
        Wires.Clear(); Wires.AddRange(defaults); return true;
    }

    internal bool ChangeWire(string a, string b)
    {
        if (S0 || a == b || !Ports.ContainsKey(a) || !Ports.ContainsKey(b)) return false;
        int index = Wires.FindIndex(w => w.Matches(a, b));
        if (index >= 0) Wires.RemoveAt(index); else Wires.Add(new PatchLead(a, b));
        return true;
    }

    internal int Raw(int channel) { return Branch ? (Pots[channel] * 27648 + 50) / 100 : 0; }
    internal Frame Capture()
    {
        char[] bits = new char[8];
        for (int i = 0; i < bits.Length; i++) bits[i] = (Inputs & (1 << i)) != 0 ? '1' : '0';
        return new Frame(new string(bits), Raw(0), Raw(1), Branch);
    }

    sealed class Nodes
    {
        readonly Dictionary<string, string> parent = new Dictionary<string, string>();
        internal string Root(string key)
        {
            string next;
            if (!parent.TryGetValue(key, out next)) return key;
            return parent[key] = Root(next);
        }
        internal void Join(string a, string b)
        {
            a = Root(a); b = Root(b); if (a != b) parent[a] = b;
        }
    }

    static readonly string[] Contacts = {"START", "STOP", "S1", "S2", "SW1", "SW2"};
    internal static readonly string[] LampNames = {"H1", "H2", "H3", "BZ"};

    internal void Resolve()
    {
        int relays = Relays; bool sensor = Sensor;
        Inputs = Loads = Relays = 0; Unstable = Sensor = false;
        if (!Branch) return;
        int seen = 0;
        while (true)
        {
            int state = 1 << (relays + (sensor ? 4 : 0));
            if ((seen & state) != 0) { Unstable = true; return; }
            seen |= state;
            var nodes = new Nodes();
            for (int n = 1; n <= 16; n++) nodes.Join("L" + n, "+");
            for (int n = 1; n <= 8; n++) nodes.Join("M" + n, "0");
            foreach (var w in Wires) nodes.Join(w.A, w.B);
            foreach (string key in Contacts)
                if (Keys.Contains(key) != (key == "STOP")) nodes.Join(key + "-A", key + "-B");
            nodes.Join("LS-C", Keys.Contains("LS") ? "LS-NO" : "LS-NC");
            for (int n = 1; n <= 4; n++)
                if ((Commands & (1 << (n - 1))) != 0) nodes.Join("Q" + n + ".1", "Q" + n + ".2");
            for (int n = 1; n <= 2; n++)
                nodes.Join("R" + n + "-11", "R" + n + ((relays & (1 << (n - 1))) == 0 ? "-12" : "-14"));
            if (sensor) nodes.Join("B1+", "B1-S");
            string hot = nodes.Root("+"), neutral = nodes.Root("0");
            if (hot == neutral) { Tripped = true; return; }
            Func<string,string,bool> powered = (a,b) => nodes.Root(a) == hot && nodes.Root(b) == neutral;
            int nextRelays = 0;
            for (int n = 1; n <= 2; n++)
                if (powered("R" + n + "-A1", "R" + n + "-A2")) nextRelays |= 1 << (n - 1);
            bool nextSensor = Metal && Gap <= 4 && powered("B1+", "B1-");
            if (nextRelays == relays && nextSensor == sensor)
            {
                Relays = relays; Sensor = sensor;
                for (int i = 0; i < 8; i++) if (nodes.Root("I" + (i + 1)) == hot) Inputs |= 1 << i;
                for (int i = 0; i < 4; i++)
                    if (powered(LampNames[i] + "+", LampNames[i] + "-")) Loads |= 1 << i;
                return;
            }
            relays = nextRelays; sensor = nextSensor;
        }
    }
}
