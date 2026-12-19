using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Chatbot
{
    // Tek bir mesajı konuşma balonu olarak çizen özel kontrol (Control sınıfından kalıtım).
    // Kullanıcı mesajları sağda mavi, bot mesajları solda beyaz balonda gösterilir.
    public class ChatBubble : Control
    {
        private static readonly Color UserColor = Color.FromArgb(41, 128, 185);
        private static readonly Color BotColor = Color.White;
        private static readonly Color ErrorColor = Color.FromArgb(253, 237, 236);
        private static readonly Font HeaderFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        private static readonly Font TextFont = new Font("Segoe UI", 10.5f);

        private const int Pad = 12;
        private const int HeaderHeight = 18;
        private const int Radius = 14;

        private readonly ChatMessage? _message;
        private string _text;
        private Rectangle _bubble;
        private bool _updating;

        public bool IsError { get; }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsTyping { get; set; } // Bot cevabı yazılıyor: sona imleç eklenir

        public ChatMessage? Message => _message;

        public ChatBubble(ChatMessage message)
        {
            _message = message;
            _text = message.Content;
            Init();
        }

        // Hata mesajı balonu (geçmişe eklenmez)
        public ChatBubble(string errorText)
        {
            IsError = true;
            _text = errorText;
            Init();
        }

        private void Init()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Margin = new Padding(0, 4, 0, 4);
            Cursor = Cursors.Default;
        }

        // Bot cevabı geldikçe metni günceller ve yüksekliği yeniden hesaplar
        public void SetText(string text)
        {
            _text = text;
            UpdateLayout();
            Invalidate();
        }

        public string DisplayText => _text.Length == 0 && IsTyping ? "Yazıyor..." : _text + (IsTyping && _text.Length > 0 ? " ▌" : "");

        private bool IsUser => !IsError && _message != null && _message.IsUser;

        private string Header
        {
            get
            {
                if (IsError)
                {
                    return "Hata";
                }
                string time = _message!.Time.ToString("HH:mm");
                return IsUser ? $"Sen · {time}"
                    : $"Bot ({_message.Model}) · {time}" + (_message.Interrupted ? " · yarıda durduruldu" : "");
            }
        }

        // Kontrolün genişliğine göre balonun boyutunu ve kontrolün yüksekliğini hesaplar
        public void UpdateLayout()
        {
            int maxBubble = Math.Max(160, (int)(Width * 0.78));
            Size textSize = TextRenderer.MeasureText(DisplayText.Length == 0 ? " " : DisplayText, TextFont,
                new Size(maxBubble - Pad * 2, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            int headerWidth = TextRenderer.MeasureText(Header, HeaderFont).Width;
            int bubbleWidth = Math.Min(maxBubble, Math.Max(textSize.Width, headerWidth) + Pad * 2 + 4);
            int bubbleHeight = textSize.Height + HeaderHeight + Pad * 2 - 4;
            int x = IsUser ? Width - bubbleWidth - 6 : 6;
            _bubble = new Rectangle(x, 2, bubbleWidth, bubbleHeight);
            int newHeight = bubbleHeight + 6;
            if (Height != newHeight)
            {
                Height = newHeight;
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (_updating)
            {
                return;
            }
            _updating = true; // UpdateLayout yüksekliği değiştirince bu olay tekrar tetiklenir; döngüye girmesin
            UpdateLayout();
            _updating = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = IsError ? ErrorColor : IsUser ? UserColor : BotColor;
            Color textColor = IsUser ? Color.White : Color.FromArgb(33, 37, 41);
            Color headerColor = IsError ? Color.FromArgb(192, 57, 43) : IsUser ? Color.FromArgb(214, 234, 248) : Color.FromArgb(39, 174, 96);

            using (GraphicsPath path = RoundedRect(_bubble, Radius))
            {
                using SolidBrush brush = new SolidBrush(fill);
                g.FillPath(brush, path);
                if (!IsUser)
                {
                    using Pen border = new Pen(IsError ? Color.FromArgb(231, 76, 60) : Color.FromArgb(218, 223, 230));
                    g.DrawPath(border, path);
                }
            }

            Rectangle headerRect = new Rectangle(_bubble.X + Pad, _bubble.Y + Pad - 4, _bubble.Width - Pad * 2, HeaderHeight);
            TextRenderer.DrawText(g, Header, HeaderFont, headerRect, headerColor, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            Rectangle textRect = new Rectangle(_bubble.X + Pad, headerRect.Bottom, _bubble.Width - Pad * 2 + 4, _bubble.Bottom - headerRect.Bottom);
            TextRenderer.DrawText(g, DisplayText, TextFont, textRect, IsTyping && _text.Length == 0 ? Color.Gray : textColor,
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}