using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace VerenShell;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal static class VerenIconFactory
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);

    public static Icon CreateAppIcon(string? installDir = null, string? liveAppDir = null)
    {
        // 1. Prioritize exact veren.ico file (from install folder or %APPDATA%\VEREN\app)
        var candidates = new[]
        {
            installDir is not null ? Path.Combine(installDir, "veren.ico") : null,
            liveAppDir is not null ? Path.Combine(liveAppDir, "veren.ico") : null
        };
        foreach (var p in candidates)
        {
            if (!string.IsNullOrEmpty(p) && File.Exists(p))
            {
                try { return new Icon(p); } catch { }
            }
        }

        // 2. Next try EXE embedded <ApplicationIcon>veren.ico</ApplicationIcon>
        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                var extracted = Icon.ExtractAssociatedIcon(exePath);
                if (extracted is not null) return extracted;
            }
        }
        catch { }

        // 3. Fallback: Transparent White Geometric "V" + Overlapping Pink Circle (#EC4899) matching Veren.png
        using var bmp = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            var vPts = new PointF[]
            {
                new(5f, 9f),
                new(22f, 9f),
                new(31.5f, 41f),
                new(41f, 9f),
                new(58f, 9f),
                new(41f, 57f),
                new(22f, 57f)
            };
            using (var vBrush = new SolidBrush(Color.White))
            {
                g.FillPolygon(vBrush, vPts);
            }

            using (var shBrush = new SolidBrush(Color.FromArgb(65, 236, 72, 153)))
            {
                g.FillEllipse(shBrush, 34f, 33f, 25f, 25f);
            }

            using (var pinkBrush = new SolidBrush(ColorTranslator.FromHtml("#EC4899")))
            {
                g.FillEllipse(pinkBrush, 37.5f, 35.5f, 23f, 23f);
            }
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var tmp = Icon.FromHandle(hIcon);
            return (Icon)tmp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class PinkConfirmDialog : Form
{
    private PinkConfirmDialog(string badge, string title, string message, string yesText, string? noText, bool isWarning)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        Width = 440;
        Height = 310;
        BackColor = Color.White;
        DoubleBuffered = true;
        ShowInTaskbar = false;

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ColorTranslator.FromHtml("#F472B6"), 2);
            e.Graphics.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
        };

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 96,
            BackColor = ColorTranslator.FromHtml("#FCE7F3")
        };

        var lblBadge = new Label
        {
            Text = badge,
            AutoSize = false,
            Width = Width,
            Height = 22,
            Top = 14,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = ColorTranslator.FromHtml("#DB2777"),
            BackColor = Color.Transparent
        };

        var lblTitle = new Label
        {
            Text = title,
            AutoSize = false,
            Width = Width - 32,
            Height = 36,
            Left = 16,
            Top = 42,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = ColorTranslator.FromHtml("#1F1820"),
            BackColor = Color.Transparent
        };

        header.Controls.Add(lblBadge);
        header.Controls.Add(lblTitle);

        var bodyBox = new Label
        {
            Text = message,
            AutoSize = false,
            Left = 24,
            Top = 112,
            Width = Width - 48,
            Height = 122,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = ColorTranslator.FromHtml("#4A3B45"),
            BackColor = ColorTranslator.FromHtml("#FFF8FB"),
            Padding = new Padding(12),
            TextAlign = ContentAlignment.TopLeft
        };

        var btnYes = new Button
        {
            Text = yesText,
            DialogResult = DialogResult.Yes,
            FlatStyle = FlatStyle.Flat,
            Height = 40,
            Width = noText is null ? 190 : 196,
            Top = Height - 58,
            Left = noText is null ? (Width - 190) / 2 : Width - 220,
            BackColor = ColorTranslator.FromHtml(isWarning ? "#E11D48" : "#EC4899"),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnYes.FlatAppearance.BorderSize = 0;

        Controls.Add(header);
        Controls.Add(bodyBox);
        Controls.Add(btnYes);
        AcceptButton = btnYes;

        if (noText is not null)
        {
            var btnNo = new Button
            {
                Text = noText,
                DialogResult = DialogResult.No,
                FlatStyle = FlatStyle.Flat,
                Height = 40,
                Width = 176,
                Top = Height - 58,
                Left = 24,
                BackColor = ColorTranslator.FromHtml("#FDF2F8"),
                ForeColor = ColorTranslator.FromHtml("#1F1820"),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnNo.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#F3DCE6");
            btnNo.FlatAppearance.BorderSize = 1;
            Controls.Add(btnNo);
            CancelButton = btnNo;
        }
    }

    public static DialogResult ShowPink(IWin32Window owner, string badge, string title, string message, string yesText = "Update Sekarang", string? noText = "Nanti Saja", bool isWarning = false)
    {
        using var dlg = new PinkConfirmDialog(badge, title, message, yesText, noText, isWarning);
        return dlg.ShowDialog(owner);
    }
}

internal sealed class MainForm : Form
{
    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private readonly HttpClient _http = new();
    private readonly string _installDir = AppContext.BaseDirectory;
    private readonly string _appDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "VEREN"
    );

    private string LiveAppDir => Path.Combine(_appDataDir, "app");
    private string WebDataDir => Path.Combine(_appDataDir, "webview2-data");
    private string PackDir => Path.Combine(_appDataDir, "pack");
    private string PackSfxDir => Path.Combine(PackDir, "Sound Effects");
    private string PackFontsDir => Path.Combine(PackDir, "Fonts");

    private static readonly HashSet<string> SfxExts = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".ogg", ".m4a", ".aac", ".flac", ".webm" };
    private static readonly HashSet<string> FontExts = new(StringComparer.OrdinalIgnoreCase)
        { ".ttf", ".otf", ".woff", ".woff2" };

    private FileSystemWatcher? _packWatcher;
    private System.Threading.Timer? _packDebounceTimer;
    private string _repo = "";
    private bool _isUpdating;
    private bool _webBridgeOnline;
    private TaskCompletionSource<bool>? _modalAckTcs;

    public MainForm()
    {
        Text = "VEREN — Video Editor";
        Width = 1366;
        Height = 820;
        WindowState = FormWindowState.Maximized;
        BackColor = ColorTranslator.FromHtml("#FFF8FB");
        try { Icon = VerenIconFactory.CreateAppIcon(_installDir, LiveAppDir); } catch { }

        _http.DefaultRequestHeaders.UserAgent.ParseAdd("VEREN-Desktop-Updater/2.1.1");
        Controls.Add(_webView);

        Load += async (_, _) => await InitAsync();
        FormClosed += (_, _) =>
        {
            _packDebounceTimer?.Dispose();
            _packWatcher?.Dispose();
        };
    }

    private async Task InitAsync()
    {
        var repoFile = Path.Combine(_installDir, "repo.txt");
        if (File.Exists(repoFile))
        {
            _repo = File.ReadAllText(repoFile).Trim();
        }

        EnsureLiveFiles(forceReset: false);
        EnsurePackFoldersAndWatcher();
        UpdateWindowTitle();

        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, WebDataDir);
            await _webView.EnsureCoreWebView2Async(env);
        }
        catch (Exception ex)
        {
            PinkConfirmDialog.ShowPink(
                this,
                "VEREN DESKTOP",
                "WebView2 Runtime Dibutuhkan",
                "Microsoft Edge WebView2 Runtime belum terpasang di Windows ini.\n\nDetail: " + ex.Message,
                "Tutup",
                null,
                isWarning: true
            );
            return;
        }

        _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "veren.app",
            LiveAppDir,
            CoreWebView2HostResourceAccessKind.Allow
        );

        _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "veren.pack",
            PackDir,
            CoreWebView2HostResourceAccessKind.Allow
        );

        _webView.CoreWebView2.WebMessageReceived += (_, args) =>
        {
            try
            {
                using var doc = JsonDocument.Parse(args.WebMessageAsJson);
                var root = doc.RootElement;
                var type = root.TryGetProperty("type", out var t) ? t.GetString() : "";

                if (type == "web-ready")
                {
                    _webBridgeOnline = true;
                    PostToWeb(new { type = "shell-hello", version = "2.1.1", packSupported = true, packPath = PackDir });
                    BeginInvoke(new Action(SendPackInventoryToWeb));
                }
                else if (type == "request-pack-sync")
                {
                    BeginInvoke(new Action(SendPackInventoryToWeb));
                }
                else if (type == "open-pack-folder")
                {
                    var sub = root.TryGetProperty("sub", out var sProp) ? (sProp.GetString() ?? "") : "";
                    BeginInvoke(new Action(() => OpenPackFolderInExplorer(sub)));
                }
                else if (type == "update-modal-ack")
                {
                    _modalAckTcs?.TrySetResult(true);
                }
                else if (type == "check-update")
                {
                    BeginInvoke(new Action(() => _ = CheckUpdateAsync(preferWebModal: true)));
                }
                else if (type == "confirm-update")
                {
                    var entry = root.TryGetProperty("entry", out var eProp) ? (eProp.GetString() ?? "index.html") : "index.html";
                    var remoteVer = root.TryGetProperty("remoteVersion", out var vProp) ? (vProp.GetString() ?? "latest") : "latest";
                    var manifestText = root.TryGetProperty("manifestText", out var mProp) ? (mProp.GetString() ?? "") : "";
                    BeginInvoke(new Action(() => _ = DownloadAndInstallUpdateAsync(entry, remoteVer, manifestText, fromWebModal: true)));
                }
                else if (type == "request-rollback")
                {
                    BeginInvoke(new Action(RollbackToBundled));
                }
            }
            catch { }
        };

        _webView.KeyDown += (_, e) =>
        {
            if (e.Control && e.Shift && e.KeyCode == Keys.U)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BeginInvoke(new Action(() => _ = CheckUpdateAsync(preferWebModal: true)));
            }
            else if (e.Control && e.Shift && e.KeyCode == Keys.R)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BeginInvoke(new Action(RollbackToBundled));
            }
        };

        _webView.CoreWebView2.Navigate("https://veren.app/index.html");
    }

    private void EnsurePackFoldersAndWatcher()
    {
        Directory.CreateDirectory(PackDir);
        Directory.CreateDirectory(PackSfxDir);
        Directory.CreateDirectory(PackFontsDir);

        _packWatcher?.Dispose();
        _packWatcher = new FileSystemWatcher(PackDir)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.DirectoryName,
            EnableRaisingEvents = true
        };

        void ScheduleSync()
        {
            _packDebounceTimer?.Dispose();
            _packDebounceTimer = new System.Threading.Timer(_ =>
            {
                if (!IsDisposed && IsHandleCreated && _webBridgeOnline)
                {
                    try { BeginInvoke(new Action(SendPackInventoryToWeb)); } catch { }
                }
            }, null, 280, Timeout.Infinite);
        }

        _packWatcher.Created += (_, _) => ScheduleSync();
        _packWatcher.Deleted += (_, _) => ScheduleSync();
        _packWatcher.Renamed += (_, _) => ScheduleSync();
        _packWatcher.Changed += (_, _) => ScheduleSync();
    }

    private void OpenPackFolderInExplorer(string sub)
    {
        try
        {
            EnsurePackFoldersAndWatcher();
            var target = PackDir;
            if (sub.Equals("Sound Effects", StringComparison.OrdinalIgnoreCase) || sub.Equals("sfx", StringComparison.OrdinalIgnoreCase))
                target = PackSfxDir;
            else if (sub.Equals("Fonts", StringComparison.OrdinalIgnoreCase) || sub.Equals("font", StringComparison.OrdinalIgnoreCase))
                target = PackFontsDir;

            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{target}\"",
                UseShellExecute = true
            });
        }
        catch { }
    }

    private void SendPackInventoryToWeb()
    {
        try
        {
            Directory.CreateDirectory(PackSfxDir);
            Directory.CreateDirectory(PackFontsDir);

            static string BuildPackUrl(string packRoot, string fullPath, long mtime)
            {
                var rel = Path.GetRelativePath(packRoot, fullPath).Replace('\\', '/');
                var encoded = string.Join("/", rel.Split('/').Select(Uri.EscapeDataString));
                return $"https://veren.pack/{encoded}?t={mtime}";
            }

            var sfxList = new List<object>();
            var fontList = new List<object>();

            foreach (var f in Directory.EnumerateFiles(PackDir, "*.*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(f);
                var fi = new FileInfo(f);
                var mtime = fi.LastWriteTimeUtc.Ticks;
                var rel = Path.GetRelativePath(PackDir, f).Replace('\\', '/');

                if (SfxExts.Contains(ext))
                {
                    sfxList.Add(new
                    {
                        id = "psfx_" + Math.Abs(rel.GetHashCode()),
                        name = Path.GetFileNameWithoutExtension(f),
                        fileName = fi.Name,
                        relPath = rel,
                        size = fi.Length,
                        mtime,
                        url = BuildPackUrl(PackDir, f, mtime)
                    });
                }
                else if (FontExts.Contains(ext))
                {
                    var cleanFamily = Path.GetFileNameWithoutExtension(f).Replace('_', ' ').Replace('-', ' ').Trim();
                    fontList.Add(new
                    {
                        id = "pfnt_" + Math.Abs(rel.GetHashCode()),
                        family = string.IsNullOrWhiteSpace(cleanFamily) ? fi.Name : cleanFamily,
                        fileName = fi.Name,
                        relPath = rel,
                        size = fi.Length,
                        mtime,
                        url = BuildPackUrl(PackDir, f, mtime)
                    });
                }
            }

            PostToWeb(new
            {
                type = "pack-sync",
                packPath = PackDir,
                sfxPath = PackSfxDir,
                fontsPath = PackFontsDir,
                sfx = sfxList,
                fonts = fontList
            });
        }
        catch { }
    }

    private void PostToWeb(object payload)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload);
            _webView.CoreWebView2?.PostWebMessageAsJson(json);
        }
        catch { }
    }

    private void EnsureLiveFiles(bool forceReset)
    {
        Directory.CreateDirectory(LiveAppDir);
        Directory.CreateDirectory(WebDataDir);

        var bundledDir = Path.Combine(_installDir, "app");
        SafeCopy(Path.Combine(bundledDir, "index.html"), Path.Combine(LiveAppDir, "index.html"), forceReset);
        SafeCopy(Path.Combine(bundledDir, "manifest.json"), Path.Combine(LiveAppDir, "manifest.json"), forceReset);
    }

    private static void SafeCopy(string src, string dst, bool forceReset)
    {
        if (!File.Exists(src)) return;
        if (!forceReset && File.Exists(dst)) return;

        for (int i = 0; i < 6; i++)
        {
            try
            {
                File.Copy(src, dst, overwrite: true);
                return;
            }
            catch (IOException)
            {
                Thread.Sleep(220);
            }
        }
    }

    private string GetLocalVersion()
    {
        try
        {
            var path = Path.Combine(LiveAppDir, "manifest.json");
            if (!File.Exists(path)) return "2.1.1";
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("version", out var v))
            {
                return v.GetString() ?? "2.1.1";
            }
        }
        catch { }
        return "2.1.1";
    }

    private void UpdateWindowTitle(string? extra = null)
    {
        var ver = GetLocalVersion();
        Text = string.IsNullOrEmpty(extra)
            ? $"VEREN v{ver} — Video Editor"
            : $"VEREN v{ver} — {extra}";
    }

    private async Task CheckUpdateAsync(bool preferWebModal)
    {
        if (_isUpdating) return;
        _isUpdating = true;

        try
        {
            if (string.IsNullOrWhiteSpace(_repo))
            {
                PinkConfirmDialog.ShowPink(this, "VEREN UPDATER", "Repo Tidak Ditemukan", "File repo.txt tidak ditemukan di folder instalasi VEREN.", "Tutup", null, true);
                return;
            }

            UpdateWindowTitle("Mengecek update dari GitHub...");
            var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var manifestUrl = $"https://raw.githubusercontent.com/{_repo}/main/manifest.json?t={ts}";
            var manifestText = await _http.GetStringAsync(manifestUrl);

            using var doc = JsonDocument.Parse(manifestText);
            var root = doc.RootElement;
            var remoteVer = root.TryGetProperty("version", out var vProp) ? (vProp.GetString() ?? "unknown") : "unknown";
            var entry = root.TryGetProperty("entry", out var eProp) ? (eProp.GetString() ?? "index.html") : "index.html";
            var notes = root.TryGetProperty("notes", out var nProp) ? (nProp.GetString() ?? "-") : "-";
            var localVer = GetLocalVersion();

            UpdateWindowTitle();

            if (preferWebModal && _webBridgeOnline)
            {
                _modalAckTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                PostToWeb(new
                {
                    type = "open-update-modal",
                    localVersion = localVer,
                    remoteVersion = remoteVer,
                    entry,
                    notes,
                    repo = _repo,
                    manifestText
                });

                var ackTask = await Task.WhenAny(_modalAckTcs.Task, Task.Delay(700));
                if (ackTask == _modalAckTcs.Task)
                {
                    _isUpdating = false;
                    return;
                }
            }

            var title = remoteVer == localVer ? "VEREN Sudah Versi Terbaru" : $"Update VEREN v{remoteVer} Tersedia!";
            var msg = remoteVer == localVer
                ? $"Kamu sudah memakai versi terbaru (v{localVer}).\n\nCatatan: {notes}\n\nProgress proyek tetap aman. Tetap unduh ulang?"
                : $"Versi sekarang : v{localVer}\nVersi baru     : v{remoteVer}\nCatatan        : {notes}\n\nProgress proyek yang sedang berjalan otomatis disimpan.";

            var confirm = PinkConfirmDialog.ShowPink(
                this,
                "VEREN HOT-PATCH",
                title,
                msg,
                remoteVer == localVer ? "Unduh Ulang" : $"Update ke v{remoteVer}",
                "Nanti Saja"
            );

            if (confirm != DialogResult.Yes) return;

            PostToWeb(new { type = "prepare-reload", remoteVersion = remoteVer });
            await Task.Delay(250);
            _isUpdating = false;
            await DownloadAndInstallUpdateAsync(entry, remoteVer, manifestText, fromWebModal: false);
        }
        catch (Exception ex)
        {
            UpdateWindowTitle();
            if (_webBridgeOnline)
            {
                PostToWeb(new { type = "update-error", message = ex.Message });
            }
            else
            {
                PinkConfirmDialog.ShowPink(this, "VEREN UPDATER", "Gagal Cek Update", "Tidak bisa terhubung ke GitHub.\n\nDetail: " + ex.Message, "Tutup", null, true);
            }
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private async Task DownloadAndInstallUpdateAsync(string entry, string remoteVer, string manifestText, bool fromWebModal)
    {
        if (_isUpdating) return;
        _isUpdating = true;

        try
        {
            UpdateWindowTitle($"Mengunduh v{remoteVer}...");
            if (fromWebModal) PostToWeb(new { type = "update-progress", percent = 65, text = $"Mengunduh {entry} (v{remoteVer})..." });

            var htmlUrl = $"https://raw.githubusercontent.com/{_repo}/main/{entry}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            var htmlContent = await _http.GetStringAsync(htmlUrl);

            if (htmlContent.Length < 500 || !htmlContent.Contains("<html", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception("File index.html dari GitHub tidak valid atau kosong.");
            }

            if (fromWebModal) PostToWeb(new { type = "update-progress", percent = 90, text = "Memasang update tanpa menghilangkan progress..." });

            var tmpIndex = Path.Combine(LiveAppDir, "index.html.tmp");
            var finalIndex = Path.Combine(LiveAppDir, "index.html");
            await File.WriteAllTextAsync(tmpIndex, htmlContent);
            File.Move(tmpIndex, finalIndex, overwrite: true);

            if (!string.IsNullOrWhiteSpace(manifestText))
            {
                await File.WriteAllTextAsync(Path.Combine(LiveAppDir, "manifest.json"), manifestText);
            }

            if (fromWebModal) PostToWeb(new { type = "update-progress", percent = 100, text = $"Berhasil! Memuat VEREN v{remoteVer}..." });
            await Task.Delay(250);

            _webBridgeOnline = false;
            UpdateWindowTitle();
            _webView.CoreWebView2?.Navigate($"https://veren.app/index.html?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}");
        }
        catch (Exception ex)
        {
            UpdateWindowTitle();
            if (fromWebModal && _webBridgeOnline)
            {
                PostToWeb(new { type = "update-error", message = ex.Message });
            }
            else
            {
                PinkConfirmDialog.ShowPink(this, "VEREN UPDATER", "Gagal Mengunduh Update", "Detail: " + ex.Message, "Tutup", null, true);
            }
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void RollbackToBundled()
    {
        var confirm = PinkConfirmDialog.ShowPink(
            this,
            "VEREN RECOVERY",
            "Kembalikan Versi Bawaan?",
            "Kembalikan VEREN ke versi bawaan installer (C:\\Program Files\\VEREN)?\n\nProyek & preset yang tersimpan tetap aman.",
            "Kembalikan",
            "Batal",
            isWarning: true
        );
        if (confirm != DialogResult.Yes) return;

        PostToWeb(new { type = "prepare-reload", remoteVersion = "bundled" });
        EnsureLiveFiles(forceReset: true);
        _webBridgeOnline = false;
        UpdateWindowTitle();
        _webView.CoreWebView2?.Navigate($"https://veren.app/index.html?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}");
    }
}
