# YMH219 - LLM ile Sohbet Botu (Chatbot)

Nesne Tabanlı Programlama (YMH 219) dersi için C# ve Windows Forms ile geliştirilmiş bir sohbet botu uygulamasıdır. Uygulama, bilgisayarda yerel olarak çalışan bir **büyük dil modeline (LLM)** **Ollama** üzerinden bağlanır. Kullanıcının mesajları **HttpClient** ile **JSON gövdeli POST isteği** olarak gönderilir, cevap **asenkron (async/await)** olarak parça parça okunur ve **System.Text.Json** ile çözümlenir. Konuşma geçmişi bir koleksiyonda tutulup her istekte modele gönderildiği için bot önceki mesajların **bağlamını hatırlar**.

## Kullanılan Teknolojiler ve Model
| Teknoloji | Kullanım amacı |
|---|---|
| C# / .NET 10, Windows Forms | Uygulama ve arayüz |
| `System.Net.Http.HttpClient` | Ollama'ya POST (`/api/chat`) ve GET (`/api/tags`) istekleri |
| `async` / `await`, `CancellationToken` | Arayüzü bloklamadan cevap bekleme ve cevabı durdurabilme |
| `System.Text.Json` | İstek gövdesini JSON'a dönüştürme, cevabı çözümleme, sohbeti dosyaya kaydetme |
| **Ollama** (v0.40) | Büyük dil modelini bilgisayarda yerel çalıştıran servis ([ollama.com](https://ollama.com)) |
| **gemma4:e4b** | Kullanılan dil modeli (Google Gemma 4, 7.5B parametre). Bilgisayarda yüklü başka bir model de seçilebilir |

> **Model tercihi:** Ücretsiz ve **yerel** çalışan **Ollama** tercih edilmiştir. Bulut API'si kullanılmadığı için **API anahtarı yoktur**; depoda saklanması gereken gizli bir bilgi bulunmaz ve sohbetler bilgisayarın dışına çıkmaz.
>
> Ek NuGet paketi kullanılmamıştır; tüm kütüphaneler .NET ile birlikte gelir.

## Kurulum ve Çalıştırma
1. **Ollama'yı kurun:** [ollama.com/download](https://ollama.com/download) adresinden indirip kurun. Kurulumdan sonra Ollama arka planda çalışır (saatin yanındaki simgelerde görünür).
2. **Bir model indirin** (komut satırında):
   ```
   ollama pull gemma4:e4b
   ```
   Daha küçük bir model de kullanılabilir (ör. `ollama pull gemma3:1b`).
3. Depoyu klonlayın: `git clone https://github.com/nisaeltekin/YMH219-Chatbot.git`
4. `YMH219-Chatbot.slnx` dosyasını Visual Studio ile açın ve **F5** ile çalıştırın.
5. Uygulama açılınca yüklü modeller otomatik listelenir. Mesajınızı yazıp **Enter**'a basın.

## Temel Özellikler
**Sohbet**
- Mesaj yazıp gönderme (Enter: gönder, Shift+Enter: yeni satır); mesajlar konuşma balonları halinde gösterilir
- Botun cevabı üretildikçe **canlı olarak** (parça parça) ekrana yazılır
- **Bağlam yönetimi:** konuşma geçmişi `List<ChatMessage>` koleksiyonunda tutulur ve her istekte modele gönderilir; bot önceki mesajları hatırlar (bağlam taşmasın diye son 20 mesaj gönderilir)
- Cevabı **Durdur** düğmesiyle yarıda kesebilme (o ana kadar yazılan kısım korunur)
- Mesaja sağ tıklayıp **kopyalama**

**İsteğe bağlı geliştirmeler (dördü de yapıldı)**
- **Bota sistem talimatı / rol verme:** Genel Asistan, Ders Asistanı (Nesne Tabanlı Programlama), İngilizce Öğretmeni, Kod İnceleyici veya **Özel** talimat (düzenlenebilir)
- **Sohbet geçmişini dosyaya kaydetme / okuma:** sohbet JSON dosyası olarak kaydedilip tekrar açılabilir; ayrıca son sohbet her cevaptan sonra otomatik kaydedilir ve uygulama açılınca geri yüklenir. Sohbet **.txt olarak dışa aktarılabilir**
- **Kullanılacak modeli seçme:** bilgisayarda yüklü modeller Ollama'dan okunup listelenir (⟳ ile yenilenir)
- **Geçmişi temizleme komutu:** **Yeni Sohbet** düğmesi veya mesaj kutusuna `/temizle` yazmak

**Kullanıcı geri bildirimi ve hata yönetimi**
- Başlıkta durum göstergesi: **OLLAMA BAĞLI / OLLAMA KAPALI / MODEL YOK / BOT YAZIYOR**
- Alt satırda bağlamdaki mesaj sayısı, durum çubuğunda cevap süresi gösterilir; kullanılamayan düğmeler gri ve pasif görünür
- Anlaşılır hata mesajları, uygulama çökmez:
  - **Ollama çalışmıyor / servise erişilemiyor** (nasıl açılacağı ve indirileceği yazılır)
  - Seçilen **model yüklü değil** (`ollama pull` komutu önerilir)
  - Model zamanında cevap vermedi (zaman aşımı), cevap sırasında bağlantı koptu
  - Boş veya çok uzun mesaj, bozuk / bulunamayan sohbet dosyası
- Hata olduğunda gönderilen mesaj kaybolmaz, tekrar denemek için yazı kutusuna geri konur ve geçmişe eklenmez

## Sınıf Yapısı
| Sınıf | Görevi |
|---|---|
| `ChatService` | **Sohbet servisi sınıfı (ChatServisi).** Ollama'ya HttpClient ile JSON gövdeli POST isteği gönderir, cevabı akış (stream) olarak okuyup çözümler, bağlamı yönetir, hataları yakalar, yüklü modelleri listeler |
| `ChatHistory` | Konuşma geçmişini `List<ChatMessage>` koleksiyonunda tutar; JSON dosyasına kaydetme/yükleme ve .txt dışa aktarma |
| `ChatMessage` | Tek bir mesaj: rol (kullanıcı/bot), içerik, zaman, model |
| `BotRole` | Bota verilen rol (sistem talimatı) ve hazır roller |
| `ChatBubble` | Mesajı konuşma balonu olarak çizen özel kontrol (`Control` sınıfından kalıtım) |
| `ChatException` | Hata türüyle (bağlantı, model bulunamadı, zaman aşımı, dosya...) birlikte anlaşılır mesaj taşıyan özel istisna sınıfı |
| `Form1` | Arayüz ve olay yönetimi |

## Ekran Görüntüleri

### 1. Ana Ekran
![Ana ekran](screenshots/01-ana-ekran.png)

### 2. Sohbet ve Bağlamın Korunması (bot önceki mesajı hatırlıyor)
![Sohbet](screenshots/02-sohbet.png)

### 3. Bot Rolünü Değiştirme (Sistem Talimatı)
![Rol](screenshots/03-rol.png)

### 4. Sohbetin Dosyaya Kaydedilmesi ve Açılması
![Kaydet](screenshots/04-kaydet-ac.png)

### 5. Geçmişi Temizleme
![Temizle](screenshots/05-temizle.png)

### 6. Ollama Çalışmıyorken Hata Mesajı
![Hata](screenshots/06-ollama-kapali.png)

## Bilinen Sınırlamalar / Geliştirme Notları
- Uygulamanın çalışması için bilgisayarda **Ollama'nın kurulu ve çalışır** olması ve en az bir modelin indirilmiş olması gerekir.
- Model ilk mesajda belleğe yüklendiği için **ilk cevap birkaç saniye ile yarım dakika arasında** gecikebilir; sonraki cevaplar çok daha hızlıdır. Hız bilgisayarın ekran kartına ve modelin boyutuna bağlıdır.
- Bağlam penceresinin taşmaması için modele son 20 mesaj gönderilir; çok uzun sohbetlerde en eski mesajlar unutulur.
- Arayüz düz metin gösterir; modelin Markdown işaretleri (`**`, `#`, kod bloğu işaretleri) temizlenir.
- Dil modelleri yanlış veya uydurma bilgi üretebilir; cevaplar kontrol edilmelidir. Uygulama yalnızca yasal ve eğitsel amaçla kullanılmalıdır.

## Öğrenci Bilgileri
- **Ad Soyad:** Nisanur Eltekin
- **Öğrenci No:** 250541100