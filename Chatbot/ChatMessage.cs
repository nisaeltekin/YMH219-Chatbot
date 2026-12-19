using System.Text.Json.Serialization;

namespace Chatbot
{
    public enum ChatRole
    {
        User,
        Assistant
    }

    // Sohbetteki tek bir mesaj (kullanıcının veya botun)
    public class ChatMessage
    {
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ChatRole Role { get; init; }
        public string Content { get; set; } = "";     // Bot cevabı yazılırken parça parça büyür
        public DateTime Time { get; init; } = DateTime.Now;
        public string? Model { get; init; }            // Bot mesajını hangi model üretti
        public bool Interrupted { get; set; }          // Kullanıcı cevabı yarıda durdurduysa true

        public bool IsUser => Role == ChatRole.User;

        // Ollama API'sinin beklediği rol adı
        public string ApiRole => Role == ChatRole.User ? "user" : "assistant";

        public static ChatMessage FromUser(string text) => new ChatMessage { Role = ChatRole.User, Content = text };

        public static ChatMessage FromAssistant(string text, string model) =>
            new ChatMessage { Role = ChatRole.Assistant, Content = text, Model = model };
    }
}