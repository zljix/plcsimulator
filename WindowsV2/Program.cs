using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("PLC-700 R5 · STEP 7 Basic V14")]
[assembly: AssemblyProduct("PLC-700 R5 za Windows")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]
[assembly: InternalsVisibleTo("PanelChecks")]

internal static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static void Main()
    {
        if(Environment.OSVersion.Platform==PlatformID.Win32NT)SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new PanelWindow());
    }
}

internal static class Style
{
    internal static readonly Color Ink=Color.FromArgb(29,53,59), Teal=Color.FromArgb(15,100,98);
    internal static readonly Color Paper=Color.FromArgb(247,249,247);
    internal static Button Button(string text, EventHandler click)
    {
        var b=new Button {Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            FlatStyle=FlatStyle.Flat,BackColor=Paper,ForeColor=Ink,Padding=new Padding(8,3,8,3),
            Margin=new Padding(3),UseMnemonic=false};
        b.FlatAppearance.BorderColor=Color.FromArgb(174,190,186); b.Click+=click;return b;
    }
    internal static void Primary(Button b){b.BackColor=Teal;b.ForeColor=Color.White;b.FlatAppearance.BorderColor=Teal;}
    internal static Label Label(string value,bool bold=false)
    {
        return new Label{Text=value,AutoSize=true,ForeColor=Ink,Margin=new Padding(3,3,3,2),
            Font=new Font("Segoe UI",bold?10:9,bold?FontStyle.Bold:FontStyle.Regular)};
    }
}
