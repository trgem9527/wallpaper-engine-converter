using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace WallpaperForge;

internal sealed class AppSettings
{
    public string OutputDir { get; set; } = "";
    public string Format { get; set; } = "MP4";
    public int ShortSide { get; set; }
    public int Crf { get; set; } = 20;
    public int AudioBitrate { get; set; } = 192;
    public bool Mute { get; set; }
    public bool AlsoMp3 { get; set; } = true;
    public int GifFps { get; set; } = 15;
    public int GifWidth { get; set; } = 480;
    public bool GifUsePreview { get; set; } = true;
    public int Perf { get; set; } = 1;      // 0=画质 1=平衡 2=省电
    public bool HwDecode { get; set; } = true;

    private static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WallpaperForge");

    private static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (loaded is not null) return loaded;
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

internal sealed class LogoBox : Control
{
    public LogoBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Theme.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        var rect = new RectangleF(0, 0, Width, Height);
        using var path = Theme.Round(rect, Width / 3.2f);
        using var brush = new LinearGradientBrush(rect, Theme.Accent, Theme.FromHex("#22D3EE"), 55f);
        g.FillPath(brush, path);

        using var shine = new LinearGradientBrush(rect, Color.FromArgb(60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
        g.FillPath(shine, path);

        var tri = new[]
        {
            new PointF(Width * 0.36f, Height * 0.27f),
            new PointF(Width * 0.75f, Height * 0.5f),
            new PointF(Width * 0.36f, Height * 0.73f)
        };
        using var white = new SolidBrush(Color.White);
        g.FillPolygon(white, tri);
    }
}

internal sealed class Chip : Control
{
    private bool _hover;
    public Color Dot { get; set; } = Theme.Good;
    public Color TextColor { get; set; } = Theme.Good;

    public Chip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Font = Theme.Font(8.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.FillRound(g, rect, Height / 2f, _hover ? Theme.SurfaceHi : Theme.Surface);
        Theme.StrokeRound(g, rect, Height / 2f, Theme.Border);

        using (var dot = new SolidBrush(Dot))
            g.FillEllipse(dot, 12, Height / 2f - 3, 6, 6);

        Theme.DrawText(g, Text, Font, TextColor,
            new RectangleF(24, 0, Width - 32, Height), StringAlignment.Near);
        base.OnPaint(e);
    }
}

internal sealed class MainForm : Form
{
    private const int Pad = 24;
    private const int FooterHeight = 124;

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly List<WallpaperPackage> _items = new();
    private readonly ConvertOptions _options = new();

    private CancellationTokenSource? _cts;
    private bool _busy;

    private const string NoResize = "原始分辨率";
    private static readonly (string Text, int Value)[] Resolutions =
    {
        (NoResize, 0), ("2160p (4K)", 2160), ("1440p", 1440), ("1080p", 1080), ("720p", 720), ("480p", 480)
    };
    private static readonly (string Text, int Value)[] Qualities =
    {
        ("高画质 · CRF 18", 18), ("标准 · CRF 21", 21), ("小体积 · CRF 25", 25)
    };
    private static readonly (string Text, int Value)[] Bitrates =
    {
        ("320 kbps", 320), ("256 kbps", 256), ("192 kbps", 192), ("128 kbps", 128)
    };
    private static readonly (string Text, int Value)[] GifFpsOptions =
    {
        ("12 fps", 12), ("15 fps", 15), ("20 fps", 20), ("24 fps", 24)
    };
    private static readonly (string Text, int Value)[] GifWidthOptions =
    {
        ("360 px", 360), ("480 px", 480), ("640 px", 640), ("800 px", 800)
    };

    private readonly LogoBox _logo = new();
    private readonly Label _lblTitle = new();
    private readonly Label _lblSubtitle = new();
    private readonly Chip _chip = new();

    private readonly DropZone _drop = new();
    private readonly Label _lblQueue = new();
    private readonly FlatButton _btnAdd = new();
    private readonly FlatButton _btnRemove = new();
    private readonly FlatButton _btnClear = new();
    private readonly Card _listCard = new();
    private readonly ListView _list = new();
    private readonly Label _lblEmpty = new();

    private readonly Card _previewCard = new();
    private readonly PictureBox _preview = new();
    private readonly Label _lblPreviewTitle = new();
    private readonly Label _lblPreviewMeta = new();
    private readonly Label _lblPreviewInfo = new();
    private readonly Label _lblPreviewHint = new();

    private readonly Card _settingsCard = new();
    private readonly Panel _settingsScroll = new();
    private readonly Label _lblSettings = new();
    private readonly Label _lblFormat = new();
    private readonly Segmented _segFormat = new();
    private readonly Label _lblRes = new();
    private readonly DarkSelect _cmbRes = new();
    private readonly Label _lblQuality = new();
    private readonly DarkSelect _cmbQuality = new();
    private readonly Segmented _segPerf = new();
    private readonly Label _lblPerf = new();
    private readonly Label _lblAudio = new();
    private readonly DarkSelect _cmbAudio = new();
    private readonly DarkCheck _chkMute = new();
    private readonly DarkCheck _chkAlsoMp3 = new();
    private readonly Label _lblGifFps = new();
    private readonly DarkSelect _cmbGifFps = new();
    private readonly Label _lblGifWidth = new();
    private readonly DarkSelect _cmbGifWidth = new();
    private readonly DarkCheck _chkGifPreview = new();

    private readonly Card _footerCard = new();
    private readonly Label _lblOut = new();
    private readonly TextBox _txtOut = new();
    private readonly FlatButton _btnBrowse = new();
    private readonly FlatButton _btnOpen = new();
    private readonly SlimProgress _progress = new();
    private readonly Label _lblPercent = new();
    private readonly Label _lblStatus = new();
    private readonly FlatButton _btnStart = new();

    public MainForm(string[]? initialFiles = null)
    {
        BuildUi();
        ApplySettings();
        LayoutAll();
        RefreshFfmpegState();
        UpdateQueueUi();

        if (initialFiles is { Length: > 0 })
        {
            Shown += async (_, _) => await AddFilesAsync(initialFiles, replace: false);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int on = 1;
            DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
            TaskbarProgress.Bind(Handle);
            int corner = 2;
            DwmSetWindowAttribute(Handle, 33, ref corner, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE
        }
        catch { }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private void BuildUi()
    {
        SuspendLayout();
        Text = "壁纸转换器 · Wallpaper Forge";
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Font(9f);
        ClientSize = new Size(1200, 862);
        MinimumSize = new Size(1080, 780);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        AllowDrop = true;

        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        _lblTitle.Text = "壁纸转换器";
        _lblTitle.Font = Theme.Font(17f, FontStyle.Bold);
        _lblTitle.ForeColor = Theme.Text;
        _lblTitle.BackColor = Color.Transparent;
        _lblTitle.AutoSize = false;

        _lblSubtitle.Text = "Wallpaper Engine 壁纸包  →  MP4 视频 · MP3 音频 · GIF 动图";
        _lblSubtitle.Font = Theme.Font(8.75f);
        _lblSubtitle.ForeColor = Theme.Muted;
        _lblSubtitle.BackColor = Color.Transparent;
        _lblSubtitle.AutoSize = false;

        _chip.Text = "检测中";
        _chip.Click += (_, _) => ShowFfmpegInfo();

        _drop.FilesDropped += paths => _ = AddFilesAsync(paths, replace: false);
        _drop.BrowseRequested += (_, _) => BrowseFiles();

        _lblQueue.Text = "转换队列";
        _lblQueue.Font = Theme.Font(9.5f, FontStyle.Bold);
        _lblQueue.ForeColor = Theme.Text;
        _lblQueue.BackColor = Color.Transparent;
        _lblQueue.AutoSize = false;

        _btnAdd.Text = "添加";
        _btnAdd.Icon = "plus";
        _btnAdd.IconPad = 30;
        _btnAdd.Font = Theme.Font(8.75f, FontStyle.Bold);
        _btnAdd.Click += (_, _) => BrowseFiles();

        _btnRemove.Text = "移除";
        _btnRemove.Icon = "trash";
        _btnRemove.IconPad = 30;
        _btnRemove.Font = Theme.Font(8.75f, FontStyle.Bold);
        _btnRemove.Click += (_, _) => RemoveSelected();

        _btnClear.Text = "清空";
        _btnClear.Font = Theme.Font(8.75f, FontStyle.Bold);
        _btnClear.Click += (_, _) => ClearAll();

        _listCard.Padding = new Padding(10);
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.MultiSelect = true;
        _list.HideSelection = false;
        _list.OwnerDraw = true;
        _list.BorderStyle = BorderStyle.None;
        _list.BackColor = Theme.Surface;
        _list.ForeColor = Theme.Text;
        _list.Font = Theme.Font(9f);
        _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _list.AllowDrop = true;
        _list.Columns.Add("文件", 300);
        _list.Columns.Add("类型", 84);
        _list.Columns.Add("分辨率", 120);
        _list.Columns.Add("时长", 72);
        _list.Columns.Add("大小", 82);
        _list.Columns.Add("状态", 128);
        _list.DrawColumnHeader += DrawListHeader;
        _list.DrawItem += DrawListItem;
        _list.DrawSubItem += DrawListSubItem;
        _list.SelectedIndexChanged += (_, _) => OnSelectionChanged();
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };
        _list.DragEnter += ListDragEnter;
        _list.DragDrop += ListDragDrop;
        _list.AllowDrop = true;

        _lblEmpty.Text = "还没有加入文件";
        _lblEmpty.Font = Theme.Font(9f);
        _lblEmpty.ForeColor = Theme.Faint;
        _lblEmpty.BackColor = Theme.Surface;
        _lblEmpty.TextAlign = ContentAlignment.MiddleCenter;

        _listCard.Controls.AddRange(new Control[] { _list, _lblEmpty });

        _previewCard.Padding = new Padding(14);
        _preview.BackColor = Theme.Surface2;
        _preview.SizeMode = PictureBoxSizeMode.Zoom;
        _preview.Visible = false;

        _lblPreviewTitle.Font = Theme.Font(10.5f, FontStyle.Bold);
        _lblPreviewTitle.ForeColor = Theme.Text;
        _lblPreviewTitle.BackColor = Color.Transparent;
        _lblPreviewTitle.AutoSize = false;

        _lblPreviewMeta.Font = Theme.Font(8.5f);
        _lblPreviewMeta.ForeColor = Theme.Muted;
        _lblPreviewMeta.BackColor = Color.Transparent;
        _lblPreviewMeta.AutoSize = false;

        _lblPreviewInfo.Font = Theme.Font(8.25f);
        _lblPreviewInfo.ForeColor = Theme.Faint;
        _lblPreviewInfo.BackColor = Color.Transparent;
        _lblPreviewInfo.AutoSize = false;

        _lblPreviewHint.Text = "选择左侧文件查看详情";
        _lblPreviewHint.Font = Theme.Font(8.5f);
        _lblPreviewHint.ForeColor = Theme.Faint;
        _lblPreviewHint.BackColor = Theme.Surface2;
        _lblPreviewHint.TextAlign = ContentAlignment.MiddleCenter;

        _previewCard.Controls.AddRange(new Control[]
        {
            _preview, _lblPreviewHint, _lblPreviewTitle, _lblPreviewMeta, _lblPreviewInfo
        });

        _lblSettings.Text = "输出设置";
        _lblSettings.Font = Theme.Font(9.5f, FontStyle.Bold);
        _lblSettings.ForeColor = Theme.Text;
        _lblSettings.BackColor = Color.Transparent;
        _lblSettings.AutoSize = false;

        _settingsScroll.AutoScroll = true;
        _settingsScroll.BackColor = Theme.Surface;
        _settingsScroll.BorderStyle = BorderStyle.None;

        _lblFormat.Text = "输出格式";
        StyleCaption(_lblFormat);

        _segFormat.SetItems(new[] { "MP4 视频", "MP3 音频", "GIF 动图", "封面 PNG" });
        _segFormat.SelectedChanged += (_, _) => { SyncOptionsFromUi(); RefreshFormatRows(); };

        _lblRes.Text = "分辨率";
        StyleCaption(_lblRes);
        FillCombo(_cmbRes, Resolutions);

        _lblQuality.Text = "视频画质";
        StyleCaption(_lblQuality);
        FillCombo(_cmbQuality, Qualities);

        _lblPerf.Text = "性能";
        StyleCaption(_lblPerf);
        _segPerf.SetItems(new[] { "画质", "平衡", "省电" });
        _segPerf.SelectedChanged += (_, _) => SyncOptionsFromUi();

        _lblAudio.Text = "音频码率";
        StyleCaption(_lblAudio);
        FillCombo(_cmbAudio, Bitrates);

        _chkMute.Text = "导出无声视频";
        _chkMute.CheckedChanged += (_, _) => SyncOptionsFromUi();

        _chkAlsoMp3.Text = "同时导出 MP3 音频";
        _chkAlsoMp3.CheckedChanged += (_, _) => SyncOptionsFromUi();

        _lblGifFps.Text = "动图帧率";
        StyleCaption(_lblGifFps);
        FillCombo(_cmbGifFps, GifFpsOptions);

        _lblGifWidth.Text = "动图宽度";
        StyleCaption(_lblGifWidth);
        FillCombo(_cmbGifWidth, GifWidthOptions);

        _chkGifPreview.Text = "优先使用壁纸包内预览图";
        _chkGifPreview.CheckedChanged += (_, _) => SyncOptionsFromUi();

        _settingsScroll.Controls.AddRange(new Control[]
        {
            _lblFormat, _segFormat, _lblRes, _cmbRes, _lblQuality, _cmbQuality,
            _lblPerf, _segPerf,
            _lblAudio, _cmbAudio, _chkMute, _chkAlsoMp3,
            _lblGifFps, _cmbGifFps, _lblGifWidth, _cmbGifWidth, _chkGifPreview
        });
        _settingsCard.Controls.AddRange(new Control[] { _lblSettings, _settingsScroll });

        _lblOut.Text = "输出到";
        _lblOut.Font = Theme.Font(9f);
        _lblOut.ForeColor = Theme.Muted;
        _lblOut.BackColor = Color.Transparent;
        _lblOut.AutoSize = false;

        _txtOut.BorderStyle = BorderStyle.None;
        _txtOut.BackColor = Theme.Surface2;
        _txtOut.ForeColor = Theme.Text;
        _txtOut.Font = Theme.Font(9f);
        _txtOut.TextChanged += (_, _) => _options.OutputDir = _txtOut.Text.Trim();

        _btnBrowse.Text = "浏览";
        _btnBrowse.Icon = "folder";
        _btnBrowse.IconPad = 28;
        _btnBrowse.Font = Theme.Font(8.75f, FontStyle.Bold);
        _btnBrowse.Click += (_, _) => BrowseOutputDir();

        _btnOpen.Text = "打开目录";
        _btnOpen.Font = Theme.Font(8.75f);
        _btnOpen.Click += (_, _) => OpenOutputDir();

        _lblPercent.Text = "";
        _lblPercent.Font = Theme.Font(12.5f, FontStyle.Bold);
        _lblPercent.ForeColor = Theme.AccentHi;
        _lblPercent.BackColor = Color.Transparent;
        _lblPercent.AutoSize = false;
        _lblPercent.TextAlign = ContentAlignment.MiddleRight;

        _lblStatus.Text = "准备就绪";
        _lblStatus.Font = Theme.Font(8.5f);
        _lblStatus.ForeColor = Theme.Muted;
        _lblStatus.BackColor = Color.Transparent;
        _lblStatus.AutoSize = false;

        _btnStart.Text = "开始转换";
        _btnStart.Accent = true;
        _btnStart.Font = Theme.Font(10f, FontStyle.Bold);
        _btnStart.Radius = 12;
        _btnStart.Click += (_, _) => onStartClicked();

        _footerCard.Controls.AddRange(new Control[]
        {
            _lblOut, _txtOut, _btnBrowse, _btnOpen, _progress, _lblPercent, _lblStatus, _btnStart
        });

        Controls.AddRange(new Control[]
        {
            _logo, _lblTitle, _lblSubtitle, _chip,
            _drop, _lblQueue, _btnAdd, _btnRemove, _btnClear, _listCard,
            _previewCard, _settingsCard, _footerCard
        });

        DragEnter += ListDragEnter;
        DragDrop += ListDragDrop;
        Resize += (_, _) => LayoutAll();
        FormClosing += (_, _) => { _cts?.Cancel(); SaveSettings(); DisposeItems(); };

        ResumeLayout();
    }

    private static void StyleCaption(Label label)
    {
        label.Font = Theme.Font(8.25f, FontStyle.Bold);
        label.ForeColor = Theme.Muted;
        label.BackColor = Color.Transparent;
        label.AutoSize = false;
    }

    private static void FillCombo(DarkSelect combo, (string Text, int Value)[] items)
    {
        combo.SetItems(items.Select(i => i.Text));
        combo.SelectedIndex = 0;
    }

    private void onStartClicked()
    {
        if (_busy) { _cts?.Cancel(); return; }
        _ = StartConversionAsync();
    }

    // ---------------------------------------------------------------- layout

    private void LayoutAll()
    {
        if (ClientSize.Width < 600) return;
        SuspendLayout();

        int w = ClientSize.Width;
        int h = ClientSize.Height;

        _logo.SetBounds(Pad, 22, 42, 42);
        _lblTitle.SetBounds(Pad + 56, 22, 360, 26);
        _lblSubtitle.SetBounds(Pad + 57, 48, 520, 20);
        _chip.SetBounds(w - Pad - 168, 28, 168, 30);

        int footerY = h - Pad - FooterHeight;
        _footerCard.SetBounds(Pad, footerY, w - Pad * 2, FooterHeight);

        int bodyTop = 92;
        int bodyBottom = footerY - 14;
        int rightW = 362;
        int rightX = w - Pad - rightW;
        int leftW = rightX - 12 - Pad;

        int previewH = Math.Clamp((bodyBottom - bodyTop) / 2 - 34, 200, 268);
        _previewCard.SetBounds(rightX, bodyTop, rightW, previewH);
        _settingsCard.SetBounds(rightX, bodyTop + previewH + 10, rightW, bodyBottom - bodyTop - previewH - 10);

        LayoutPreview();
        LayoutSettings();

        _drop.SetBounds(Pad, bodyTop, leftW, 112);
        int toolbarY = bodyTop + 112 + 14;
        _lblQueue.SetBounds(Pad + 2, toolbarY, 150, 28);
        int bx = Pad + leftW;
        _btnClear.SetBounds(bx - 76, toolbarY, 76, 30);
        _btnRemove.SetBounds(bx - 76 - 8 - 84, toolbarY, 84, 30);
        _btnAdd.SetBounds(bx - 76 - 8 - 84 - 8 - 84, toolbarY, 84, 30);

        int listY = toolbarY + 38;
        _listCard.SetBounds(Pad, listY, leftW, bodyBottom - listY);
        _list.SetBounds(12, 12, _listCard.Width - 24, _listCard.Height - 24);
        _lblEmpty.SetBounds(_list.Left, _list.Top + 40, _list.Width, 24);
        LayoutColumns();

        LayoutFooter();

        _lblEmpty.Visible = _items.Count == 0;
        ResumeLayout();
    }

    private void LayoutColumns()
    {
        int width = _list.ClientSize.Width;
        double[] ratios = { 0.36, 0.10, 0.145, 0.09, 0.105, 0.20 };
        int used = 0;
        for (int i = 0; i < _list.Columns.Count && i < ratios.Length; i++)
        {
            bool last = i == Math.Min(_list.Columns.Count, ratios.Length) - 1;
            int columnWidth = last ? width - used : Math.Max(46, (int)(width * ratios[i]));
            _list.Columns[i].Width = Math.Max(46, columnWidth);
            used += _list.Columns[i].Width;
        }
    }

    private void LayoutPreview()
    {
        int w = _previewCard.Width - 28;
        int imageH = _previewCard.Height - 28 - 88;
        _preview.SetBounds(14, 14, w, imageH);
        _lblPreviewHint.SetBounds(14, 14, w, imageH);
        _lblPreviewTitle.SetBounds(16, 14 + imageH + 10, w - 4, 24);
        _lblPreviewMeta.SetBounds(16, 14 + imageH + 34, w - 4, 20);
        _lblPreviewInfo.SetBounds(16, 14 + imageH + 56, w - 4, 20);
    }

    private void LayoutFooter()
    {
        int w = _footerCard.Width;
        int startW = 168;
        _btnStart.SetBounds(w - 20 - startW, 20, startW, 50);

        _lblOut.SetBounds(20, 24, 52, 24);
        int fieldX = 20 + 54;
        int fieldW = w - fieldX - 20 - 82 - 8 - 94 - 10 - startW - 12;
        _txtOut.SetBounds(fieldX + 10, 26, Math.Max(120, fieldW - 10), 26);
        _btnBrowse.SetBounds(fieldX + fieldW + 6, 22, 82, 32);
        _btnOpen.SetBounds(fieldX + fieldW + 6 + 82 + 8, 22, 94, 32);

        int infoW = w - 20 - startW - 12 - 22;
        int percentW = 96;
        _lblStatus.SetBounds(22, 76, infoW - percentW - 10, 18);
        _lblPercent.SetBounds(22 + infoW - percentW, 70, percentW, 26);
        _progress.SetBounds(22, 100, infoW, 14);
    }

    private void LayoutSettings()
    {
        _lblSettings.SetBounds(16, 12, _settingsCard.Width - 32, 22);
        _settingsScroll.SetBounds(1, 36, _settingsCard.Width - 2, _settingsCard.Height - 38);

        int x = 15;
        int w = Math.Max(140, _settingsScroll.ClientSize.Width - 30);
        int y = 2;

        void Row(Label caption, Control control, int controlH = 28)
        {
            caption.SetBounds(x, y, w, 17);
            y += 18;
            control.SetBounds(x, y, w, controlH);
            y += controlH + 4;
        }

        Row(_lblFormat, _segFormat, 32);

        bool mp4 = _segFormat.SelectedIndex == 0;
        bool mp3 = _segFormat.SelectedIndex == 1;
        bool gif = _segFormat.SelectedIndex == 2;

        if (mp4)
        {
            Row(_lblRes, _cmbRes);
            Row(_lblQuality, _cmbQuality);
            Row(_lblPerf, _segPerf, 28);
            Row(_lblAudio, _cmbAudio);
        }
        else if (mp3)
        {
            Row(_lblAudio, _cmbAudio);
        }
        else if (gif)
        {
            Row(_lblGifFps, _cmbGifFps);
            Row(_lblGifWidth, _cmbGifWidth);
        }

        if (mp4)
        {
            int half = (w - 12) / 2;
            _chkMute.SetBounds(x, y, half, 22);
            _chkAlsoMp3.SetBounds(x + half + 12, y, w - half - 12, 22);
            y += 24;
        }
        if (gif)
        {
            _chkGifPreview.SetBounds(x, y, w, 24);
            y += 26;
        }

        _settingsScroll.AutoScrollMinSize = new Size(0, y + 4);
    }

    private void RefreshFormatRows()
    {
        int index = _segFormat.SelectedIndex;
        bool mp4 = index == 0, mp3 = index == 1, gif = index == 2;

        _lblRes.Visible = _cmbRes.Visible = mp4;
        _lblQuality.Visible = _cmbQuality.Visible = mp4;
        _lblPerf.Visible = _segPerf.Visible = mp4;
        _lblAudio.Visible = _cmbAudio.Visible = mp4 || mp3;
        _chkMute.Visible = _chkAlsoMp3.Visible = mp4;
        _lblGifFps.Visible = _cmbGifFps.Visible = gif;
        _lblGifWidth.Visible = _cmbGifWidth.Visible = gif;
        _chkGifPreview.Visible = gif;

        LayoutSettings();
    }

    // ---------------------------------------------------------------- state

    private void ApplySettings()
    {
        if (string.IsNullOrWhiteSpace(_settings.OutputDir))
            _settings.OutputDir = OutputPath.Default();
        _txtOut.Text = _settings.OutputDir;

        _segFormat.SelectedIndex = _settings.Format switch
        {
            "MP3" => 1, "GIF" => 2, "PNG" => 3, _ => 0
        };
        SelectByValue(_cmbRes, Resolutions, _settings.ShortSide, 0);
        SelectByValue(_cmbQuality, Qualities, _settings.Crf, 1);
        _segPerf.SelectedIndex = Math.Clamp(_settings.Perf, 0, 2);
        HwDecode.Enabled = _settings.HwDecode;
        SelectByValue(_cmbAudio, Bitrates, _settings.AudioBitrate, 2);
        SelectByValue(_cmbGifFps, GifFpsOptions, _settings.GifFps, 1);
        SelectByValue(_cmbGifWidth, GifWidthOptions, _settings.GifWidth, 1);
        _chkMute.Checked = _settings.Mute;
        _chkAlsoMp3.Checked = _settings.AlsoMp3;
        _chkGifPreview.Checked = _settings.GifUsePreview;

        SyncOptionsFromUi();
        RefreshFormatRows();
    }

    private static void SelectByValue(DarkSelect combo, (string Text, int Value)[] items, int value, int fallback)
    {
        int idx = Array.FindIndex(items, i => i.Value == value);
        combo.SelectedIndex = idx >= 0 ? idx : fallback;
    }

    private void SyncOptionsFromUi()
    {
        _options.OutputDir = _txtOut.Text.Trim();
        _options.Format = _segFormat.SelectedIndex switch
        {
            1 => OutputFormat.Mp3, 2 => OutputFormat.Gif, 3 => OutputFormat.Png, _ => OutputFormat.Mp4
        };
        _options.ShortSide = Resolutions[Math.Max(0, _cmbRes.SelectedIndex)].Value;
        _options.Crf = Qualities[Math.Max(0, _cmbQuality.SelectedIndex)].Value;
        _options.Profile = _segPerf.SelectedIndex switch
        {
            0 => PerfProfile.Quality,
            2 => PerfProfile.Saver,
            _ => PerfProfile.Balanced
        };
        _options.AudioBitrate = Bitrates[Math.Max(0, _cmbAudio.SelectedIndex)].Value;
        _options.GifFps = GifFpsOptions[Math.Max(0, _cmbGifFps.SelectedIndex)].Value;
        _options.GifWidth = GifWidthOptions[Math.Max(0, _cmbGifWidth.SelectedIndex)].Value;
        _options.Mute = _chkMute.Checked;
        _options.AlsoMp3 = _chkAlsoMp3.Checked;
        _options.GifUsePreview = _chkGifPreview.Checked;
    }

    private void SaveSettings()
    {
        SyncOptionsFromUi();
        _settings.OutputDir = _options.OutputDir;
        _settings.Format = _segFormat.SelectedIndex switch { 1 => "MP3", 2 => "GIF", 3 => "PNG", _ => "MP4" };
        _settings.ShortSide = _options.ShortSide;
        _settings.Crf = _options.Crf;
        _settings.Perf = _segPerf.SelectedIndex;
        _settings.HwDecode = HwDecode.Enabled;
        _settings.AudioBitrate = _options.AudioBitrate;
        _settings.Mute = _options.Mute;
        _settings.AlsoMp3 = _options.AlsoMp3;
        _settings.GifFps = _options.GifFps;
        _settings.GifWidth = _options.GifWidth;
        _settings.GifUsePreview = _options.GifUsePreview;
        _settings.Save();
    }

    private void RefreshFfmpegState()
    {
        bool ok = Ffmpeg.Locate(force: true);
        if (ok)
        {
            _chip.Text = "ffmpeg 就绪";
            _chip.Dot = Theme.Good;
            _chip.TextColor = Theme.Good;
            _lblStatus.Text = "ffmpeg 已就绪 · " + (Ffmpeg.Version.Length > 0 ? Ffmpeg.Version : "可用");
            _lblStatus.ForeColor = Theme.Muted;
        }
        else
        {
            _chip.Text = "缺少 ffmpeg";
            _chip.Dot = Theme.Warn;
            _chip.TextColor = Theme.Warn;
            _lblStatus.Text = "未找到 ffmpeg，请把它放到程序目录的 ffmpeg 文件夹后点击此处重试";
            _lblStatus.ForeColor = Theme.Warn;
        }
    }

    private void ShowFfmpegInfo()
    {
        bool ok = Ffmpeg.Locate(force: true);
        RefreshFfmpegState();
        if (ok)
        {
            MessageBox.Show(this,
                $"ffmpeg 已就绪\n\n路径: {Ffmpeg.ExePath}\n{Ffmpeg.Version}\n\n点击“开始转换”即可。",
                "ffmpeg", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var choice = MessageBox.Show(this,
            "没有找到 ffmpeg，无法转码。\n\n" +
            "解决办法：下载 ffmpeg（gyan.dev 的 essentials 版），把 ffmpeg.exe、ffprobe.exe " +
            "解压到本程序所在目录的 ffmpeg 文件夹内，然后回来点一下右上角状态即可重新检测。\n\n" +
            "要现在打开下载页面吗？",
            "缺少 ffmpeg", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (choice == DialogResult.Yes)
        {
            try { Process.Start(new ProcessStartInfo("https://www.gyan.dev/ffmpeg/builds/") { UseShellExecute = true }); } catch { }
        }
    }

    // ---------------------------------------------------------------- files

    private void BrowseFiles()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "选择 Wallpaper Engine 壁纸包",
            Filter = "壁纸包 (*.mpkg;*.pkg)|*.mpkg;*.pkg|所有文件 (*.*)|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _ = AddFilesAsync(dialog.FileNames, replace: false);
    }

    private async Task AddFilesAsync(string[] paths, bool replace)
    {
        var candidates = paths
            .Where(File.Exists)
            .Where(p =>
            {
                var ext = Path.GetExtension(p).ToLowerInvariant();
                return ext is ".mpkg" or ".pkg" || PkgArchive.LooksLikePkg(p);
            })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidates.Count == 0)
        {
            SetStatus("请拖入 .mpkg 或 .pkg 壁纸包", Theme.Warn);
            return;
        }

        if (replace) ClearAll();

        _busy = true;
        _btnStart.Enabled = false;
        try
        {
            foreach (var path in candidates)
            {
                if (_items.Any(i => i.SourcePath.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;

                SetStatus($"正在解析 {Path.GetFileName(path)} …", Theme.Muted);
                var package = await WallpaperPackage.LoadAsync(path);

                _items.Add(package);
                var row = new ListViewItem(package.FileName) { Tag = package };
                row.SubItems.Add(package.KindLabel);
                row.SubItems.Add(package.VideoInfo?.ResolutionText ?? "—");
                row.SubItems.Add(package.VideoInfo?.DurationText ?? "—");
                row.SubItems.Add(WallpaperPackage.FormatSize(package.PackageSize));
                row.SubItems.Add(package.LoadError is null ? package.Status : "解析失败");
                _list.Items.Add(row);

                if (package.LoadError is not null)
                    SetStatus($"{package.FileName}：{package.LoadError}", Theme.Bad);
            }

            UpdateQueueUi();
            if (_list.SelectedItems.Count == 0 && _list.Items.Count > 0)
                _list.Items[0].Selected = true;

            SetStatus($"已加入 {_items.Count} 个壁纸包", Theme.Muted);
        }
        finally
        {
            _busy = false;
            _btnStart.Enabled = true;
            LayoutAll();
        }
    }

    private void ListDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            e.Effect = DragDropEffects.Copy;
    }

    private void ListDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
            _ = AddFilesAsync(paths, replace: false);
    }

    private void RemoveSelected()
    {
        if (_busy) return;
        foreach (ListViewItem item in _list.SelectedItems.Cast<ListViewItem>().ToList())
        {
            if (item.Tag is WallpaperPackage pkg)
            {
                _items.Remove(pkg);
                pkg.Dispose();
            }
            _list.Items.Remove(item);
        }
        UpdateQueueUi();
        OnSelectionChanged();
    }

    private void ClearAll()
    {
        if (_busy) return;
        foreach (var item in _list.Items.Cast<ListViewItem>()) { }
        foreach (var pkg in _items) pkg.Dispose();
        _items.Clear();
        _list.Items.Clear();
        UpdateQueueUi();
        OnSelectionChanged();
    }

    private void UpdateQueueUi()
    {
        _lblQueue.Text = _items.Count == 0 ? "转换队列" : $"转换队列  ·  {_items.Count}";
        _lblEmpty.Visible = _items.Count == 0;
        _lblEmpty.BringToFront();
        RefreshRowTags();
    }

    private void RefreshRowTags()
    {
        foreach (ListViewItem item in _list.Items)
        {
            if (item.Tag is not WallpaperPackage pkg) continue;
            item.SubItems[5].Text = pkg.Status;
            item.SubItems[2].Text = pkg.VideoInfo?.ResolutionText ?? "—";
            item.SubItems[3].Text = pkg.VideoInfo?.DurationText ?? "—";
        }
        _list.Invalidate();
    }

    private void OnSelectionChanged()
    {
        var pkg = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as WallpaperPackage : null;
        if (pkg is null)
        {
            _preview.Visible = false;
            _lblPreviewHint.Visible = true;
            _lblPreviewTitle.Text = "";
            _lblPreviewMeta.Text = "";
            _lblPreviewInfo.Text = "";
            return;
        }

        _lblPreviewTitle.Text = pkg.Title;
        _lblPreviewMeta.Text = pkg.VideoInfo is { HasVideo: true }
            ? $"{pkg.KindLabel} · {pkg.VideoInfo.ResolutionText} · {pkg.VideoInfo.FpsText}"
            : pkg.KindLabel;
        _lblPreviewInfo.Text = pkg.HasAudio ? "含音频" : "无音频";
        if (pkg.VideoInfo is { HasVideo: true })
            _lblPreviewInfo.Text = $"{pkg.VideoInfo.DurationText} · {(pkg.HasAudio ? "含音频" : "无音频")} · {WallpaperPackage.FormatSize(pkg.PackageSize)}";

        _ = LoadPreviewAsync(pkg);
    }

    private async Task LoadPreviewAsync(WallpaperPackage pkg)
    {
        _preview.Visible = false;
        _lblPreviewHint.Text = "正在读取预览…";
        _lblPreviewHint.Visible = true;

        string? thumb = await pkg.EnsureThumbnailAsync();
        if (thumb is null)
        {
            _lblPreviewHint.Text = "无法生成预览";
            return;
        }

        try
        {
            using var stream = new FileStream(thumb, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var original = Image.FromStream(stream);
            var bitmap = new Bitmap(original);
            if (_list.SelectedItems.Count > 0 && _list.SelectedItems[0].Tag == pkg)
            {
                _preview.Image?.Dispose();
                _preview.Image = bitmap;
                _preview.Visible = true;
                _lblPreviewHint.Visible = false;
            }
            else
            {
                bitmap.Dispose();
            }
        }
        catch
        {
            _lblPreviewHint.Text = "无法生成预览";
        }
    }

    private void BrowseOutputDir()
    {
        using var dialog = new FolderBrowserDialog { Description = "选择输出目录", UseDescriptionForTitle = true };
        if (Directory.Exists(_txtOut.Text)) dialog.SelectedPath = _txtOut.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _txtOut.Text = dialog.SelectedPath;
            SyncOptionsFromUi();
        }
    }

    private void OpenOutputDir()
    {
        try
        {
            string dir = _options.OutputDir;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", Ffmpeg.Quote(dir)) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus("无法打开目录：" + ex.Message, Theme.Bad);
        }
    }

    // ---------------------------------------------------------------- conversion

    private async Task StartConversionAsync()
    {
        if (_busy) return;
        SyncOptionsFromUi();

        var targets = _list.SelectedItems.Count > 0
            ? _list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as WallpaperPackage).Where(p => p is not null).Cast<WallpaperPackage>().ToList()
            : _items.ToList();

        if (targets.Count == 0)
        {
            SetStatus("队列为空，请先加入壁纸包", Theme.Warn);
            return;
        }
        if (Ffmpeg.ExePath is null && !Ffmpeg.Locate())
        {
            ShowFfmpegInfo();
            return;
        }
        if (string.IsNullOrWhiteSpace(_options.OutputDir))
        {
            SetStatus("请先选择输出目录", Theme.Warn);
            return;
        }

        var ensured = OutputPath.Ensure(_options.OutputDir);
        if (!ensured.Ok)
        {
            SetStatus(ensured.Error!, Theme.Bad);
            return;
        }
        if (ensured.Note is not null)
        {
            // 说了要写到某处却写到别处，得让用户看见，并把界面上的路径改成真实路径
            _options.OutputDir = ensured.Dir;
            _txtOut.Text = ensured.Dir;
            _settings.OutputDir = ensured.Dir;
            SetStatus(ensured.Note, Theme.Warn);
        }
        _options.OutputDir = ensured.Dir;

        _busy = true;
        _cts = new CancellationTokenSource();
        _btnStart.Text = "取消转换";
        _btnStart.Accent = false;
        _btnStart.Danger = true;
        _progress.Value = 0;
        _lblPercent.Text = "0%";
        _lblPercent.ForeColor = Theme.AccentHi;
        TaskbarProgress.Set(0);

        int ok = 0, failed = 0;
        var outputs = new List<string>();

        try
        {
            for (int i = 0; i < targets.Count; i++)
            {
                var pkg = targets[i];
                if (_cts.IsCancellationRequested) break;

                pkg.Status = "转换中";
                pkg.Progress = 0;
                RefreshRowTags();
                SetStatus($"({i + 1}/{targets.Count}) {pkg.FileName} · 准备…", Theme.Muted);

                var fileWatch = System.Diagnostics.Stopwatch.StartNew();
                double smoothedRemain = -1;
                double lastFraction = -1;
                bool itemDone = false;

                void ApplyProgress((double fraction, string status) p)
                {
                    if (itemDone) { if (DebugTrace) Console.WriteLine($"  [cb-dropped] frac={p.fraction:0.00}"); return; }
                    double frac = Math.Clamp(p.fraction, 0, 1);
                    if (frac < lastFraction) frac = lastFraction;
                    lastFraction = frac;
                    if (DebugTrace && (frac <= 0.001 || frac >= 0.999)) Console.WriteLine($"  [cb] frac={frac:0.00} overall={((i + frac) / targets.Count):0.00}");
                    double overall = (i + frac) / targets.Count;
                    _progress.Value = overall;
                    _lblPercent.Text = $"{(int)Math.Round(overall * 100)}%";
                    _lblPercent.ForeColor = Theme.AccentHi;
                    TaskbarProgress.Set(overall);

                    string eta = "";
                    double elapsed = fileWatch.Elapsed.TotalSeconds;
                    if (frac > 0.03 && frac < 0.995 && elapsed > 0.4)
                    {
                        double remain = elapsed * (1 - frac) / frac;
                        smoothedRemain = smoothedRemain < 0 ? remain : smoothedRemain * 0.7 + remain * 0.3;
                        eta = " · 剩余" + FormatDuration(smoothedRemain);
                    }

                    int filePercent = (int)Math.Round(frac * 100);
                    pkg.Progress = frac;
                    pkg.Status = filePercent is > 0 and < 100 ? $"转换中 {filePercent}%" : "转换中";
                    UpdateRowStatus(pkg);
                    SetStatus($"({i + 1}/{targets.Count}) {pkg.FileName} · {p.status}{eta}", Theme.Muted);
                }

                // 进度可能从后台线程上报：统一切回 UI 线程，避免控件和动画计时器被绑到线程池线程上。
                var pkgProgress = new Progress<(double fraction, string status)>(p =>
                {
                    if (IsHandleCreated && InvokeRequired)
                    {
                        try { BeginInvoke(new Action<(double, string)>(ApplyProgress), p); } catch (InvalidOperationException) { }
                        return;
                    }
                    ApplyProgress(p);
                });

                var result = await Converter.ConvertAsync(pkg, _options, pkgProgress, _cts.Token);
                itemDone = true;
                if (DebugTrace) Console.WriteLine($"[await] status={pkg.Status} bar={_progress.Value:0.00} label={_lblPercent.Text} success={result.Success} err={result.Error}");

                if (result.Success)
                {
                    ok++;
                    pkg.Status = "完成";
                    pkg.Progress = 1;
                    outputs.AddRange(result.Outputs);
                }
                else if (result.Error == "已取消")
                {
                    pkg.Status = "已取消";
                }
                else
                {
                    failed++;
                    pkg.Status = "失败";
                    SetStatus($"{pkg.FileName}：{result.Error}", Theme.Bad);
                }
                RefreshRowTags();
                if (DebugTrace)
                {
                    string row = "?";
                    foreach (ListViewItem it in _list.Items) if (ReferenceEquals(it.Tag, pkg)) row = it.SubItems[5].Text;
                    Console.WriteLine($"[loop-end] pkg={pkg.Status} row={row} same={ReferenceEquals(targets[^1], pkg)}");
                }
            }

            if (DebugTrace) Console.WriteLine($"[final] status={targets[^1].Status} bar={_progress.Value:0.00} label={_lblPercent.Text}");
            _progress.Value = 1;
            if (_cts.IsCancellationRequested)
            {
                _lblPercent.Text = "已取消";
                _lblPercent.ForeColor = Theme.Warn;
                TaskbarProgress.Clear();
                SetStatus("已取消", Theme.Warn);
            }
            else if (failed == 0)
            {
                _lblPercent.Text = "100%";
                _lblPercent.ForeColor = Theme.Good;
                TaskbarProgress.Set(1);
                SetStatus($"完成：{ok} 个文件已导出到 {_options.OutputDir}", Theme.Good);
            }
            else
            {
                _lblPercent.Text = "有失败";
                _lblPercent.ForeColor = Theme.Bad;
                TaskbarProgress.Set(1, error: true);
                SetStatus($"完成 {ok} 个，失败 {failed} 个", Theme.Warn);
            }
        }
        catch (Exception ex)
        {
            _lblPercent.Text = "出错";
            _lblPercent.ForeColor = Theme.Bad;
            TaskbarProgress.Set(1, error: true);
            SetStatus("转换出错：" + ex.Message, Theme.Bad);
        }
        finally
        {
            _busy = false;
            _cts?.Dispose();
            _cts = null;
            _btnStart.Text = "开始转换";
            _btnStart.Accent = true;
            _btnStart.Danger = false;
            _btnStart.Enabled = true;
        }
    }

    private static readonly bool DebugTrace = Environment.GetEnvironmentVariable("WF_DEBUG") is not null;

    private void SetStatus(string text, Color color)
    {
        _lblStatus.Text = text;
        _lblStatus.ForeColor = color;
    }

    private void UpdateRowStatus(WallpaperPackage pkg)
    {
        foreach (ListViewItem item in _list.Items)
        {
            if (!ReferenceEquals(item.Tag, pkg)) continue;
            item.SubItems[5].Text = pkg.Status;
            return;
        }
    }

    private static string FormatDuration(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return "不到 1 秒";
        if (seconds < 1) return "不到 1 秒";
        if (seconds < 60) return $"约 {Math.Round(seconds):0} 秒";
        int min = (int)(seconds / 60);
        int sec = (int)Math.Round(seconds % 60);
        return sec == 0 ? $"约 {min} 分钟" : $"约 {min} 分 {sec} 秒";
    }

    private void DisposeItems()
    {
        foreach (var pkg in _items) pkg.Dispose();
    }

    // ---------------------------------------------------------------- list drawing

    private void DrawListHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        using (var bg = new SolidBrush(Theme.Surface))
            g.FillRectangle(bg, e.Bounds);

        using (var pen = new Pen(Theme.Border))
            g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

        Theme.DrawText(g, e.Header!.Text, Theme.Font(8.25f, FontStyle.Bold), Theme.Faint,
            new RectangleF(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height));
    }

    private void DrawListItem(object? sender, DrawListViewItemEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);

        var bounds = e.Bounds;
        Color fill = (e.ItemIndex % 2 == 0) ? Theme.Surface : Theme.Blend(Theme.Surface, Theme.Surface2, 0.5);
        if (e.Item!.Selected) fill = Theme.SurfaceHi;

        using (var bg = new SolidBrush(fill))
            g.FillRectangle(bg, bounds);

        if (e.Item.Selected)
        {
            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, bounds.X, bounds.Y + 4, 2, bounds.Height - 8);
        }
    }

    private void DrawListSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);

        string text = e.SubItem!.Text;
        Color color = Theme.Text;
        var font = Theme.Font(9f);

        if (e.ColumnIndex == 0)
        {
            color = e.Item!.Selected ? Color.White : Theme.Text;
        }
        else if (e.ColumnIndex == 1)
        {
            color = Theme.Muted;
        }
        else if (e.ColumnIndex == 5)
        {
            color = text.StartsWith("转换中") ? Theme.AccentHi : text switch
            {
                "完成" => Theme.Good,
                "失败" => Theme.Bad,
                "已取消" => Theme.Warn,
                "解析失败" => Theme.Bad,
                _ => Theme.Faint
            };
        }
        else
        {
            color = Theme.Muted;
        }

        var rect = new RectangleF(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height);
        Theme.DrawText(g, text, font, color, rect);
    }
}
