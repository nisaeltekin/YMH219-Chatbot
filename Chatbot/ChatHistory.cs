using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Chatbot
{
    // Konuşma geçmişi: mesajları sırayla bir koleksiyonda (List) tutar, JSON dosyasına kaydeder ve geri yükler.
    // Bot bu geçmiş sayesinde önceki mesajların bağlamını hatırlar.
    public class ChatHistory
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly List<ChatMessage> _messages = new List<ChatMessage>();

        public IReadOnlyList<ChatMessage> Messages => _messages;
        public int Count => _messages.Count;

        public void Add(ChatMessage message) => _messages.Add(message);

        public bool Remove(ChatMessage message) => _messages.Remove(message);

        public void Clear() => _messages.Clear();

        // Modele gönderilecek son mesajlar (bağlam penceresi taşmasın diye en fazla maxCount mesaj)
        public IEnumerable<ChatMessage> GetContext(int maxCount) =>
            _messages.Where(m => m.Content.Length > 0).TakeLast(maxCount);

        public void SaveToFile(string path)
        {
            string tempPath = path + ".tmp";
            try
            {
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }
                using (StreamWriter writer = new StreamWriter(tempPath, false, new UTF8Encoding(false)))
                {
                    writer.Write(JsonSerializer.Serialize(_messages, JsonOptions));
                }
                File.Move(tempPath, path, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new ChatException(ChatErrorKind.File, "Sohbet kaydedilemedi:\n" + path + "\n\n" + ex.Message, ex);
            }
        }

        // Dosyadaki sohbeti yükler; mevcut geçmişin yerine geçer
        public void LoadFromFile(string path)
        {
            if (!File.Exists(path))
            {
                throw new ChatException(ChatErrorKind.File, "Sohbet dosyası bulunamadı:\n" + path);
            }

            List<ChatMessage?>? loaded;
            try
            {
                using StreamReader reader = new StreamReader(path, Encoding.UTF8);
                string json = reader.ReadToEnd();
                loaded = string.IsNullOrWhiteSpace(json)
                    ? new List<ChatMessage?>()
                    : JsonSerializer.Deserialize<List<ChatMessage?>>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new ChatException(ChatErrorKind.File, "Sohbet dosyası bozuk veya geçerli bir sohbet dosyası değil:\n" + path, ex);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new ChatException(ChatErrorKind.File, "Sohbet dosyası okunamadı:\n" + path + "\n\n" + ex.Message, ex);
            }

            _messages.Clear();
            _messages.AddRange((loaded ?? new List<ChatMessage?>()).Where(m => m != null && m.Content.Length > 0).Select(m => m!));
        }

        // Sohbeti okunabilir metin dosyası olarak dışa aktarır
        public void ExportText(string path)
        {
            try
            {
                using StreamWriter writer = new StreamWriter(path, false, new UTF8Encoding(true));
                writer.WriteLine($"SOHBET KAYDI - {DateTime.Now:dd.MM.yyyy HH:mm}");
                writer.WriteLine(new string('=', 60));
                foreach (ChatMessage message in _messages)
                {
                    writer.WriteLine();
                    writer.WriteLine($"[{message.Time:HH:mm}] {(message.IsUser ? "Sen" : "Bot (" + message.Model + ")")}:");
                    writer.WriteLine(message.Content);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new ChatException(ChatErrorKind.File, "Dosya yazılamadı:\n" + path + "\n\n" + ex.Message, ex);
            }
        }
    }
}