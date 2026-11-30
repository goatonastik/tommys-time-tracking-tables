using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

namespace TimersApp.Desktop;

public sealed class ScaleInput : StackPanel
{
    private readonly TextBox entry = new() { Width=60, Padding=new Thickness(5), VerticalContentAlignment=VerticalAlignment.Center };
    private double value=1;
    private readonly Slider slider = new() { Minimum=.25, Maximum=3, Width=90, SmallChange=.05, LargeChange=.25, Margin=new Thickness(6,0,0,0) };
    public event EventHandler? ValueChanged;
    public double Value { get=>value; set { this.value=Math.Clamp(value,.25,3); entry.Text=(this.value*100).ToString("0.##"); slider.Value=this.value; } }
    public string Label { get=>AutomationProperties.GetName(entry); set {AutomationProperties.SetName(entry,value);AutomationProperties.SetName(slider,value);foreach(var button in Children.OfType<Button>())AutomationProperties.SetName(button,(Equals(button.Content,"+")?"Increase ":"Decrease ")+value);} }
    public ScaleInput()
    {
        Orientation=Orientation.Horizontal; VerticalAlignment=VerticalAlignment.Center;
        var minus=new Button { Content="−",Width=27,Padding=new Thickness(3),Margin=new Thickness(2),ToolTip="Previous 25% step" };
        var plus=new Button { Content="+",Width=27,Padding=new Thickness(3),Margin=new Thickness(2),ToolTip="Next 25% step" };
        Children.Add(minus); Children.Add(entry); Children.Add(new TextBlock {Text="%",Margin=new Thickness(3,0,3,0)}); Children.Add(plus);
        Children.Add(slider); slider.ValueChanged+=(_,_)=>{if(Math.Abs(slider.Value-value)>.000001)Set(slider.Value);};
        AutomationProperties.SetName(minus,"Decrease scale"); AutomationProperties.SetName(plus,"Increase scale");
        minus.Click+=(_,_)=>Step(-1); plus.Click+=(_,_)=>Step(1);
        entry.LostKeyboardFocus+=(_,_)=>Commit(); entry.KeyDown+=(_,e)=>{ if(e.Key==Key.Enter){Commit();e.Handled=true;} if(e.Key==Key.Escape){Value=value;e.Handled=true;} }; Value=1;
    }
    private void Step(int direction) { double target=direction>0 ? (Math.Floor(value*4+.000001)+1)/4 : (Math.Ceiling(value*4-.000001)-1)/4; Set(target); }
    private void Set(double number) { number=Math.Clamp(number,.25,3);bool changed=Math.Abs(value-number)>.000001; Value=number; if(changed)ValueChanged?.Invoke(this,EventArgs.Empty); }
    private void Commit()
    {
        if(!double.TryParse(entry.Text.Trim().TrimEnd('%'),out double n)||!double.IsFinite(n)||n<25||n>300){entry.ToolTip="Enter 25–300%.";Value=value;return;}
        entry.ToolTip=null;Set(n/100);
    }
    internal void DiscardPendingEdit()=>Value=value;
}
internal sealed class NumberSlider : StackPanel
{
    private readonly Slider slider;
    private readonly TextBox number;
    private bool updating, edited;
    public double Value {get=>slider.Value; set { slider.Value=value; UpdateNumber(); }}
    public event EventHandler? ValueChanged;
    public NumberSlider(string label,double min,double max,double value,double step=1)
    {
        var caption=new TextBlock {Text=label,Margin=new Thickness(0,8,0,4)};Children.Add(caption);
        var row=new DockPanel();number=new TextBox {Width=70,Padding=new Thickness(5),TextAlignment=TextAlignment.Right};DockPanel.SetDock(number,Dock.Right);row.Children.Add(number);
        slider=new Slider {Minimum=min,Maximum=max,Value=value,TickFrequency=step,IsSnapToTickEnabled=false,SmallChange=step,LargeChange=Math.Max(step,(max-min)/10),Margin=new Thickness(0,0,8,0)};AutomationProperties.SetLabeledBy(slider,caption);row.Children.Add(slider);Children.Add(row);
        AutomationProperties.SetLabeledBy(number,caption);
        number.TextChanged+=(_,_)=>{if(!updating)edited=true;};
        slider.ValueChanged+=(_,_)=>{UpdateNumber();ValueChanged?.Invoke(this,EventArgs.Empty);};
        number.LostKeyboardFocus+=(_,_)=>Commit();
        number.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Commit();e.Handled=true;}else if(e.Key==Key.Escape){UpdateNumber();e.Handled=true;}};
        UpdateNumber();
    }
    private void UpdateNumber(){updating=true;try{number.Text=slider.Value.ToString("0.######");number.ToolTip=slider.Value.ToString("R");edited=false;}finally{updating=false;}}
    private void Commit()
    {
        if(!edited)return;
        edited=false;
        if(double.TryParse(number.Text,out double n)&&double.IsFinite(n))
        { number.ToolTip=null; slider.Value=Math.Clamp(n,slider.Minimum,slider.Maximum); }
        else number.ToolTip=$"Enter a number from {slider.Minimum} to {slider.Maximum}.";
        UpdateNumber();
    }
}
public sealed class ToolbarIcon : FrameworkElement
{
    private string kind="Plus"; public string Kind {get=>kind;set {if(kind==value)return;kind=value;InvalidateVisual();}}
    public ToolbarIcon(){Width=21;Height=21;}
    protected override void OnRender(DrawingContext dc)
    {
        dc.PushTransform(new ScaleTransform(ActualWidth/21,ActualHeight/21));
        var pen=new Pen(Brushes.White,1.7){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        void L(double a,double b,double c,double d)=>dc.DrawLine(pen,new Point(a,b),new Point(c,d));
        if(Kind=="AddTimer"){dc.DrawEllipse(null,pen,new Point(10.5,11),8,8);L(3,2,6,1);L(15,1,18,2);L(5,18,3,20);L(16,18,18,20);L(7,11,14,11);L(10.5,7,10.5,15);}
        else if(Kind=="Save"){dc.DrawRectangle(null,pen,new Rect(2,2,17,17));dc.DrawRectangle(null,pen,new Rect(5,2,10,6));dc.DrawRectangle(null,pen,new Rect(5,13,11,6));}
        else if(Kind=="Rename"){L(1,18,6,3);L(6,3,11,18);L(3,12,9,12);L(12,15,18,7);L(14,17,20,9);L(12,15,12,18);L(12,18,14,17);}
        else if(Kind=="Copy"){dc.DrawRectangle(null,pen,new Rect(7,2,12,12));dc.DrawRectangle((Brush)Application.Current.FindResource("ButtonBackground"),pen,new Rect(2,7,12,12));}
        else if(Kind=="Delete"){L(4,4,17,17);L(17,4,4,17);}
        else if(Kind=="Link"){dc.PushTransform(new RotateTransform(-35,10,10));dc.DrawRoundedRectangle(null,pen,new Rect(1,6,12,8),4,4);dc.DrawRoundedRectangle(null,pen,new Rect(8,6,12,8),4,4);dc.Pop();}
        else if(Kind is "Grid" or "List"){dc.DrawRectangle(null,pen,new Rect(2,2,17,17));if(Kind=="Grid"){L(8,2,8,19);L(13,2,13,19);L(2,8,19,8);L(2,13,19,13);}else for(int y=5;y<19;y+=4)L(5,y,16,y);}
        else if(Kind=="GrowClock"){dc.PushOpacity(.35);dc.DrawEllipse(null,pen,new Point(12,9),8,8);dc.Pop();dc.DrawEllipse(null,pen,new Point(7,14),5.5,5.5);L(7,11,7,14);L(7,14,10,14);L(10,10,18,2);L(13,2,18,2);L(18,2,18,7);}
        else{L(3,10.5,18,10.5);L(10.5,3,10.5,18);}
        dc.Pop();
    }
}
