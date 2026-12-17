using System.Windows;
using UDM08.Client.Views;

namespace UDM08.Client;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        new ConnectionWindow().Show();
    }
}
