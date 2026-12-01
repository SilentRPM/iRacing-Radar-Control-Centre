using System.Windows;
using System.Windows.Input;

namespace iRacingRadar;

public partial class RadarWindow : Window
{
    public RadarWindow()
    {
        InitializeComponent();
    }

    public void Configure(int rangeMetres, double size, double opacity, bool topmost)
    {
        Width = size;
        Height = size;
        Opacity = Math.Clamp(opacity, 0.4, 1.0);
        Topmost = topmost;
        Title = $"iRacing Radar • {rangeMetres}m";
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Hide();
}
