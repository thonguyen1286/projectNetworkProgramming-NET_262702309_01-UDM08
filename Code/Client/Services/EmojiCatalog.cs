namespace UDM08.Client.Services;

/// <summary>Nhóm biểu tượng Emoji Unicode (TV6 - SCRUM-144).</summary>
public sealed record EmojiCategory(string Name, string Icon, IReadOnlyList<string> Emojis);

/// <summary>Danh mục các nhóm Emoji Unicode dùng cho bảng chọn Emoji Picker.</summary>
public static class EmojiCatalog
{
    public static IReadOnlyList<EmojiCategory> Categories { get; } =
    [
        new("Cảm xúc", "😀", ["😀", "😁", "😂", "🤣", "😊", "😍", "🥰", "😘", "😎", "🤩", "😅", "😭", "😡", "🤔", "😴", "🥳"]),
        new("Cử chỉ", "👍", ["👍", "👎", "👋", "👏", "🙌", "🤝", "🙏", "👌", "✌️", "🤞", "💪", "🫶", "❤️", "💔", "🔥", "⭐"]),
        new("Hoạt động", "🎉", ["🎉", "🎂", "🎁", "☕", "🍕", "🍜", "⚽", "🎮", "🎵", "💻", "📱", "📌", "✅", "❌", "💡", "🚀"]),
        new("Thiên nhiên", "🌸", ["🌸", "🌻", "🍀", "🌈", "☀️", "🌙", "⛅", "❄️", "🐶", "🐱", "🐼", "🦊", "🦋", "🐝", "🌊", "✨"])
    ];
}
