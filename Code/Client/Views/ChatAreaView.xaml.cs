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

    // Chèn Emoji đúng vị trí con trỏ của ô soạn thảo và không kích hoạt gửi tin nhầm (TV6 - SCRUM-145).
    private void EmojiPicker_EmojiSelected(string emoji)
    {
        if (!MessageInputBox.IsEnabled || string.IsNullOrEmpty(emoji))
            return;

        (string newText, int newCaret) = InsertEmojiAtCaret(
            MessageInputBox.Text, MessageInputBox.CaretIndex, MessageInputBox.SelectionLength, emoji);

        MessageInputBox.Text = newText;
        MessageInputBox.CaretIndex = newCaret;
        MessageInputBox.Focus();
    }

    /// <summary>Chèn chuỗi emoji tại vị trí con trỏ (thay thế đoạn bôi đen nếu có) và trả về vị trí con trỏ mới.</summary>
    public static (string Text, int CaretIndex) InsertEmojiAtCaret(
        string? currentText, int caretIndex, int selectionLength, string emoji)
    {
        string text = currentText ?? string.Empty;
        int start = Math.Clamp(caretIndex, 0, text.Length);
        int length = Math.Clamp(selectionLength, 0, text.Length - start);

        string updated = text.Remove(start, length).Insert(start, emoji);
        return (updated, start + emoji.Length);
    }
}
