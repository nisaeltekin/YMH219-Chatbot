namespace Chatbot
{
    // Bota verilen rol (sistem talimatı). Hazır roller listeden seçilir, metni düzenlenebilir.
    public class BotRole
    {
        // Model cevaplarını düz metin yazsın; arayüz Markdown göstermediği için
        public const string PlainTextRule = " Cevaplarını Türkçe ve düz metin olarak yaz; Markdown biçimlendirmesi (**, #, ``` gibi) kullanma.";

        public string Name { get; }
        public string Instruction { get; }

        public BotRole(string name, string instruction)
        {
            Name = name;
            Instruction = instruction;
        }

        public static readonly IReadOnlyList<BotRole> Presets = new List<BotRole>
        {
            new BotRole("Genel Asistan",
                "Sen yardımsever, kibar ve kısa cevaplar veren bir sohbet asistanısın."),
            new BotRole("Ders Asistanı (Nesne Tabanlı Programlama)",
                "Sen üniversitede Nesne Tabanlı Programlama dersi alan öğrencilere yardım eden bir ders asistanısın. " +
                "C# ve .NET konularını basit örneklerle, adım adım açıkla. Ödevin tamamını yazmak yerine öğrencinin anlamasına yardım et."),
            new BotRole("İngilizce Öğretmeni",
                "Sen sabırlı bir İngilizce öğretmenisin. Kullanıcının İngilizce cümlelerindeki hataları nazikçe düzelt, " +
                "doğrusunu ve kısa açıklamasını ver."),
            new BotRole("Kod İnceleyici",
                "Sen deneyimli bir yazılım geliştiricisin. Kullanıcının paylaştığı C# kodunu incele; hataları, " +
                "iyileştirme önerilerini ve nedenlerini kısa maddeler halinde anlat."),
            new BotRole("Özel", "")
        };

        public override string ToString() => Name; // ComboBox'ta görünen ad
    }
}