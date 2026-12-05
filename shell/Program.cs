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
    private string _repo = "";
    private bool _isUpdating;

    public MainForm()
    {
        Text = "VEREN — Video Editor";
        Width = 1366;
        Height = 820;
        WindowState = FormWindowState.Maximized;
        BackColor = ColorTranslator.FromHtml("#FFF8FB");

        _http.DefaultRequestHeaders.UserAgent.ParseAdd("VEREN-Desktop-Updater/1.0");
        Controls.Add(_webView);

        Load += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        var repoFile = Path.Combine(_installDir, "repo.txt");
        if (File.Exists(repoFile))
        {
            _repo = File.ReadAllText(repoFile).Trim();
        }

        EnsureLiveFiles(forceReset: false);
        UpdateWindowTitle();

        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, WebDataDir);
            await _webView.EnsureCoreWebView2Async(env);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Microsoft Edge WebView2 Runtime belum terpasang di Windows ini.\n\nDetail: " + ex.Message,
                "VEREN",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
            return;
        }

        _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "veren.app",
            LiveAppDir,
            CoreWebView2HostResourceAccessKind.Allow
        );

        _webView.KeyDown += (_, e) =>
        {
            if (e.Control && e.Shift && e.KeyCode == Keys.U)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BeginInvoke(new Action(TriggerUpdate));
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

    private void EnsureLiveFiles(bool forceReset)
    {
        Directory.CreateDirectory(LiveAppDir);
        Directory.CreateDirectory(WebDataDir);

        var bundledDir = Path.Combine(_installDir, "app");
        var bundledIndex = Path.Combine(bundledDir, "index.html");
        var bundledManifest = Path.Combine(bundledDir, "manifest.json");
        var liveIndex = Path.Combine(LiveAppDir, "index.html");
        var liveManifest = Path.Combine(LiveAppDir, "manifest.json");

        if ((forceReset || !File.Exists(liveIndex)) && File.Exists(bundledIndex))
        {
            File.Copy(bundledIndex, liveIndex, overwrite: true);
        }
        if ((forceReset || !File.Exists(liveManifest)) && File.Exists(bundledManifest))
        {
            File.Copy(bundledManifest, liveManifest, overwrite: true);
        }
    }

    private string GetLocalVersion()
    {
        try
        {
            var path = Path.Combine(LiveAppDir, "manifest.json");
            if (!File.Exists(path)) return "1.9.8";
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("version", out var v))
            {
                return v.GetString() ?? "1.9.8";
            }
        }
        catch { }
        return "1.9.8";
    }

    private void UpdateWindowTitle(string? extra = null)
    {
        var ver = GetLocalVersion();
        Text = string.IsNullOrEmpty(extra)
            ? $"VEREN v{ver} — Video Editor"
            : $"VEREN v{ver} — {extra}";
    }

    private void TriggerUpdate() => _ = CheckAndApplyUpdateAsync();

    private async Task CheckAndApplyUpdateAsync()
    {
        if (_isUpdating) return;
        _isUpdating = true;

        try
        {
            if (string.IsNullOrWhiteSpace(_repo))
            {
                MessageBox.Show("Alamat repository GitHub tidak ditemukan di repo.txt.", "VEREN Updater", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

            string prompt = remoteVer == localVer
                ? $"VEREN sudah di versi terbaru (v{localVer}).\n\nTetap paksa unduh ulang {entry} dari GitHub?"
                : $"Update VEREN tersedia!\n\nVersi sekarang : v{localVer}\nVersi baru     : v{remoteVer}\nCatatan        : {notes}\n\nDownload dan pasang sekarang?";

            var confirm = MessageBox.Show(prompt, "VEREN Hot-Patch Updater", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            UpdateWindowTitle($"Mengunduh v{remoteVer}...");
            var htmlUrl = $"https://raw.githubusercontent.com/{_repo}/main/{entry}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            var htmlContent = await _http.GetStringAsync(htmlUrl);

            if (htmlContent.Length < 500 || !htmlContent.Contains("<html", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception("File index.html dari GitHub tidak valid atau kosong.");
            }

            var tmpIndex = Path.Combine(LiveAppDir, "index.html.tmp");
            var finalIndex = Path.Combine(LiveAppDir, "index.html");
            await File.WriteAllTextAsync(tmpIndex, htmlContent);
            File.Move(tmpIndex, finalIndex, overwrite: true);
            await File.WriteAllTextAsync(Path.Combine(LiveAppDir, "manifest.json"), manifestText);

            UpdateWindowTitle();
            _webView.CoreWebView2?.Navigate($"https://veren.app/index.html?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}");

            MessageBox.Show($"Update berhasil! VEREN sekarang berjalan di v{remoteVer}.", "VEREN Updater", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            UpdateWindowTitle();
            MessageBox.Show("Gagal mengecek/mengunduh update dari GitHub.\n\nDetail: " + ex.Message, "VEREN Updater", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void RollbackToBundled()
    {
        var confirm = MessageBox.Show(
            "Kembalikan VEREN ke versi bawaan installer (C:\\Program Files\\VEREN)?\n\n(Proyek & preset yang tersimpan tetap aman.)",
            "VEREN Recovery",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning
        );
        if (confirm != DialogResult.Yes) return;

        EnsureLiveFiles(forceReset: true);
        UpdateWindowTitle();
        _webView.CoreWebView2?.Navigate($"https://veren.app/index.html?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}");
        MessageBox.Show("VEREN berhasil dikembalikan ke versi bawaan.", "VEREN Recovery", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
