using Avalonia.Controls;

namespace Chitra;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) => await View.StartAsync();
        Closed += (_, _) => View.Stop();
    }
}
