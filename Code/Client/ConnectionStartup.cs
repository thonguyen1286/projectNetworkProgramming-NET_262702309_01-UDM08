using System.Windows;
using UDM08.Client.Views;

namespace UDM08.Client;

public partial class App : Application
{
#if STANDALONE_CONNECTION
    // Khi có App.xaml của màn hình chat, WPF tự tạo Main.
    [STAThread]
    public static void Main() => new App().Run();
#endif

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        new ConnectionWindow().Show();
    }
}
