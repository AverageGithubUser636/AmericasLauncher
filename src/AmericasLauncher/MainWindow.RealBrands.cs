// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// Real Brands VI (ZBGC, a VISE mod). The release zip is unpacked into the launcher's data folder and its own
/// Install.ps1 runs in text mode, which does what the window's Install, Update and Uninstall buttons do:
/// -RunnerDir names the folder with vise_core.dll, so nothing has to be picked by hand, and -Uninstall removes.
/// </summary>
public partial class MainWindow
{
    private const string BrandsCaption = "Real Brands VI";
    private const string BrandsPage = "https://github.com/ZBGC/Real-Brands-VI";
    private const string BrandsLatestApi = "https://api.github.com/repos/ZBGC/Real-Brands-VI/releases/latest";

    private string? _brandsLatestTag;
    private bool _brandsBusy;

    private static string BrandsRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AmericasLauncher", "real-brands-vi");

    private Task<(string Tag, string Url)> BrandsLatestAsync() => ReadAssetReleaseAsync(BrandsLatestApi,
        n => n.StartsWith("Real-Brands-VI-", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".zip", StringComparison.OrdinalIgnoreCase),
        "Real Brands VI zip");

    /// <summary>The version the mod's installer recorded in a runner folder; null when it recorded none.</summary>
    private static string? BrandsVersion(string dir)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "real-florida-setup.json")));
            return doc.RootElement.TryGetProperty(BrandsCaption, out var version) ? version.GetString() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static bool BrandsIn(string dir) =>
        BrandsVersion(dir) != null || File.Exists(Path.Combine(dir, "scripts", "real_brands_vi.luau"));

    private List<(ViseTarget T, string Dir)> BrandsInstalledRows() => ViseTargets()
        .Select(t => (T: t, Dir: ViseRunnerDir(t)))
        .Where(r => r.Dir != null && BrandsIn(r.Dir))
        .Select(r => (r.T, r.Dir!))
        .ToList();

    private void RefreshBrandsPanel()
    {
        if (BrandsInstallButton == null) return;
        var rows = BrandsInstalledRows();
        BrandsInstallButton.IsEnabled = BrandsCheckButton.IsEnabled = !_brandsBusy;
        BrandsDeleteButton.IsEnabled = !_brandsBusy && rows.Count > 0;
        BrandsRunnersText.Text = rows.Count == 0
            ? "Not installed for any runner."
            : "Installed for: " + string.Join(", ", rows.Select(r => $"{r.T.Runner.Title} ({BrandsVersion(r.Dir) ?? "?"})"));
        BrandsStatusText.Text = ModPanelStatus(_brandsBusy, _brandsLatestTag, rows.Select(r => BrandsVersion(r.Dir) ?? "?").ToList());
    }

    /// <summary>The folder with Install.ps1 of a release, downloading and unpacking it when it is not there yet.</summary>
    private async Task<string> BrandsPackageAsync(string tag, string url)
    {
        var folder = Path.Combine(BrandsRoot, string.Concat(tag.Split(Path.GetInvalidFileNameChars())));
        if (Directory.Exists(folder) && BrandsScriptFolder(folder) is { } ready) return ready;
        Directory.CreateDirectory(BrandsRoot);
        var zip = Path.Combine(BrandsRoot, Path.GetRandomFileName() + ".zip");
        var stage = Path.Combine(BrandsRoot, Path.GetRandomFileName());
        try
        {
            await using (var output = File.Create(zip))
            {
                using var response = await DownloadHttp.GetAsync(url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await response.Content.CopyToAsync(output);
            }
            await DownloadCheck.EnsureFileAsync(DownloadHttp, url, zip);
            await Task.Run(() => ZipFile.ExtractToDirectory(zip, stage));
            if (BrandsScriptFolder(stage) == null) throw new InvalidDataException("The release zip has no Install.ps1.");
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            Directory.Move(stage, folder);
            return BrandsScriptFolder(folder)!;
        }
        finally
        {
            if (File.Exists(zip)) File.Delete(zip);
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    private static string? BrandsScriptFolder(string root) =>
        Directory.EnumerateFiles(root, "Install.ps1", SearchOption.AllDirectories)
            .Where(f => File.Exists(Path.Combine(Path.GetDirectoryName(f)!, "installer", "engine.ps1")))
            .Select(Path.GetDirectoryName).FirstOrDefault();

    /// <summary>
    /// Runs Install.ps1 for one runner folder in its own console window, which stays open until Enter so the notes
    /// can be read. The script looks for the game folder in launchers' launcher-config.json files under APPDATA; it
    /// is given one with the launcher's game folder, because it cannot ask for it in text mode.
    /// </summary>
    private async Task<int> BrandsRunScriptAsync(string package, string runnerDir, bool uninstall)
    {
        var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, WorkingDirectory = package };
        foreach (var arg in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(package, "Install.ps1"),
                     "-RunnerDir", runnerDir.TrimEnd('\\'), "-Text", "-Pause" })
            psi.ArgumentList.Add(arg);
        if (uninstall) psi.ArgumentList.Add("-Uninstall");

        var game = new[] { _config.GameFolder, Path.Combine(_config.GameFolder, "game") }
            .FirstOrDefault(g => _config.GameFolder.Length > 0 && Directory.Exists(Path.Combine(g, "data", "ttdb")));
        if (game != null)
        {
            var appData = Path.Combine(BrandsRoot, "appdata");
            var config = Path.Combine(appData, "app.americaslauncher");
            Directory.CreateDirectory(config);
            File.WriteAllText(Path.Combine(config, "launcher-config.json"),
                JsonSerializer.Serialize(new { paths = new { gameDir = game } }));
            psi.Environment["APPDATA"] = appData;
        }

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("The mod's installer did not start.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    /// <summary>Install and Update are the same run; the installer remembers the parts the player left out.</summary>
    private async Task BrandsInstallIntoAsync(string tag, string url, List<(ViseTarget T, string Dir)> targets)
    {
        var package = await BrandsPackageAsync(tag, url);
        var failed = new List<string>();
        foreach (var (t, dir) in targets)
        {
            var code = await BrandsRunScriptAsync(package, dir, uninstall: false);
            _runnerLogs.Get(t.Runner.Id).Write($"[Real Brands VI] install into {dir}: exit {code}");
            if (code != 0 || !BrandsIn(dir)) failed.Add(t.Runner.Title);
        }
        if (failed.Count > 0)
            throw new InvalidOperationException("The mod was not installed for: " + string.Join(", ", failed));
    }

    private List<(ViseTarget T, string Dir)>? BrandsAskRunners()
    {
        var installed = ViseTargets()
            .Select(t => (T: t, Dir: ViseRunnerDir(t)))
            .Where(r => r.Dir != null)
            .Select(r => (r.T, Dir: r.Dir!, Vise: ViseInstalledVersion(r.Dir!) != null))
            .ToList();
        if (!installed.Any(r => r.Vise))
        {
            LocBox.Show("Real Brands VI is a VISE mod, and VISE is not installed. Download Vise Mod (Trainers group) into a runner first.",
                BrandsCaption, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        var boxes = installed.Select(r => new CheckBox
        {
            Content = r.Vise ? r.T.Runner.Title : $"{r.T.Runner.Title} (VISE not installed)",
            IsEnabled = r.Vise,
            IsChecked = r.Vise && BrandsIn(r.Dir),
            Margin = new Thickness(0, 0, 0, 8),
            FontSize = 13,
            Foreground = ThemeBrushes.Get("Text.Primary"),
        }).ToList();
        var ok = new Button { Content = "Install", Style = (Style)FindResource("PatriotBlueButton"), Padding = new Thickness(18, 8, 18, 8), IsDefault = true };
        var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(18, 8, 18, 8), IsCancel = true };
        var win = NewDialog(BrandsCaption, 480, 200 + boxes.Count * 32);
        var picked = false;
        ok.Click += (_, _) =>
        {
            if (boxes.All(b => b.IsChecked != true))
            {
                LocBox.Show(win, "Choose at least one runner.", BrandsCaption, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            picked = true;
            win.Close();
        };
        var body = new List<UIElement> { Txt("Install Real Brands VI into:", 14, "Text.Heading") };
        body.AddRange(boxes);
        win.Content = DialogLayout(body, ok, cancel);
        win.ShowDialog();
        return picked ? installed.Where((_, i) => boxes[i].IsChecked == true).Select(r => (r.T, r.Dir)).ToList() : null;
    }

    private async void BrandsInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_brandsBusy || GameRunningFor(BrandsCaption)) return;
        if (BrandsAskRunners() is not { } chosen) return;
        await RunNewModAsync(BrandsCaption, b => { _brandsBusy = b; RefreshBrandsPanel(); }, async () =>
        {
            var latest = await BrandsLatestAsync();
            _brandsLatestTag = latest.Tag;
            await BrandsInstallIntoAsync(latest.Tag, latest.Url, chosen);
        });
    }

    private async void BrandsCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_brandsBusy) return;
        await RunNewModAsync(BrandsCaption, b => { _brandsBusy = b; RefreshBrandsPanel(); },
            async () => _brandsLatestTag = (await BrandsLatestAsync()).Tag);
    }

    private void BrandsGitHub_Click(object sender, RoutedEventArgs e) => ExternalLink.Open(BrandsPage);

    private async void BrandsDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_brandsBusy || GameRunningFor(BrandsCaption)) return;
        var rows = BrandsInstalledRows();
        if (rows.Count == 0) return;
        if (LocBox.Show("Remove Real Brands VI from: " + string.Join(", ", rows.Select(r => r.T.Runner.Title)) + "? VISE is kept.",
                BrandsCaption, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await RunNewModAsync(BrandsCaption, b => { _brandsBusy = b; RefreshBrandsPanel(); }, async () =>
        {
            var package = Directory.Exists(BrandsRoot)
                ? Directory.GetDirectories(BrandsRoot).OrderByDescending(Directory.GetCreationTimeUtc)
                    .Select(BrandsScriptFolder).FirstOrDefault(f => f != null)
                : null;
            if (package == null)
            {
                var latest = await BrandsLatestAsync();
                package = await BrandsPackageAsync(latest.Tag, latest.Url);
            }
            var kept = new List<string>();
            foreach (var (t, dir) in rows)
            {
                var code = await BrandsRunScriptAsync(package, dir, uninstall: true);
                _runnerLogs.Get(t.Runner.Id).Write($"[Real Brands VI] remove from {dir}: exit {code}");
                if (code != 0 || BrandsIn(dir)) kept.Add(t.Runner.Title);
            }
            if (kept.Count > 0)
                throw new InvalidOperationException("The mod is still installed for: " + string.Join(", ", kept));
        });
    }

    private async Task<ModUpdate?> CheckBrandsUpdate()
    {
        if (BrandsInstalledRows().Count == 0) return null;
        var (tag, url) = await BrandsLatestAsync();
        _brandsLatestTag = tag;
        var behind = BrandsInstalledRows().Where(r => !SameTag(BrandsVersion(r.Dir) ?? "?", tag)).ToList();
        return Behind(BrandsCaption, tag, behind.Select(r => r.T.Runner.Title), () => BrandsInstallIntoAsync(tag, url, behind));
    }
}
