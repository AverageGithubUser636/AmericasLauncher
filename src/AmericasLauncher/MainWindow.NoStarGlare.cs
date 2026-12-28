// SPDX-License-Identifier: GPL-2.0-only
using System.IO;
using System.Windows;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>No Star Glare (FeelFried): one VISE script, copied into the scripts folder next to vise_core.dll.</summary>
public partial class MainWindow
{
    private const string GlareCaption = "No Star Glare";
    private const string GlareFile = "no_star_glare.luau";
    // The script carries no version, so the installed release tag is kept beside vise_core.dll.
    private const string GlareVersionFile = "no_star_glare.version";
    private const string GlarePage = "https://github.com/FeelFried/No-star-glare-GTA6";
    private const string GlareLatestApi = "https://api.github.com/repos/FeelFried/No-star-glare-GTA6/releases/latest";

    private string? _glareLatestTag;
    private bool _glareBusy;

    private Task<(string Tag, string Url)> GlareLatestAsync() => ReadAssetReleaseAsync(GlareLatestApi,
        n => n.Equals(GlareFile, StringComparison.OrdinalIgnoreCase), GlareFile);

    private static bool GlareIn(string dir) => File.Exists(Path.Combine(dir, "scripts", GlareFile));

    private static string GlareVersion(string dir)
    {
        var file = Path.Combine(dir, GlareVersionFile);
        return File.Exists(file) ? File.ReadAllText(file).Trim() : "?";
    }

    private void RefreshGlarePanel()
    {
        if (GlareInstallButton == null) return;
        var rows = ViseRowsWhere(GlareIn);
        GlareInstallButton.IsEnabled = GlareCheckButton.IsEnabled = !_glareBusy;
        GlareDeleteButton.IsEnabled = !_glareBusy && rows.Count > 0;
        GlareRunnersText.Text = rows.Count == 0
            ? "Not installed for any runner."
            : "Installed for: " + string.Join(", ", rows.Select(r => $"{r.T.Runner.Title} ({GlareVersion(r.Dir)})"));
        GlareStatusText.Text = ModPanelStatus(_glareBusy, _glareLatestTag, rows.Select(r => GlareVersion(r.Dir)).ToList());
    }

    private void GlareBusy(bool busy)
    {
        _glareBusy = busy;
        RefreshGlarePanel();
    }

    private async Task GlareInstallIntoAsync(string tag, string url, List<(ViseTarget T, string Dir)> targets)
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await File.WriteAllBytesAsync(temp, await DownloadHttp.GetByteArrayAsync(url));
            await DownloadCheck.EnsureFileAsync(DownloadHttp, url, temp);
            foreach (var (t, dir) in targets)
            {
                Directory.CreateDirectory(Path.Combine(dir, "scripts"));
                File.Copy(temp, Path.Combine(dir, "scripts", GlareFile), overwrite: true);
                File.WriteAllText(Path.Combine(dir, GlareVersionFile), tag);
                _runnerLogs.Get(t.Runner.Id).Write($"[No Star Glare] installed {tag} into {dir}");
            }
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private async void GlareInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_glareBusy || GameRunningFor(GlareCaption)) return;
        if (ViseAskRunners(GlareCaption, GlareIn) is not { } chosen) return;
        await RunNewModAsync(GlareCaption, GlareBusy, async () =>
        {
            var latest = await GlareLatestAsync();
            _glareLatestTag = latest.Tag;
            await GlareInstallIntoAsync(latest.Tag, latest.Url, chosen);
        });
    }

    private async void GlareCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_glareBusy) return;
        await RunNewModAsync(GlareCaption, GlareBusy, async () => _glareLatestTag = (await GlareLatestAsync()).Tag);
    }

    private void GlareGitHub_Click(object sender, RoutedEventArgs e) => ExternalLink.Open(GlarePage);

    private async void GlareDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_glareBusy || GameRunningFor(GlareCaption)) return;
        var rows = ViseRowsWhere(GlareIn);
        if (rows.Count == 0) return;
        await RunNewModAsync(GlareCaption, GlareBusy, () =>
        {
            foreach (var (t, dir) in rows)
            {
                File.Delete(Path.Combine(dir, "scripts", GlareFile));
                File.Delete(Path.Combine(dir, GlareVersionFile));
                _runnerLogs.Get(t.Runner.Id).Write($"[No Star Glare] removed from {dir}");
            }
            return Task.CompletedTask;
        });
    }

    private async Task<ModUpdate?> CheckGlareUpdate()
    {
        if (ViseRowsWhere(GlareIn).Count == 0) return null;
        var (tag, url) = await GlareLatestAsync();
        _glareLatestTag = tag;
        var behind = ViseRowsWhere(GlareIn).Where(r => !SameTag(GlareVersion(r.Dir), tag)).ToList();
        return Behind(GlareCaption, tag, behind.Select(r => r.T.Runner.Title), () => GlareInstallIntoAsync(tag, url, behind));
    }
}
