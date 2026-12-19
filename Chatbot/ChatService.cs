using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chatbot
{
    // Sohbet mantığını kapsülleyen servis sınıfı (ChatServisi).
    // Bilgisayarda çalışan Ollama'ya HttpClient ile POST isteği gönderir; istek gövdesi JSON olarak hazırlanır,
    // cevap parça parça (stream) okunup System.Text.Json ile çözümlenir. Konuşma geçmişi bağlam olarak gönderilir.
    public class ChatService
    {
        public const string DefaultBaseUrl = "http://localhost:11434";
        public const int MaxMessageLength = 4000;
        public const int MaxContextMessages = 20;   // Modele gönderilen en fazla geçmiş mesaj sayısı

        private static readonly HttpClient Http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);    // Ollama'ya bağlanma
        private static readonly TimeSpan FirstTokenTimeout = TimeSpan.FromSeconds(120); // Model yüklenip cevap başlayana kadar

        private bool _thinkSupported = true; // Bazı modeller "think" ayarını desteklemez; ilk hatada kapatılır

        public string BaseUrl { get; }
        public string Model { get; set; } = "";
        public string SystemPrompt { get; set; } = "";
        public ChatHistory History { get; } = new ChatHistory();

        public ChatService(string baseUrl = DefaultBaseUrl)
        {
            BaseUrl = baseUrl.TrimEnd('/');
        }

        // ---------- JSON istek/cevap modelleri (Ollama /api/chat) ----------
        private record ApiMessage(
            [property: JsonPropertyName("role")] string Role,
            [property: JsonPropertyName("content")] string Content);

        private class ApiRequest
        {
            [JsonPropertyName("model")] public string Model { get; init; } = "";
            [JsonPropertyName("messages")] public List<ApiMessage> Messages { get; init; } = new();
            [JsonPropertyName("stream")] public bool Stream { get; init; } = true;
            [JsonPropertyName("think")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public bool? Think { get; init; }
        }

        private class ApiChunk
        {
            [JsonPropertyName("message")] public ApiMessage? Message { get; init; }
            [JsonPropertyName("done")] public bool Done { get; init; }
            [JsonPropertyName("error")] public string? Error { get; init; }
            [JsonPropertyName("eval_count")] public int EvalCount { get; init; }
        }

        private class TagsResponse
        {
            [JsonPropertyName("models")] public List<TagModel> Models { get; init; } = new();
        }

        private class TagModel
        {
            [JsonPropertyName("name")] public string Name { get; init; } = "";
        }

        // Bilgisayarda yüklü modellerin listesini döndürür (GET /api/tags)
        public async Task<List<string>> GetModelsAsync(CancellationToken cancellationToken = default)
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ConnectTimeout);
            try
            {
                using HttpResponseMessage response = await Http.GetAsync(BaseUrl + "/api/tags", timeout.Token);
                response.EnsureSuccessStatusCode();
                string json = await response.Content.ReadAsStringAsync(timeout.Token);
                TagsResponse? tags = JsonSerializer.Deserialize<TagsResponse>(json);
                return (tags?.Models ?? new List<TagModel>()).Select(m => m.Name).Where(n => n.Length > 0).OrderBy(n => n).ToList();
            }
            catch (Exception ex) when (IsConnectionError(ex, cancellationToken))
            {
                throw ConnectionError(ex);
            }
            catch (JsonException ex)
            {
                throw new ChatException(ChatErrorKind.Service, "Ollama'dan beklenmeyen bir cevap geldi.", ex);
            }
        }

        // Kullanıcı mesajını geçmişe ekler, modele gönderir ve cevabı döndürür.
        // Cevap üretilirken gelen her parça "partial" ile arayüze bildirilir (canlı yazma efekti).
        public async Task<ChatMessage> SendAsync(string text, IProgress<string>? partial = null,
            CancellationToken cancellationToken = default)
        {
            string input = (text ?? "").Trim();
            if (input.Length == 0)
            {
                throw new ChatException(ChatErrorKind.Input, "Lütfen bir mesaj yazın.");
            }
            if (input.Length > MaxMessageLength)
            {
                throw new ChatException(ChatErrorKind.Input, $"Mesaj çok uzun ({input.Length} karakter). En fazla {MaxMessageLength} karakter gönderilebilir.");
            }
            if (string.IsNullOrWhiteSpace(Model))
            {
                throw new ChatException(ChatErrorKind.ModelNotFound, "Önce bir model seçin.");
            }

            ChatMessage userMessage = ChatMessage.FromUser(input);
            History.Add(userMessage);
            ChatMessage reply = ChatMessage.FromAssistant("", Model);
            StringBuilder content = new StringBuilder();

            try
            {
                await StreamReplyAsync(content, partial, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Kullanıcı durdurdu: o ana kadar gelen cevap korunur
                if (content.Length == 0)
                {
                    History.Remove(userMessage);
                    throw;
                }
                reply.Content = Clean(content.ToString());
                reply.Interrupted = true;
                History.Add(reply);
                return reply;
            }
            catch
            {
                History.Remove(userMessage); // Başarısız mesaj bağlamda kalmasın
                throw;
            }

            reply.Content = Clean(content.ToString());
            if (reply.Content.Length == 0)
            {
                History.Remove(userMessage);
                throw new ChatException(ChatErrorKind.Service, "Model boş bir cevap döndürdü. Lütfen tekrar deneyin.");
            }
            History.Add(reply);
            return reply;
        }

        private async Task StreamReplyAsync(StringBuilder content, IProgress<string>? partial, CancellationToken cancellationToken)
        {
            List<ApiMessage> messages = new List<ApiMessage>();
            if (!string.IsNullOrWhiteSpace(SystemPrompt))
            {
                messages.Add(new ApiMessage("system", SystemPrompt.Trim() + BotRole.PlainTextRule));
            }
            else
            {
                messages.Add(new ApiMessage("system", BotRole.PlainTextRule.Trim()));
            }
            messages.AddRange(History.GetContext(MaxContextMessages).Select(m => new ApiMessage(m.ApiRole, m.Content)));

            using CancellationTokenSource firstToken = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            firstToken.CancelAfter(FirstTokenTimeout);

            HttpResponseMessage response;
            try
            {
                response = await PostChatAsync(messages, _thinkSupported ? false : null, firstToken.Token);
                if (response.StatusCode == HttpStatusCode.BadRequest && _thinkSupported)
                {
                    string error = await ReadErrorAsync(response, firstToken.Token);
                    response.Dispose();
                    if (!error.Contains("think", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new ChatException(ChatErrorKind.Service, "Ollama isteği kabul etmedi:\n" + error);
                    }
                    _thinkSupported = false; // Model "think" ayarını desteklemiyor; ayarsız tekrar dene
                    response = await PostChatAsync(messages, null, firstToken.Token);
                }
            }
            catch (Exception ex) when (IsConnectionError(ex, cancellationToken))
            {
                throw firstToken.IsCancellationRequested && !cancellationToken.IsCancellationRequested && ex is OperationCanceledException
                    ? TimeoutError(ex)
                    : ConnectionError(ex);
            }

            using (response)
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    throw new ChatException(ChatErrorKind.ModelNotFound,
                        $"\"{Model}\" modeli bu bilgisayarda yüklü değil.\n\nListeden yüklü bir model seçin veya komut satırında şunu çalıştırın:\nollama pull {Model}");
                }
                if (!response.IsSuccessStatusCode)
                {
                    string error = await ReadErrorAsync(response, cancellationToken);
                    throw new ChatException(ChatErrorKind.Service, $"Ollama hata döndürdü (HTTP {(int)response.StatusCode}):\n{error}");
                }

                try
                {
                    using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                    using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                    bool started = false;
                    while (true)
                    {
                        // İlk parça gelene kadar zaman aşımı uygulanır; sonrasında kullanıcı "Durdur" diyene kadar beklenir
                        string? line = await reader.ReadLineAsync(firstToken.Token);
                        if (line == null)
                        {
                            break;
                        }
                        if (line.Length == 0)
                        {
                            continue;
                        }

                        ApiChunk? chunk = JsonSerializer.Deserialize<ApiChunk>(line);
                        if (chunk?.Error != null)
                        {
                            throw new ChatException(ChatErrorKind.Service, "Model cevap üretirken hata oluştu:\n" + chunk.Error);
                        }
                        string piece = chunk?.Message?.Content ?? "";
                        if (piece.Length > 0)
                        {
                            if (!started)
                            {
                                started = true;
                                firstToken.CancelAfter(Timeout.Infinite); // Cevap başladı: zaman aşımı kaldırılır
                            }
                            content.Append(piece);
                            partial?.Report(Clean(content.ToString()));
                        }
                        if (chunk?.Done == true)
                        {
                            break;
                        }
                    }
                }
                catch (JsonException ex)
                {
                    throw new ChatException(ChatErrorKind.Service, "Ollama'dan beklenmeyen bir cevap geldi.", ex);
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    throw TimeoutError(ex);
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is IOException)
                {
                    throw new ChatException(ChatErrorKind.Connection, "Ollama ile bağlantı cevap sırasında koptu.\n\nAyrıntı: " + ex.Message, ex);
                }
            }
        }

        private async Task<HttpResponseMessage> PostChatAsync(List<ApiMessage> messages, bool? think, CancellationToken token)
        {
            ApiRequest body = new ApiRequest { Model = Model, Messages = messages, Stream = true, Think = think };
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "/api/chat")
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
            // Sadece başlıklar gelince döner; gövde (cevap) parça parça okunur
            return await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        }

        private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken token)
        {
            string body = await response.Content.ReadAsStringAsync(token);
            try
            {
                using JsonDocument document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("error", out JsonElement error))
                {
                    return error.GetString() ?? body;
                }
            }
            catch (JsonException)
            {
                // Gövde JSON değilse olduğu gibi gösterilir
            }
            return body.Length > 300 ? body.Substring(0, 300) : body;
        }

        // Modelin Markdown işaretlerini temizler (arayüz düz metin gösterir)
        public static string Clean(string text)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string rawLine in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine;
                if (line.TrimStart().StartsWith("```"))
                {
                    continue; // Kod bloğu işaretleri atlanır, kodun kendisi kalır
                }
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("#"))
                {
                    line = trimmed.TrimStart('#').TrimStart();
                }
                else if (trimmed.StartsWith("* ") || trimmed.StartsWith("- "))
                {
                    line = line.Substring(0, line.Length - trimmed.Length) + "• " + trimmed.Substring(2);
                }
                sb.Append(line.Replace("**", "").Replace("__", "")).Append('\n');
            }
            return sb.ToString().TrimEnd('\n').Trim();
        }

        private static bool IsConnectionError(Exception ex, CancellationToken userToken) =>
            ex is HttpRequestException || (ex is OperationCanceledException && !userToken.IsCancellationRequested);

        private ChatException ConnectionError(Exception ex) =>
            new ChatException(ChatErrorKind.Connection,
                "Ollama servisine bağlanılamadı (" + BaseUrl + ").\n\n" +
                "Ollama'nın kurulu ve çalışır durumda olduğundan emin olun:\n" +
                "• Başlat menüsünden \"Ollama\" uygulamasını açın (saat yanındaki simgede görünür)\n" +
                "• Kurulu değilse: https://ollama.com/download\n\nAyrıntı: " + ex.Message, ex);

        private static ChatException TimeoutError(Exception ex) =>
            new ChatException(ChatErrorKind.Timeout,
                "Model zamanında cevap vermeye başlamadı.\n\nModel ilk kez yükleniyorsa biraz sürebilir; birkaç saniye sonra tekrar deneyin.", ex);
    }
}