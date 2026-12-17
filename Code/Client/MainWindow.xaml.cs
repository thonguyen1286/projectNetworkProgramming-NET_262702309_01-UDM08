using System.Windows;
using UDM08.Client.ViewModels;

namespace UDM08.Client;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new ChatViewModel();
    }
}
