using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class WiringDialog : Form
{
    readonly Circuit model;readonly Action changed;
    readonly ComboBox a=new ComboBox(), b=new ComboBox();
    readonly ListBox wires=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false};
    readonly TerminalOverview terminals;
    readonly Label message=Style.Label("Odaberi priključnice za dodavanje ili označi vodič na popisu.");
    internal WiringDialog(Circuit model,Action changed)
    {
        this.model=model;this.changed=changed;terminals=new TerminalOverview(model){Dock=DockStyle.Bottom,Height=350};Text="Ožičenje R5  ·  S0 = 0";StartPosition=FormStartPosition.CenterParent;
        Size=new Size(Math.Min(1180,Screen.FromControl(this).WorkingArea.Width-30),Math.Min(760,Screen.FromControl(this).WorkingArea.Height-30));MinimumSize=new Size(490,390);MinimizeBox=false;ShowInTaskbar=false;BackColor=Style.Paper;
        Font=new Font("Segoe UI",9);
        var top=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(7)};
        SetCombo(a,"Prvi kraj");SetCombo(b,"Drugi kraj");b.SelectedIndex=1;
        top.Controls.Add(a);top.Controls.Add(Style.Label("—"));top.Controls.Add(b);
        top.Controls.Add(Style.Button("Dodaj vodič",delegate{
            string one=(string)a.SelectedItem,two=(string)b.SelectedItem;
            if(one==two||model.Wires.Exists(w=>w.Matches(one,two))){message.Text="Odaberi dvije različite priključnice koje već nisu spojene.";return;}
            if(model.ChangeWire(one,two))Reload("Dodan vodič "+one+" – "+two+".");
        }));
        var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(5)};
        bottom.Controls.Add(Style.Button("Odspoji odabrani",delegate{
            int i=wires.SelectedIndex;if(i<0)return;var w=model.Wires[i];
            if(model.ChangeWire(w.A,w.B))Reload("Vodič je odspojen.");
        }));
        bottom.Controls.Add(Style.Button("Ukloni sve",delegate{
            if(!model.S0 && Confirm("Ukloniti sve vodiče s panela?")){model.Wires.Clear();Reload("Uklonjeni su svi vodiči.");}
        }));
        bottom.Controls.Add(Style.Button("Vrati početni spoj",delegate{
            if(Confirm("Vratiti početno ožičenje osam ulaza i četiri trošila?") && model.Restore())Reload("Vraćeno je početno ožičenje.");
        }));
        message.Dock=DockStyle.Bottom;message.AutoSize=false;message.Height=36;message.Padding=new Padding(7);
        Controls.Add(wires);Controls.Add(terminals);Controls.Add(message);Controls.Add(top);Controls.Add(bottom);
        Reload(null);
    }
    void SetCombo(ComboBox combo,string title)
    {
        combo.DropDownStyle=ComboBoxStyle.DropDownList;combo.Width=105;combo.AccessibleName=title;
        foreach(string port in model.Ports.Keys)combo.Items.Add(port);combo.SelectedIndex=0;
    }
    bool Confirm(string question)
    {
        return MessageBox.Show(this,question,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
    }
    void Reload(string text)
    {
        terminals.UpdatePins();wires.Items.Clear();foreach(var wire in model.Wires)wires.Items.Add(wire.A+"   —   "+wire.B);
        if(text!=null){message.Text=text;changed();}
    }
}
