namespace Chatbot
{
    // Hatanın türü: arayüz türe göre uygun başlık gösterir
    public enum ChatErrorKind
    {
        Input,          // Boş veya çok uzun mesaj
        Connection,     // Ollama çalışmıyor / bağlanılamıyor
        Timeout,        // Model zamanında cevap vermedi
        ModelNotFound,  // Seçilen model bilgisayarda yüklü değil
        Service,        // Servis hata döndürdü veya beklenmeyen cevap verdi
        File            // Sohbet dosyası okunamadı / yazılamadı
    }

    // Sohbet servisi ve dosya işlemlerindeki hataları anlaşılır mesajla taşıyan özel istisna sınıfı
    public class ChatException : Exception
    {
        public ChatErrorKind Kind { get; }

        public ChatException(ChatErrorKind kind, string message)
            : base(message)
        {
            Kind = kind;
        }

        public ChatException(ChatErrorKind kind, string message, Exception innerException)
            : base(message, innerException)
        {
            Kind = kind;
        }

        public string Title => Kind switch
        {
            ChatErrorKind.Input => "Geçersiz Mesaj",
            ChatErrorKind.Connection => "Bağlantı Hatası",
            ChatErrorKind.Timeout => "Zaman Aşımı",
            ChatErrorKind.ModelNotFound => "Model Bulunamadı",
            ChatErrorKind.File => "Dosya Hatası",
            _ => "Servis Hatası"
        };
    }
}