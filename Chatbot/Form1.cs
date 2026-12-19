using System.Diagnostics;

namespace Chatbot
{
    public partial class Form1 : Form
    {
        // ---------- Renkler ----------
        private static readonly Color HeaderColor = Color.FromArgb(32, 39, 51);
        private static readonly Color BlueColor = Color.FromArgb(41, 128, 185);
        private static readonly Color GreenColor = Color.FromArgb(39, 174, 96);
        private static readonly Color RedColor = Color.FromArgb(192, 57, 43);
        private static readonly Color PurpleColor = Color.FromArgb(142, 68, 173);
        private static readonly Color GrayColor = Color.FromArgb(127, 140, 141);
        private static readonly Color DisabledColor = Color.FromArgb(206, 212, 218);
        private static readonly Color PanelColor = Color.FromArgb(244, 246, 249);
        private static readonly Color ChatBackColor = Color.FromArgb(236, 240, 244);
        private static readonly Color TextGray = Color.FromArgb(100, 110, 125);

        // ---------- Servis ve dosyalar ----------
        private readonly ChatService _chat = new ChatService();
        private readonly string _dataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "YMH219-Chatbot");
        private string LastSessionPath => Path.Combine(_dataFolder, "son_sohbet.json");

        private CancellationTokenSource? _cts;  // Süren cevabı durdurmak için
        private bool _busy;
        private bool _connected;
        private bool _loadingRole;

        // ---------- Arayüz ----------
        private readonly Label lblState = new Label();
        private readonly ComboBox cmbModel = new ComboBox();
        private readonly Button btnRefresh = new Button();
        private readonly ComboBox cmbRole = new ComboBox();
        private readonly TextBox txtSystem = new TextBox();
        private readonly Button btnSave = new Button();
        private readonly Button btnOpen = new Button();
        private readonly Button btnExport = new Button();
        private readonly Button btnNewChat = new Button();

        private readonly FlowLayoutPanel flowChat = new FlowLayoutPanel();
        private readonly Label lblWelcome = new Label();

        private readonly TextBox txtInput = new TextBox();
        private readonly Button btnSend = new Button();
        private readonly Button btnStop = new Button();
        private readonly Label lblHint = new Label();
        private readonly Label lblContext = new Label();

        private readonly StatusStrip statusStrip = new StatusStrip();
        private readonly ToolStripStatusLabel lblStatus = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel lblServer = new ToolStripStatusLabel();

        public Form1()
        {
            InitializeComponent();
            BuildUi();
            WireEvents();
            cmbRole.SelectedIndex = 1; // Varsayılan rol: Ders Asistanı
            RestoreLastSession();
            UpdateUi();
        }

        // =====================================================================
        // ARAYÜZ
        // =====================================================================
        private void BuildUi()
        {
            Text = "Sohbet Botu (LLM) - YMH219";
            ClientSize = new Size(1080, 780);
            MinimumSize = new Size(860, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = PanelColor;

            // ---------- Başlık ----------
            Panel header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = HeaderColor };
            Label lblTitle = new Label
            {
                Text = "Sohbet Botu",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 17, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(18, 6)
            };
            Label lblSub = new Label
            {
                Text = "Ollama ile bilgisayarda çalışan büyük dil modeli (LLM) + HttpClient + async/await",
                ForeColor = Color.FromArgb(190, 200, 215),
                Font = new Font("Segoe UI", 9),
                AutoSize = true,
                Location = new Point(21, 40)
            };
            lblState.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            lblState.TextAlign = ContentAlignment.MiddleRight;
            lblState.Dock = DockStyle.Right;
            lblState.Width = 320;
            lblState.Padding = new Padding(0, 0, 18, 0);
            header.Controls.Add(lblState);
            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSub);

            // ---------- Ayarlar: model, rol, dosya işlemleri ----------
            Panel settings = new Panel { Dock = DockStyle.Top, Height = 122, Padding = new Padding(14, 10, 14, 6) };

            Label lblModel = new Label { Text = "Model:", AutoSize = true, Location = new Point(14, 18), ForeColor = TextGray };
            cmbModel.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbModel.Bounds = new Rectangle(66, 13, 190, 28);
            cmbModel.Font = new Font("Segoe UI", 10);
            btnRefresh.Text = "⟳";
            btnRefresh.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            btnRefresh.Bounds = new Rectangle(262, 12, 34, 30);
            btnRefresh.FlatStyle = FlatStyle.Flat;
            btnRefresh.FlatAppearance.BorderColor = Color.FromArgb(205, 211, 219);
            btnRefresh.BackColor = Color.White;
            btnRefresh.Cursor = Cursors.Hand;
            new ToolTip().SetToolTip(btnRefresh, "Yüklü modelleri ve Ollama bağlantısını yeniden kontrol et");

            Label lblRole = new Label { Text = "Bot rolü:", AutoSize = true, Location = new Point(314, 18), ForeColor = TextGray };
            cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRole.Bounds = new Rectangle(380, 13, 290, 28);
            cmbRole.Font = new Font("Segoe UI", 10);
            foreach (BotRole role in BotRole.Presets)
            {
                cmbRole.Items.Add(role);
            }

            FlowLayoutPanel fileButtons = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Size = new Size(380, 36),
                Location = new Point(settings.Width - 394, 10)
            };
            StyleButton(btnNewChat, "Yeni Sohbet", RedColor, 104, 32);
            StyleButton(btnExport, "Dışa Aktar", GrayColor, 92, 32);
            StyleButton(btnOpen, "Aç", PurpleColor, 60, 32);
            StyleButton(btnSave, "Kaydet", GreenColor, 80, 32);
            fileButtons.Controls.AddRange(new Control[] { btnNewChat, btnExport, btnOpen, btnSave });

            Label lblSystem = new Label { Text = "Sistem talimatı (botun nasıl davranacağı - düzenlenebilir):", AutoSize = true, Location = new Point(14, 52), ForeColor = TextGray };
            txtSystem.Multiline = true;
            txtSystem.ScrollBars = ScrollBars.Vertical;
            txtSystem.Bounds = new Rectangle(14, 72, settings.Width - 28, 42);
            txtSystem.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            txtSystem.Font = new Font("Segoe UI", 9.5f);
            txtSystem.MaxLength = 1500;

            settings.Controls.AddRange(new Control[] { lblModel, cmbModel, btnRefresh, lblRole, cmbRole, fileButtons, lblSystem, txtSystem });
            settings.Resize += (s, e) => fileButtons.Left = settings.ClientSize.Width - fileButtons.Width - 14;

            // ---------- Sohbet alanı ----------
            Panel chatHolder = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 4, 14, 4) };
            flowChat.Dock = DockStyle.Fill;
            flowChat.FlowDirection = FlowDirection.TopDown;
            flowChat.WrapContents = false;
            flowChat.AutoScroll = true;
            flowChat.BackColor = ChatBackColor;
            flowChat.Padding = new Padding(8, 8, 8, 8);
            chatHolder.Controls.Add(flowChat);

            lblWelcome.Text = "Merhaba! Ben bilgisayarında çalışan bir yapay zekâ sohbet botuyum.\n\n" +
                              "Aşağıdaki kutuya mesajını yazıp Enter'a bas. Önceki mesajlarını hatırlarım;\n" +
                              "yukarıdan rolümü (ör. Ders Asistanı) ve kullanılacak modeli değiştirebilirsin.";
            lblWelcome.TextAlign = ContentAlignment.MiddleCenter;
            lblWelcome.ForeColor = TextGray;
            lblWelcome.Font = new Font("Segoe UI", 11);
            lblWelcome.Height = 160;
            lblWelcome.Margin = new Padding(0, 60, 0, 0);

            // ---------- Mesaj yazma alanı ----------
            Panel inputPanel = new Panel { Dock = DockStyle.Bottom, Height = 118, Padding = new Padding(14, 6, 14, 6) };
            Panel inputBottom = new Panel { Dock = DockStyle.Bottom, Height = 24 };
            lblHint.Text = "Enter: gönder   ·   Shift+Enter: yeni satır   ·   /temizle: sohbet geçmişini siler";
            lblHint.ForeColor = TextGray;
            lblHint.AutoSize = true;
            lblHint.Location = new Point(0, 4);
            lblContext.ForeColor = TextGray;
            lblContext.Dock = DockStyle.Right;
            lblContext.Width = 420;
            lblContext.TextAlign = ContentAlignment.MiddleRight;
            inputBottom.Controls.Add(lblContext);
            inputBottom.Controls.Add(lblHint);

            TableLayoutPanel inputRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            txtInput.Dock = DockStyle.Fill;
            txtInput.Multiline = true;
            txtInput.ScrollBars = ScrollBars.Vertical;
            txtInput.Font = new Font("Segoe UI", 11);
            txtInput.PlaceholderText = "Mesajınızı yazın...";
            txtInput.MaxLength = ChatService.MaxMessageLength;
            txtInput.Margin = new Padding(0, 0, 8, 0);
            FlowLayoutPanel sendButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
            StyleButton(btnSend, "Gönder", BlueColor, 116, 38);
            StyleButton(btnStop, "Durdur", RedColor, 116, 38);
            btnSend.Margin = new Padding(0, 0, 0, 6);
            btnStop.Margin = new Padding(0);
            sendButtons.Controls.AddRange(new Control[] { btnSend, btnStop });
            inputRow.Controls.Add(txtInput, 0, 0);
            inputRow.Controls.Add(sendButtons, 1, 0);
            inputPanel.Controls.Add(inputRow);
            inputPanel.Controls.Add(inputBottom);

            // ---------- Durum çubuğu ----------
            lblStatus.Spring = true;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblServer.Text = "Servis: Ollama (" + _chat.BaseUrl + ")";
            lblServer.ForeColor = Color.DimGray;
            statusStrip.Items.AddRange(new ToolStripItem[] { lblStatus, lblServer });

            // Fill önce, kenara yaslananlar sonra eklenir
            Controls.Add(chatHolder);
            Controls.Add(inputPanel);
            Controls.Add(settings);
            Controls.Add(statusStrip);
            Controls.Add(header);
        }

        private static void StyleButton(Button button, string text, Color color, int width, int height)
        {
            button.Text = text;
            button.Tag = color; // Asıl renk saklanır; pasifken gri gösterilir
            button.BackColor = color;
            button.ForeColor = Color.White;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.Size = new Size(width, height);
            button.Margin = new Padding(6, 0, 0, 0);
        }

        // =====================================================================
        // OLAYLAR
        // =====================================================================
        private void WireEvents()
        {
            Shown += async (s, e) => await LoadModelsAsync(showErrorDialog: false);
            FormClosing += (s, e) => _cts?.Cancel();

            btnSend.Click += async (s, e) => await SendAsync();
            btnStop.Click += (s, e) => _cts?.Cancel();
            btnRefresh.Click += async (s, e) => await LoadModelsAsync(showErrorDialog: true);
            btnNewChat.Click += (s, e) => NewChat(askFirst: true);
            btnSave.Click += (s, e) => SaveChat();
            btnOpen.Click += (s, e) => OpenChat();
            btnExport.Click += (s, e) => ExportChat();

            txtInput.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true; // Enter gönderir, Shift+Enter yeni satır açar
                    await SendAsync();
                }
            };
            txtInput.TextChanged += (s, e) => UpdateUi();

            cmbModel.SelectedIndexChanged += (s, e) =>
            {
                _chat.Model = cmbModel.SelectedItem as string ?? "";
                if (_chat.Model.Length > 0)
                {
                    SetStatus("Model seçildi: " + _chat.Model);
                }
                UpdateUi();
            };
            cmbRole.SelectedIndexChanged += (s, e) =>
            {
                if (cmbRole.SelectedItem is BotRole role && role.Instruction.Length > 0)
                {
                    _loadingRole = true;
                    txtSystem.Text = role.Instruction;
                    _loadingRole = false;
                }
                _chat.SystemPrompt = txtSystem.Text;
                if (cmbRole.SelectedItem is BotRole selected)
                {
                    SetStatus($"Bot rolü: {selected.Name}" + (selected.Instruction.Length == 0 ? " - talimatı aşağıya yazın." : ""));
                    if (selected.Instruction.Length == 0)
                    {
                        txtSystem.Focus();
                    }
                }
            };
            txtSystem.TextChanged += (s, e) =>
            {
                _chat.SystemPrompt = txtSystem.Text;
                // Hazır talimat elle değiştirilirse rol "Özel" olur
                if (!_loadingRole && cmbRole.SelectedItem is BotRole role && role.Instruction.Length > 0 && txtSystem.Text != role.Instruction)
                {
                    _loadingRole = true;
                    cmbRole.SelectedItem = BotRole.Presets.Last();
                    _loadingRole = false;
                }
            };

            flowChat.Resize += (s, e) => ResizeBubbles();
        }

        // =====================================================================
        // OLLAMA BAĞLANTISI VE MODELLER
        // =====================================================================
        private async Task LoadModelsAsync(bool showErrorDialog)
        {
            SetStatus("Ollama'ya bağlanılıyor...");
            btnRefresh.Enabled = false;
            try
            {
                List<string> models = await _chat.GetModelsAsync();
                string? previous = cmbModel.SelectedItem as string;
                cmbModel.Items.Clear();
                foreach (string model in models)
                {
                    cmbModel.Items.Add(model);
                }

                _connected = true;
                if (models.Count == 0)
                {
                    SetStatus("Ollama çalışıyor ama yüklü model yok. Komut satırında örneğin: ollama pull gemma3");
                    if (showErrorDialog)
                    {
                        MessageBox.Show(this, "Ollama çalışıyor ancak bilgisayarda yüklü bir model yok.\n\n" +
                                              "Komut satırında bir model indirin, örneğin:\nollama pull gemma3\n\nSonra ⟳ düğmesine basın.",
                            "Model Yok", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                else
                {
                    cmbModel.SelectedItem = previous != null && models.Contains(previous) ? previous : models[0];
                    SetStatus($"Ollama'ya bağlanıldı. {models.Count} model bulundu.");
                }
            }
            catch (ChatException ex)
            {
                _connected = false;
                SetStatus("Ollama'ya bağlanılamadı. Ollama'yı açıp ⟳ düğmesine basın.");
                if (showErrorDialog)
                {
                    MessageBox.Show(this, ex.Message, ex.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    AddBubble(new ChatBubble(ex.Message.Split("\n\nAyrıntı")[0]));
                }
            }
            finally
            {
                btnRefresh.Enabled = true;
                UpdateUi();
            }
        }

        // =====================================================================
        // MESAJ GÖNDERME
        // =====================================================================
        private async Task SendAsync()
        {
            if (_busy)
            {
                return;
            }

            string text = txtInput.Text.Trim();
            if (text.Length == 0)
            {
                return;
            }
            if (text.Equals("/temizle", StringComparison.OrdinalIgnoreCase))
            {
                txtInput.Clear();
                NewChat(askFirst: false);
                return;
            }

            txtInput.Clear();
            ChatBubble userBubble = AddBubble(new ChatBubble(ChatMessage.FromUser(text)));
            ChatBubble typingBubble = AddBubble(new ChatBubble(ChatMessage.FromAssistant("", _chat.Model)) { IsTyping = true });

            _cts = new CancellationTokenSource();
            SetBusy(true);
            SetStatus($"{_chat.Model} cevap yazıyor...");
            Stopwatch watch = Stopwatch.StartNew();

            // Cevap geldikçe balon güncellenir (Progress, güncellemeyi arayüz iş parçacığında yapar)
            Progress<string> progress = new Progress<string>(partial =>
            {
                if (!typingBubble.IsDisposed)
                {
                    typingBubble.SetText(partial);
                    ScrollToBottom();
                }
            });

            try
            {
                ChatMessage reply = await _chat.SendAsync(text, progress, _cts.Token);
                RemoveBubble(typingBubble);
                AddBubble(new ChatBubble(reply));
                SetStatus(reply.Interrupted
                    ? "Cevap durduruldu; yazılan kısım sohbete eklendi."
                    : $"Cevap alındı ({watch.Elapsed.TotalSeconds:0.0} sn).");
                AutoSave();
            }
            catch (OperationCanceledException)
            {
                // Henüz cevap gelmeden durduruldu: mesaj geri kutuya alınır
                RemoveBubble(typingBubble);
                RemoveBubble(userBubble);
                txtInput.Text = text;
                SetStatus("Mesaj gönderimi durduruldu.");
            }
            catch (ChatException ex)
            {
                RemoveBubble(typingBubble);
                RemoveBubble(userBubble);
                txtInput.Text = text; // Tekrar denemek için mesaj kaybolmaz
                if (ex.Kind == ChatErrorKind.Connection)
                {
                    _connected = false;
                }
                AddBubble(new ChatBubble(ex.Message.Split("\n\nAyrıntı")[0]));
                SetStatus("Mesaj gönderilemedi: " + ex.Message.Split('\n')[0]);
                MessageBox.Show(this, ex.Message, ex.Title, MessageBoxButtons.OK,
                    ex.Kind == ChatErrorKind.Input ? MessageBoxIcon.Warning : MessageBoxIcon.Error);
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                SetBusy(false);
                txtInput.Focus();
            }
        }

        // =====================================================================
        // SOHBET GEÇMİŞİ: YENİ, KAYDET, AÇ, DIŞA AKTAR
        // =====================================================================
        private void NewChat(bool askFirst)
        {
            if (_chat.History.Count > 0 && askFirst)
            {
                DialogResult answer = MessageBox.Show(this,
                    "Mevcut sohbet silinip yeni sohbet başlatılsın mı?\n\nBot önceki mesajları artık hatırlamayacak.",
                    "Yeni Sohbet", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes)
                {
                    return;
                }
            }

            _chat.History.Clear();
            ShowHistory();
            AutoSave();
            SetStatus("Sohbet geçmişi temizlendi. Bot önceki konuşmayı artık hatırlamıyor.");
        }

        private void SaveChat()
        {
            using SaveFileDialog dialog = new SaveFileDialog
            {
                Title = "Sohbeti kaydet",
                Filter = "Sohbet dosyası (*.json)|*.json",
                FileName = $"sohbet_{DateTime.Now:yyyyMMdd_HHmm}.json"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                _chat.History.SaveToFile(dialog.FileName);
                SetStatus($"Sohbet kaydedildi ({_chat.History.Count} mesaj): {dialog.FileName}");
            }
            catch (ChatException ex)
            {
                MessageBox.Show(this, ex.Message, ex.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenChat()
        {
            using OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "Sohbet dosyası aç",
                Filter = "Sohbet dosyası (*.json)|*.json|Tüm dosyalar (*.*)|*.*"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                _chat.History.LoadFromFile(dialog.FileName);
                ShowHistory();
                AutoSave();
                SetStatus($"Sohbet yüklendi ({_chat.History.Count} mesaj). Bot bu konuşmanın bağlamıyla devam eder.");
            }
            catch (ChatException ex)
            {
                MessageBox.Show(this, ex.Message, ex.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportChat()
        {
            using SaveFileDialog dialog = new SaveFileDialog
            {
                Title = "Sohbeti metin olarak dışa aktar",
                Filter = "Metin dosyası (*.txt)|*.txt",
                FileName = $"sohbet_{DateTime.Now:yyyyMMdd_HHmm}.txt"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                _chat.History.ExportText(dialog.FileName);
                SetStatus("Sohbet dışa aktarıldı: " + dialog.FileName);
                if (MessageBox.Show(this, "Sohbet kaydedildi:\n" + dialog.FileName + "\n\nDosya şimdi açılsın mı?",
                        "Dışa Aktarıldı", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                }
            }
            catch (ChatException ex)
            {
                MessageBox.Show(this, ex.Message, ex.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                SetStatus("Dosya kaydedildi ancak açılamadı.");
            }
        }

        // Son sohbet her cevaptan sonra otomatik kaydedilir; uygulama açılınca geri yüklenir
        private void AutoSave()
        {
            try
            {
                _chat.History.SaveToFile(LastSessionPath);
            }
            catch (ChatException ex)
            {
                SetStatus(ex.Message.Split('\n')[0]);
            }
        }

        private void RestoreLastSession()
        {
            if (File.Exists(LastSessionPath))
            {
                try
                {
                    _chat.History.LoadFromFile(LastSessionPath);
                    SetStatus($"Önceki sohbet yüklendi ({_chat.History.Count} mesaj).");
                }
                catch (ChatException)
                {
                    SetStatus("Önceki sohbet dosyası okunamadı; yeni sohbetle başlandı.");
                }
            }
            ShowHistory();
        }

        // =====================================================================
        // BALONLAR
        // =====================================================================
        private void ShowHistory()
        {
            flowChat.SuspendLayout();
            foreach (Control control in flowChat.Controls.Cast<Control>().ToList())
            {
                flowChat.Controls.Remove(control);
                if (control != lblWelcome)
                {
                    control.Dispose();
                }
            }
            foreach (ChatMessage message in _chat.History.Messages)
            {
                ChatBubble bubble = CreateBubble(new ChatBubble(message));
                flowChat.Controls.Add(bubble);
            }
            UpdateWelcome();
            flowChat.ResumeLayout();
            ResizeBubbles();
            ScrollToBottom();
            UpdateUi();
        }

        private ChatBubble AddBubble(ChatBubble bubble)
        {
            CreateBubble(bubble);
            flowChat.Controls.Add(bubble);
            UpdateWelcome();
            ScrollToBottom();
            return bubble;
        }

        private ChatBubble CreateBubble(ChatBubble bubble)
        {
            bubble.Width = BubbleWidth();
            bubble.UpdateLayout();

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Mesajı kopyala", null, (s, e) =>
            {
                string text = bubble.Message?.Content ?? bubble.DisplayText;
                try
                {
                    Clipboard.SetText(text.Length > 0 ? text : " ");
                    SetStatus("Mesaj panoya kopyalandı.");
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    SetStatus("Pano şu anda kullanılamıyor.");
                }
            });
            bubble.ContextMenuStrip = menu;
            return bubble;
        }

        private void RemoveBubble(ChatBubble bubble)
        {
            if (flowChat.Controls.Contains(bubble))
            {
                flowChat.Controls.Remove(bubble);
                bubble.Dispose();
            }
            UpdateWelcome();
        }

        private void UpdateWelcome()
        {
            bool empty = !flowChat.Controls.OfType<ChatBubble>().Any();
            if (empty && !flowChat.Controls.Contains(lblWelcome))
            {
                lblWelcome.Width = BubbleWidth();
                flowChat.Controls.Add(lblWelcome);
            }
            else if (!empty && flowChat.Controls.Contains(lblWelcome))
            {
                flowChat.Controls.Remove(lblWelcome);
            }
        }

        private int BubbleWidth() => Math.Max(300, flowChat.ClientSize.Width - flowChat.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 2);

        private void ResizeBubbles()
        {
            int width = BubbleWidth();
            flowChat.SuspendLayout();
            foreach (Control control in flowChat.Controls)
            {
                control.Width = width;
            }
            flowChat.ResumeLayout();
        }

        private void ScrollToBottom()
        {
            if (flowChat.Controls.Count > 0)
            {
                flowChat.ScrollControlIntoView(flowChat.Controls[flowChat.Controls.Count - 1]);
                flowChat.VerticalScroll.Value = flowChat.VerticalScroll.Maximum;
                flowChat.PerformLayout();
            }
        }

        // =====================================================================
        // GÖRÜNÜM
        // =====================================================================
        private void SetBusy(bool busy)
        {
            _busy = busy;
            cmbModel.Enabled = !busy;
            btnRefresh.Enabled = !busy;
            UpdateUi();
        }

        private void UpdateUi()
        {
            bool hasModel = cmbModel.SelectedItem != null;
            bool hasMessages = _chat.History.Count > 0;

            SetButton(btnSend, !_busy && hasModel && txtInput.Text.Trim().Length > 0);
            SetButton(btnStop, _busy);
            SetButton(btnSave, !_busy && hasMessages);
            SetButton(btnExport, !_busy && hasMessages);
            SetButton(btnOpen, !_busy);
            SetButton(btnNewChat, !_busy && hasMessages);

            int contextCount = Math.Min(_chat.History.Count, ChatService.MaxContextMessages);
            lblContext.Text = hasMessages
                ? $"Bağlam: {_chat.History.Count} mesaj (modele son {contextCount} mesaj gönderilir)"
                : "Bağlam: boş (yeni sohbet)";

            if (_busy)
            {
                lblState.Text = "● BOT YAZIYOR...";
                lblState.ForeColor = Color.FromArgb(243, 156, 18);
            }
            else if (_connected && hasModel)
            {
                lblState.Text = "● OLLAMA BAĞLI";
                lblState.ForeColor = Color.FromArgb(46, 204, 113);
            }
            else if (_connected)
            {
                lblState.Text = "● MODEL YOK";
                lblState.ForeColor = Color.FromArgb(243, 156, 18);
            }
            else
            {
                lblState.Text = "● OLLAMA KAPALI";
                lblState.ForeColor = Color.FromArgb(231, 76, 60);
            }
        }

        private static void SetButton(Button button, bool enabled)
        {
            button.Enabled = enabled;
            button.BackColor = enabled && button.Tag is Color color ? color : DisabledColor;
        }

        private void SetStatus(string message) => lblStatus.Text = message;
    }
}