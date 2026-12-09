using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace WallpaperForge;

internal static class Theme
{
    public static readonly Color Bg = FromHex("#0A0D13");
    public static readonly Color Surface = FromHex("#121826");
    public static readonly Color Surface2 = FromHex("#161E2C");
    public static readonly Color SurfaceHi = FromHex("#1C2536");
    public static readonly Color Border = FromHex("#222C3E");
    public static readonly Color BorderHi = FromHex("#2F3C53");
    public static readonly Color Text = FromHex("#E9EFFA");
    public static readonly Color Muted = FromHex("#8391A7");
    public static readonly Color Faint = FromHex("#5C6A80");
    public static readonly Color Accent = FromHex("#3E7BFA");
    public static readonly Color AccentHi = FromHex("#6094FF");
    public static readonly Color AccentDim = FromHex("#1B2C50");
    public static readonly Color Good = FromHex("#2FD6A5");
    public static readonly Color GoodDim = FromHex("#10281F");
    public static readonly Color Warn = FromHex("#F5B544");
    public static readonly Color Bad = FromHex("#FF6B6B");
    public static readonly Color BadDim = FromHex("#2A1417");

    public const string FontFamily = "Microsoft YaHei UI";

    private static readonly Dictionary<(float, FontStyle), Font> FontCache = new();

    public static Font Font(float size, FontStyle style = FontStyle.Regular)
    {
        var key = (size, style);
        if (!FontCache.TryGetValue(key, out var font))
        {
            font = new Font(FontFamily, size, style, GraphicsUnit.Point);
            FontCache[key] = font;
        }
        return font;
    }

    public static Color FromHex(string hex) => ColorTranslator.FromHtml(hex);

    public static Color Blend(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t),
        (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t),
        (int)(a.B + (b.B - a.B) * t));

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, RectangleF r, float radius, Color color)
    {
        using var path = Round(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void StrokeRound(Graphics g, RectangleF r, float radius, Color color, float width = 1f)
    {
        using var path = Round(r, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }

    public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center)
    {
        using var brush = new SolidBrush(color);
        using var fmt = new StringFormat
        {
            Alignment = h,
            LineAlignment = v,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        g.DrawString(text, font, brush, rect, fmt);
    }

    public static void Quality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }
}

/// <summary>Rounded surface panel.</summary>
internal class Card : Panel
{
    public int Radius { get; set; } = 14;
    public Color Fill { get; set; } = Theme.Surface;
    public Color Stroke { get; set; } = Theme.Border;
    public int StrokeWidth { get; set; } = 1;

    public Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.FillRound(g, rect, Radius, Fill);
        if (StrokeWidth > 0) Theme.StrokeRound(g, rect, Radius, Stroke, StrokeWidth);
        base.OnPaint(e);
    }
}

/// <summary>Filled accent / ghost button.</summary>
internal class FlatButton : Control
{
    private bool _hover, _pressed;

    public bool Accent { get; set; }
    public bool Danger { get; set; }
    public int Radius { get; set; } = 10;
    public int IconPad { get; set; } = 0;
    public string? Icon { get; set; }

    public FlatButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = Theme.Font(9.5f, FontStyle.Bold);
        ForeColor = Theme.Text;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        RectangleF rect = new(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color fill, border, text;

        if (Accent)
        {
            fill = !Enabled ? Theme.Blend(Theme.Accent, Theme.Bg, 0.55)
                 : _pressed ? Theme.Blend(Theme.Accent, Color.Black, 0.18)
                 : _hover ? Theme.AccentHi : Theme.Accent;
            border = fill;
            text = !Enabled ? Theme.Blend(Color.White, Theme.Bg, 0.45) : Color.White;
        }
        else
        {
            fill = !Enabled ? Theme.Surface
                 : _pressed ? Theme.SurfaceHi
                 : _hover ? Theme.Blend(Theme.Surface, Theme.SurfaceHi, 0.8) : Theme.Surface;
            border = _hover && Enabled ? Theme.BorderHi : Theme.Border;
            text = !Enabled ? Theme.Faint : (Danger ? Theme.Bad : Theme.Text);
        }

        Theme.FillRound(g, rect, Radius, fill);
        Theme.StrokeRound(g, rect, Radius, border, 1f);

        if (!string.IsNullOrEmpty(Icon))
        {
            var iconRect = new RectangleF(12, (Height - 16) / 2f, 16, 16);
            using var brush = new SolidBrush(text);
            using var pen = new Pen(text, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            DrawGlyph(g, Icon!, iconRect, brush, pen);
        }

        var textRect = new RectangleF(IconPad, 0, Width - IconPad - 6, Height);
        Theme.DrawText(g, Text, Font, text, textRect, StringAlignment.Center, StringAlignment.Center);
        base.OnPaint(e);
    }

    internal static void DrawGlyph(Graphics g, string glyph, RectangleF r, Brush brush, Pen pen)
    {
        switch (glyph)
        {
            case "play":
                {
                    var pts = new[]
                    {
                        new PointF(r.X + r.Width * 0.3f, r.Y + r.Height * 0.18f),
                        new PointF(r.X + r.Width * 0.82f, r.Y + r.Height * 0.5f),
                        new PointF(r.X + r.Width * 0.3f, r.Y + r.Height * 0.82f)
                    };
                    g.FillPolygon(brush, pts);
                    break;
                }
            case "plus":
                g.DrawLine(pen, r.X + r.Width / 2, r.Y + 3, r.X + r.Width / 2, r.Bottom - 3);
                g.DrawLine(pen, r.X + 3, r.Y + r.Height / 2, r.Right - 3, r.Y + r.Height / 2);
                break;
            case "folder":
                {
                    using var path = new GraphicsPath();
                    path.AddLine(r.X + 1, r.Bottom - 2, r.X + 1, r.Y + 4);
                    path.AddLine(r.X + 1, r.Y + 4, r.X + r.Width * 0.42f, r.Y + 4);
                    path.AddLine(r.X + r.Width * 0.42f, r.Y + 4, r.X + r.Width * 0.52f, r.Y + 6.5f);
                    path.AddLine(r.X + r.Width * 0.52f, r.Y + 6.5f, r.Right - 2, r.Y + 6.5f);
                    path.AddLine(r.Right - 2, r.Y + 6.5f, r.Right - 2, r.Bottom - 2);
                    path.CloseFigure();
                    g.DrawPath(pen, path);
                    break;
                }
            case "trash":
                g.DrawLine(pen, r.X + 3, r.Y + 5, r.Right - 3, r.Y + 5);
                g.DrawLine(pen, r.X + r.Width * 0.38f, r.Y + 5, r.X + r.Width * 0.38f, r.Y + 2);
                g.DrawLine(pen, r.X + r.Width * 0.62f, r.Y + 5, r.X + r.Width * 0.62f, r.Y + 2);
                g.DrawLine(pen, r.X + r.Width * 0.62f, r.Y + 2, r.X + r.Width * 0.38f, r.Y + 2);
                g.DrawLine(pen, r.X + 4.5f, r.Y + 5, r.X + 5.5f, r.Bottom - 2);
                g.DrawLine(pen, r.Right - 4.5f, r.Y + 5, r.Right - 5.5f, r.Bottom - 2);
                g.DrawLine(pen, r.X + 5.5f, r.Bottom - 2, r.Right - 5.5f, r.Bottom - 2);
                break;
            case "close":
                g.DrawLine(pen, r.X + 4, r.Y + 4, r.Right - 4, r.Bottom - 4);
                g.DrawLine(pen, r.Right - 4, r.Y + 4, r.X + 4, r.Bottom - 4);
                break;
            case "arrow":
                g.DrawLine(pen, r.X + 2, r.Bottom - 4, r.Right - 2, r.Y + 4);
                g.DrawLine(pen, r.Right - 2, r.Y + 4, r.Right - 7, r.Y + 4);
                g.DrawLine(pen, r.Right - 2, r.Y + 4, r.Right - 2, r.Y + 9);
                break;
        }
    }
}

/// <summary>Segmented selector (MP4 / MP3 / GIF / PNG).</summary>
internal class Segmented : Control
{
    private int _selected;
    private int _hover = -1;
    private readonly List<string> _items = new();

    public event EventHandler? SelectedChanged;

    public Segmented()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Cursor = Cursors.Hand;
        Font = Theme.Font(9f, FontStyle.Bold);
        Height = 36;
    }

    public IReadOnlyList<string> Items => _items;

    public void SetItems(IEnumerable<string> items)
    {
        _items.Clear();
        _items.AddRange(items);
        _selected = Math.Min(_selected, Math.Max(0, _items.Count - 1));
        Invalidate();
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value < 0 || value >= _items.Count || value == _selected) return;
            _selected = value;
            Invalidate();
            SelectedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private Rectangle SlotRect(int index)
    {
        float w = (Width - 8f) / Math.Max(1, _items.Count);
        return new Rectangle((int)(4 + w * index), 4, (int)w, Height - 8);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hit = -1;
        for (int i = 0; i < _items.Count; i++)
            if (SlotRect(i).Contains(e.Location)) hit = i;
        if (hit != _hover) { _hover = hit; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (SlotRect(i).Contains(e.Location))
            {
                SelectedIndex = i;
                break;
            }
        }
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.FillRound(g, bounds, 11, Theme.Surface2);
        Theme.StrokeRound(g, bounds, 11, Theme.Border);

        for (int i = 0; i < _items.Count; i++)
        {
            var slot = SlotRect(i);
            bool active = i == _selected;
            if (active)
            {
                var pill = new RectangleF(slot.X + 1, slot.Y, slot.Width - 2, slot.Height);
                Theme.FillRound(g, pill, 8, Theme.Accent);
            }
            else if (i == _hover)
            {
                var pill = new RectangleF(slot.X + 1, slot.Y, slot.Width - 2, slot.Height);
                Theme.FillRound(g, pill, 8, Theme.SurfaceHi);
            }
            Theme.DrawText(g, _items[i], Font, active ? Color.White : Theme.Muted,
                slot, StringAlignment.Center, StringAlignment.Center);
        }
        base.OnPaint(e);
    }
}

/// <summary>Slim rounded progress bar with gradient fill.</summary>
internal class SlimProgress : Control
{
    private readonly System.Windows.Forms.Timer _ease = new() { Interval = 16 };
    private double _value;
    private double _display;

    public SlimProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Height = 14;
        _ease.Tick += (_, _) =>
        {
            double delta = _value - _display;
            if (Math.Abs(delta) < 0.0015)
            {
                _display = _value;
                _ease.Stop();
            }
            else
            {
                _display += delta * 0.28;
            }
            Invalidate();
        };
    }

    public double Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, 0, 1);
            if (!_ease.Enabled) _ease.Start();
            Invalidate();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _ease.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        float h = Height;
        var track = new RectangleF(0, 0, Width, h);
        Theme.FillRound(g, track, h / 2f, Theme.Surface2);
        Theme.StrokeRound(g, new RectangleF(0.5f, 0.5f, Width - 1, h - 1), h / 2f, Theme.Border);

        if (_display > 0.0005)
        {
            float w = (float)(Width * _display);
            if (w < h) w = h;
            var fill = new RectangleF(0, 0, Math.Min(w, Width), h);
            using var path = Theme.Round(fill, h / 2f);
            using var brush = new LinearGradientBrush(
                new RectangleF(0, 0, Math.Max(Width, 1), h), Theme.Accent, Theme.AccentHi, LinearGradientMode.Horizontal);
            g.FillPath(brush, path);

            // 顶部高光，让进度条看起来有厚度
            if (fill.Width > h)
            {
                using var gloss = new LinearGradientBrush(
                    new RectangleF(0, 0, Math.Max(Width, 1), h),
                    Color.FromArgb(56, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical);
                using var glossPath = Theme.Round(new RectangleF(fill.X + 1, fill.Y + 1, fill.Width - 2, h * 0.45f), h * 0.22f);
                g.FillPath(gloss, glossPath);
            }
        }
        base.OnPaint(e);
    }
}

/// <summary>Dashed drop target.</summary>
internal class DropZone : Control
{
    private bool _dragging;

    public event Action<string[]>? FilesDropped;
    public event EventHandler? BrowseRequested;

    public DropZone()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        AllowDrop = true;
        Cursor = Cursors.Hand;
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
        {
            e.Effect = DragDropEffects.Copy;
            _dragging = true;
            Invalidate();
        }
        base.OnDragEnter(e);
    }

    protected override void OnDragLeave(EventArgs e)
    {
        _dragging = false;
        Invalidate();
        base.OnDragLeave(e);
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        _dragging = false;
        Invalidate();
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
            FilesDropped?.Invoke(paths);
        base.OnDragDrop(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        BrowseRequested?.Invoke(this, EventArgs.Empty);
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        var rect = new RectangleF(1, 1, Width - 2, Height - 2);
        Theme.FillRound(g, rect, 16, _dragging ? Theme.Blend(Theme.AccentDim, Theme.Accent, 0.12) : Theme.Surface);

        using var pen = new Pen(_dragging ? Theme.Accent : Theme.BorderHi, 1.6f)
        {
            DashStyle = DashStyle.Dash,
            DashPattern = new[] { 5f, 4f }
        };
        using var path = Theme.Round(new RectangleF(2, 2, Width - 4, Height - 4), 15);
        g.DrawPath(pen, path);

        float cx = Width / 2f;
        var badge = new RectangleF(cx - 19, 18, 38, 38);
        Theme.FillRound(g, badge, 12, _dragging ? Theme.Accent : Theme.SurfaceHi);
        using (var brush = new SolidBrush(_dragging ? Color.White : Theme.Accent))
        using (var p2 = new Pen(_dragging ? Color.White : Theme.Accent, 2.1f)
               { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(p2, badge.X + 19, badge.Y + 11, badge.X + 19, badge.Y + 26);
            g.DrawLine(p2, badge.X + 19, badge.Y + 11, badge.X + 13, badge.Y + 17);
            g.DrawLine(p2, badge.X + 19, badge.Y + 11, badge.X + 25, badge.Y + 17);
            _ = brush;
        }

        Theme.DrawText(g, _dragging ? "松开即可加入队列" : "拖入壁纸包，或点击选择文件",
            Theme.Font(10.5f, FontStyle.Bold), Theme.Text,
            new RectangleF(0, 62, Width, 22), StringAlignment.Center);
        Theme.DrawText(g, "支持 .mpkg / .pkg · 可批量 · 支持嵌套包",
            Theme.Font(8.5f), Theme.Muted,
            new RectangleF(0, 86, Width, 20), StringAlignment.Center);

        base.OnPaint(e);
    }
}

/// <summary>Dark themed check box.</summary>
internal class DarkCheck : Control
{
    private bool _checked;
    private bool _hover;

    public event EventHandler? CheckedChanged;

    public DarkCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Cursor = Cursors.Hand;
        Font = Theme.Font(9f);
        Height = 24;
    }

    public bool Checked
    {
        get => _checked;
        set { if (_checked == value) return; _checked = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { Checked = !Checked; base.OnMouseClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        var box = new RectangleF(1, (Height - 18) / 2f, 18, 18);
        Theme.FillRound(g, box, 5, _checked ? Theme.Accent : (_hover ? Theme.SurfaceHi : Theme.Surface2));
        Theme.StrokeRound(g, box, 5, _checked ? Theme.Accent : Theme.BorderHi);

        if (_checked)
        {
            using var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, box.X + 5, box.Y + 9.5f, box.X + 8, box.Y + 12.5f);
            g.DrawLine(pen, box.X + 8, box.Y + 12.5f, box.X + 13, box.Y + 6);
        }

        Theme.DrawText(g, Text, Font, _checked ? Theme.Text : Theme.Muted,
            new RectangleF(26, 0, Width - 26, Height), StringAlignment.Near);
        base.OnPaint(e);
    }
}

/// <summary>Combo box that paints itself and its dropdown in dark colours.</summary>
internal class DarkCombo : ComboBox
{
    public DarkCombo()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        BackColor = Theme.Surface2;
        ForeColor = Theme.Text;
        Font = Theme.Font(9f);
        ItemHeight = 26;
        Height = 34;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(selected ? Theme.Accent : Theme.Surface2))
            g.FillRectangle(bg, e.Bounds);

        if (e.Index >= 0 && e.Index < Items.Count)
        {
            string text = GetItemText(Items[e.Index]) ?? "";
            Theme.DrawText(g, text, Font, selected ? Color.White : Theme.Text,
                new RectangleF(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height), StringAlignment.Near);
        }
    }
}

/// <summary>Dark themed drop-down that replaces the native ComboBox (whose button cannot be recoloured).</summary>
internal class DarkSelect : Control
{
    private readonly List<string> _items = new();
    private int _index;
    private bool _hover;
    private bool _open;

    public event EventHandler? SelectedChanged;

    public DarkSelect()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface2;
        ForeColor = Theme.Text;
        Font = Theme.Font(9f);
        Height = 32;
        Cursor = Cursors.Hand;
    }

    public void SetItems(IEnumerable<string> items)
    {
        _items.Clear();
        _items.AddRange(items);
        if (_index < 0 || _index >= _items.Count) _index = _items.Count > 0 ? 0 : -1;
        Invalidate();
    }

    public int ItemCount => _items.Count;

    public string SelectedText => _index >= 0 && _index < _items.Count ? _items[_index] : "";

    public int SelectedIndex
    {
        get => _index;
        set
        {
            if (_index == value) return;
            _index = value;
            Invalidate();
            SelectedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_items.Count == 0) return;
        ShowMenu();
    }

    private void ShowMenu()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = false,
            Font = Font,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Padding = new Padding(4, 5, 4, 5)
        };

        for (int i = 0; i < _items.Count; i++)
        {
            int captured = i;
            var item = new ToolStripMenuItem(_items[i])
            {
                ForeColor = Theme.Text,
                Font = Font,
                Padding = new Padding(8, 4, 10, 5),
                AutoSize = false,
                Height = 30,
                Width = Math.Max(Width - 12, 120)
            };
            item.Click += (_, _) => SelectedIndex = captured;
            menu.Items.Add(item);
        }

        _open = true;
        Invalidate();
        menu.Closed += (_, _) => { _open = false; Invalidate(); };
        menu.Show(this, new Point(0, Height + 4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.FillRound(g, rect, 9, _hover || _open ? Theme.SurfaceHi : Theme.Surface2);
        using (var pen = new Pen(_open ? Theme.Accent : Theme.BorderHi, 1f))
            g.DrawPath(pen, Theme.Round(rect, 9));

        Theme.DrawText(g, SelectedText, Font, Theme.Text,
            new RectangleF(12, 0, Width - 38, Height), StringAlignment.Near);

        float cx = Width - 17, cy = Height / 2f;
        using var arrow = new Pen(_hover || _open ? Theme.Text : Theme.Muted, 1.7f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(arrow, cx - 4, cy - 2, cx, cy + 2.5f);
        g.DrawLine(arrow, cx, cy + 2.5f, cx + 4, cy - 2);

        base.OnPaint(e);
    }
}

internal sealed class DarkMenuColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Theme.Surface;
    public override Color ImageMarginGradientBegin => Theme.Surface;
    public override Color ImageMarginGradientMiddle => Theme.Surface;
    public override Color ImageMarginGradientEnd => Theme.Surface;
    public override Color MenuBorder => Theme.BorderHi;
    public override Color MenuItemBorder => Theme.Accent;
    public override Color MenuItemSelected => Theme.Accent;
    public override Color MenuItemSelectedGradientBegin => Theme.Accent;
    public override Color MenuItemSelectedGradientEnd => Theme.Accent;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Theme.Border;
}

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkMenuColorTable()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Selected ? Color.White : Theme.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(Theme.Surface);
        e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.ToolStrip.Size));
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Theme.BorderHi);
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }
}
