using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TimersApp.Core;
using TimersApp.Desktop;

internal static class AppearanceUpdateChecks
{
    public static void Run(MainWindow host)
    {
        void Require(bool condition,string message) { if(!condition)throw new Exception(message); }
        var settings=new AppSettings();
        Require(settings.ShowDecimalHours && settings.DecimalPlaces==1,"Decimal default");
        Require(Appearance.DecimalHours(TimeSpan.FromMinutes(90),1)==1.5m.ToString("0.0")+" h","90 minutes must be 1.5 hours");
        Require(Appearance.DecimalHours(TimeSpan.FromMinutes(91),2)==(91m/60).ToString("0.00")+" h","Two-place conversion");
        var copy=Appearance.Copy(new AppSettings { ShowDecimalHours=false,DecimalPlaces=2,Colors=new(){Button="#123456"} });
        Require(!copy.ShowDecimalHours&&copy.DecimalPlaces==2&&copy.Colors.Button=="#123456","Preferences round trip");
        var legacy=new Workspace { Settings=new(){Colors=new(){Button="#123456"},AppBackground=new(){Color="#0E1525"},DefaultStyle=new(){Background=new(){Color="#182338"}}} };
        legacy.Presets.Add(new(){Style=new(){Background=new(){Color="#123456"}}});
        var loaded=WorkspaceStore.Decode(System.Text.Json.JsonSerializer.Serialize(legacy).Replace("\"UseThemeColor\":false,",""));
        Require(loaded.Settings.AppBackground.UseThemeColor&&loaded.Settings.DefaultStyle.Background.UseThemeColor,"Legacy default backgrounds follow theme");
        Require(!loaded.Presets.Last().Style.Background.UseThemeColor,"Legacy custom backgrounds retained");
        Require(loaded.Settings.Colors.Button=="#123456","Stored colors survive decode");
        var control=new NumberSlider("Test numeric entry",0,100,20);
        var row=(DockPanel)control.Children[1]; var entry=row.Children.OfType<TextBox>().Single();
        void Enter()=>entry.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(host),0,System.Windows.Input.Key.Enter){RoutedEvent=UIElement.KeyDownEvent});
        entry.Text="37";Enter();Require(control.Value==37,"Typed value commits on Enter");
        entry.Text="999";Enter();Require(control.Value==100,"Entry clamped to maximum");
        entry.Text="NaN";Enter();Require(control.Value==100,"Invalid entry preserves previous value");
        entry.Text="not a number";Enter();Require(control.Value==100,"Invalid input rejected");
        entry.Text=37.5.ToString();
        entry.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(host),0,System.Windows.Input.Key.Enter){RoutedEvent=UIElement.KeyDownEvent});
        Require(control.Value==37.5,"Enter preserves fractional input");
        entry.Text="83";
        entry.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(host),0,System.Windows.Input.Key.Escape){RoutedEvent=UIElement.KeyDownEvent});
        Require(control.Value==37.5,"Escape discards pending input");
        entry.Text=(.125).ToString();Enter();Require(control.Value==.125,"Three-place fraction preserved");
        control.Value=1d/3;int changes=0;control.ValueChanged+=(_,_)=>changes++;
        entry.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,0,entry,null){RoutedEvent=System.Windows.Input.Keyboard.LostKeyboardFocusEvent});
        Require(control.Value==1d/3&&changes==0,"Read/blur cannot change stored precision");
        entry.Text="0.625";
        entry.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,0,entry,null){RoutedEvent=System.Windows.Input.Keyboard.LostKeyboardFocusEvent});
        Require(control.Value==.625&&changes==1,"Edited blur commits exactly once");
        Require(!Theme.ReadableBackground("#FFFFFF")&&!Theme.ReadableBackground("Transparent")&&Theme.ReadableBackground("#182338"),"White text contrast guard");
        var culture=System.Globalization.CultureInfo.CurrentCulture;
        try { System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            Require(Appearance.DecimalHours(TimeSpan.FromMinutes(63),1)=="1.1 h","Decimal midpoint");
            Require(Appearance.DecimalHours(TimeSpan.Zero,2)=="0.00 h","Decimal zero");
        } finally {System.Globalization.CultureInfo.CurrentCulture=culture;}
        var old=Appearance.Copy(host.Engine.Workspace.Settings.Colors);
        Theme.Apply(new(){Window="#102030",Panel="#203040",Button="#304050",Input="#405060",Accent="#607080"});
        try
        {
            Theme.Apply(new(){Panel="#FFFFFF"});
            Require(((SolidColorBrush)Application.Current.Resources["PanelBackground"]).Color==(Color)ColorConverter.ConvertFromString("#182338"),"Unreadable imported background falls back");
            Theme.Apply(new(){Window="#102030",Panel="#203040",Button="#304050",Input="#405060",Accent="#607080"});
            var combo=new ComboBox{ItemsSource=new[]{"One","Two"},SelectedIndex=0};
            combo.SetResourceReference(FrameworkElement.StyleProperty,typeof(ComboBox)); combo.ApplyTemplate();
            Require(((SolidColorBrush)combo.Foreground).Color==Colors.White,"Combo foreground");
            Require(((SolidColorBrush)combo.Background).Color==(Color)ColorConverter.ConvertFromString("#304050"),"Combo theme background");
            var text=new TextBox(); text.SetResourceReference(FrameworkElement.StyleProperty,typeof(TextBox)); Require(((SolidColorBrush)text.Foreground).Color==Colors.White,"Input foreground");
            Require(((SolidColorBrush)text.Background).Color==(Color)ColorConverter.ConvertFromString("#405060"),"Input theme background");
            var item=new ComboBoxItem();item.SetResourceReference(FrameworkElement.StyleProperty,typeof(ComboBoxItem));Require(((SolidColorBrush)item.Foreground).Color==Colors.White,"Dropdown item foreground");
            Require(((SolidColorBrush)item.Background).Color==(Color)ColorConverter.ConvertFromString("#304050"),"Dropdown item background");
            combo.IsEnabled=false;Require(combo.Opacity<1,"Disabled dropdown is visibly disabled");
            var grid=new DataGrid();grid.SetResourceReference(FrameworkElement.StyleProperty,typeof(DataGrid));Require(((SolidColorBrush)grid.Foreground).Color==Colors.White,"History foreground");
            Require(Math.Abs(host.AddTimerButton.ActualWidth-host.LayoutButton.ActualWidth)<1,"Add button square matches layout button");
        }
        finally { Theme.Apply(old); }
        IEnumerable<DependencyObject> Tree(DependencyObject node)
        {
            yield return node;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var child in Tree(VisualTreeHelper.GetChild(node,i))) yield return child;
        }
        host.UpdateLayout();TextColorChecks.AssertWhite(host);
        Require(!Tree(host.WorkspacePicker).OfType<TextBlock>().Any(t=>t.Text.Contains("WorkspaceInfo")),"Workspace selector must display the name, not record data");
        var dialog=host.CreateSettingsDialog();
        try
        {
            dialog.Show();dialog.UpdateLayout();TextColorChecks.AssertWhite(dialog);
            Require(!Tree(dialog).OfType<TextBlock>().Any(t=>t.Text.Contains("Round to nearest")),"Old rounding UI removed");
            Require(Tree(dialog).OfType<CheckBox>().Any(c=>c.Content?.ToString()?.Contains("Show minutes as a decimal")==true),"Decimal option present");
        }
        finally { dialog.Close(); }
        host.Engine.Workspace.Settings.WordExportFont="Arial";host.Engine.Workspace.Settings.WordExportFontSize=14;
        var export=ExportDialog.Create(host);
        try
        {
            export.Show();export.UpdateLayout();
            var resetWord=Tree(export).OfType<Button>().Single(b=>b.Content?.ToString()=="Reset Word to default");
            Require(Tree(export).OfType<Button>().Any(b=>b.Content?.ToString()=="Export Word…"),"Word export action missing");
            resetWord.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(host.Engine.Workspace.Settings.WordExportFont==""&&host.Engine.Workspace.Settings.WordExportFontSize==0,"Word reset must restore persisted defaults");
            Require(Tree(export).OfType<ComboBox>().Any(c=>c.SelectedItem?.ToString()=="Template default"),"Word font UI did not reset");
            foreach(var option in Tree(export).OfType<RadioButton>().ToArray())
            {
                option.IsChecked=true;export.UpdateLayout();TextColorChecks.AssertWhite(export);
                var labels=Tree(export).OfType<TextBlock>().Where(t=>t.IsVisible&&!string.IsNullOrWhiteSpace(t.Text)).ToArray();
                Require(labels.Length>0,"Export has visible labels");
                foreach(var label in labels)Require(label.Foreground is SolidColorBrush brush&&brush.Color==Colors.White,$"Export text must be pure white: {label.Text}");
            }
            var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)export.ActualWidth,(int)export.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(export);
            var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var output=System.IO.File.Create(System.IO.Path.Combine("artifacts","tests","export-white-text.png"));png.Save(output);
        }
        finally{export.Close();}
        var menu=new ContextMenu {PlacementTarget=host};
        var parent=new MenuItem {Header="Submenu"}; var childItem=new MenuItem {Header="White item"};parent.Items.Add(childItem);menu.Items.Add(parent);
        try
        {
            menu.IsOpen=true;menu.UpdateLayout();parent.IsSubmenuOpen=true;
            host.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
            var popup=(System.Windows.Controls.Primitives.Popup)parent.Template.FindName("PART_Popup",parent);
            Require(popup.IsOpen,"Submenu opens");TextColorChecks.AssertWhite(popup.Child);
            Require(((SolidColorBrush)((Border)popup.Child).Background).Color==((SolidColorBrush)Application.Current.Resources["ButtonBackground"]).Color,"Submenu uses theme background");
            Require(((SolidColorBrush)childItem.Foreground).Color==Colors.White,"Submenu text white");
        }
        finally {parent.IsSubmenuOpen=false;menu.IsOpen=false;}
    }
}
