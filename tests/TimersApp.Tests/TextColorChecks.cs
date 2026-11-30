using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TimersApp.Desktop;

internal static class TextColorChecks
{
    internal static void AssertWhite(DependencyObject root)
    {
        // Custom timer styles are user choices; this audit checks the application chrome.
        if(root is TimerCard)return;
        if(root is UIElement ui&&!ui.IsVisible)return;
        (string?,Brush?) text=root switch {
            TextBlock b=>(b.Text,b.Foreground),TextBox b=>(b.Text,b.Foreground),AccessText b=>(b.Text,b.Foreground),_ => (null,null)};
        if(!string.IsNullOrWhiteSpace(text.Item1) && (text.Item2 is not SolidColorBrush brush || brush.Color!=Colors.White))
            throw new Exception($"Non-white application text in {root.GetType().Name}: {text.Item1}");
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)AssertWhite(VisualTreeHelper.GetChild(root,i));
    }
}
