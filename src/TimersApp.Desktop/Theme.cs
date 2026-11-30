using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using TimersApp.Core;

namespace TimersApp.Desktop;

internal static class Theme
{
    internal static bool ReadableBackground(string value)
    {
        if(!Visuals.ValidColor(value))return false;
        var c=(Color)ColorConverter.ConvertFromString(value);
        double Linear(byte b){double s=b/255d;return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);}
        double luminance=.2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
        return c.A==255 && 1.05/(luminance+.05)>=4.5;
    }
    public static void Apply(ApplicationColors colors)
    {
        foreach (var (key, value, fallback) in new[] {
            ("WindowBackground", colors.Window, "#0E1525"), ("PanelBackground", colors.Panel, "#182338"),
            ("ButtonBackground", colors.Button, "#293B55"), ("InputBackground", colors.Input, "#24334C"),
            ("Accent", colors.Accent, "#53D9B0") })
        {
            var color = (Color)ColorConverter.ConvertFromString((key=="Accent" ? Visuals.ValidColor(value) : ReadableBackground(value)) ? value : fallback);
            if (Application.Current.Resources[key] is SolidColorBrush brush && !brush.IsFrozen) brush.Color = color;
            else Application.Current.Resources[key] = new SolidColorBrush(color);
        }
    }

    public static void Edit(MainWindow host, Window owner)
    {
        var draft = Appearance.Copy(host.Engine.Workspace.Settings.Colors);
        var dialog = new FormDialog(owner, "Application colors", 510);
        TextBox Field(string label, string value) { dialog.Label(label); var box = dialog.Text(value); ColorPicker.Attach(dialog.Fields, box, dialog); return box; }
        var window = Field("Application background", draft.Window);
        var panel = Field("Timer / panel background", draft.Panel);
        var button = Field("Buttons and dropdown lists", draft.Button);
        var input = Field("Input fields", draft.Input);
        var accent = Field("Accent", draft.Accent);
        dialog.Label("Interface text stays pure white. Choose dark backgrounds for readable contrast. Changes apply to this workspace.");
        dialog.Actions(("Restore defaults", () => { var c = new ApplicationColors(); window.Text=c.Window; panel.Text=c.Panel; button.Text=c.Button; input.Text=c.Input; accent.Text=c.Accent; }),
            ("Apply", () => {
                if (new[] {window, panel, button, input, accent}.Any(x => !Visuals.ValidColor(x.Text))) { MessageBox.Show(dialog, "Enter valid colors."); return; }
                if(new[]{window,panel,button,input}.Any(x=>!ReadableBackground(x.Text))) {MessageBox.Show(dialog,"Choose opaque, darker background colors so the white text stays readable.");return;}
                draft.Window=window.Text; draft.Panel=panel.Text; draft.Button=button.Text; draft.Input=input.Text; draft.Accent=accent.Text;
                host.Engine.Workspace.Settings.Colors=draft; Apply(draft); host.AppearanceChanged(); dialog.DialogResult=true;
            }), ("Cancel", () => dialog.Close()));
        dialog.ShowDialog();
    }
}

internal static class ColorPicker
{
    // The Windows common ChooseColor dialog; no external picker package or service.
    [StructLayout(LayoutKind.Sequential)]
    private struct ChooseColorData
    {
        public uint Size; public IntPtr Owner, Instance; public uint Result; public IntPtr CustomColors;
        public uint Flags; public IntPtr CustomData, Hook, Template;
    }
    [DllImport("comdlg32.dll", CharSet=CharSet.Unicode, EntryPoint="ChooseColorW")]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ChooseColor(ref ChooseColorData data);

    public static void Attach(Panel parent, TextBox box, Window owner)
    {
        int index=parent.Children.IndexOf(box); parent.Children.Remove(box);
        var row=new DockPanel(); var pick=new Button { Content="🎨", Width=38, Padding=new Thickness(4), Margin=new Thickness(6,0,0,0), ToolTip="Choose color with Windows color picker" };
        System.Windows.Automation.AutomationProperties.SetName(pick,"Choose color with Windows color picker");
        DockPanel.SetDock(pick,Dock.Right); row.Children.Add(pick); row.Children.Add(box); parent.Children.Insert(index,row);
        pick.Click+=(_,_)=> {
            var memory=Marshal.AllocHGlobal(16*sizeof(int));
            try {
                Marshal.Copy(new int[16],0,memory,16);
                Color initial=Visuals.ValidColor(box.Text)?(Color)ColorConverter.ConvertFromString(box.Text):Colors.White;
                var data=new ChooseColorData { Size=(uint)Marshal.SizeOf<ChooseColorData>(), Owner=new WindowInteropHelper(owner).Handle,
                    Result=(uint)(initial.R | initial.G<<8 | initial.B<<16), CustomColors=memory, Flags=0x1|0x2 };
                if(ChooseColor(ref data)) box.Text=$"#{data.Result & 255:X2}{(data.Result>>8)&255:X2}{(data.Result>>16)&255:X2}";
            } finally { Marshal.FreeHGlobal(memory); }
        };
    }
}
