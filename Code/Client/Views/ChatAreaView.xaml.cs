using System.Windows.Controls;
using System.Windows.Input;
using UDM08.Client.ViewModels;

namespace UDM08.Client.Views;

/// <summary>
/// Interaction logic for ChatAreaView.xaml
/// </summary>
public partial class ChatAreaView : UserControl
{
    public ChatAreaView()
    {
        InitializeComponent();
    }

    private void MessageInputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        // Shift+Enter: cho phép TextBox tự xuống dòng (AcceptsReturn="True").
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            return;
        }

        // Enter đơn thuần: gửi tin nhắn và chặn chèn ký tự xuống dòng.
        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (DataContext is ChatViewModel viewModel
                && viewModel.IsConnected
                && viewModel.SendMessageCommand.CanExecute(null))
            {
                viewModel.SendMessageCommand.Execute(null);
            }
        }
    }
}
