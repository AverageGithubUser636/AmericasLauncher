// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// Modern, compact, single-screen Game Settings dialog for Tequila (matching Suspect and Vodka Continued).
/// Edits start options in TequilaService state and graphics options in data\7952987A\settings.ini.
/// </summary>
public partial class MainWindow
{
    private void TequilaGameSettings_Click(object sender, RoutedEventArgs e) => ShowTequilaGameSettings();

    private void TequilaRuntime_Click(object sender, RoutedEventArgs e) => ShowTequilaRuntimeDialog();

    private void ShowTequilaGameSettings()
    {
        try { TequilaService.PrepareFolder(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { TequilaLog("ERROR: " + ex.Message); }

        var state = TequilaService.LoadState();
        var values = TequilaSettings.Load();
        var path = TequilaSettings.SettingsPath;

        static string Nice(string value) => value switch
        {
            "default" => "Default",
            "dlss" => "DLSS", "fsr" => "FSR", "xess" => "XeSS",
            "series-s" => "Series S", "series-x" => "Series X",
            "on" => "On", "off" => "Off", "boost" => "Boost",
            _ => value.Length > 0 && char.IsLetter(value[0]) ? char.ToUpperInvariant(value[0]) + value[1..] : value,
        };

        ComboBox Combo(string[] choices, string current)
        {
            var box = new ComboBox
            {
                Style = (Style)FindResource("ModernComboBox"),
                MinWidth = 195,
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            foreach (var c in choices) box.Items.Add(new ComboBoxItem { Content = Nice(c), Tag = c });
            var idx = Array.FindIndex(choices, c => string.Equals(c, current, StringComparison.OrdinalIgnoreCase));
            box.SelectedIndex = Math.Max(0, idx);
            return box;
        }
        static string Chosen(ComboBox box) => (string)((ComboBoxItem)box.SelectedItem).Tag;

        UIElement Row(string label, FrameworkElement control)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = ThemeBrushes.Get("Text.Body"),
                Margin = new Thickness(0, 0, 10, 0),
            });
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            return row;
        }

        Border Section(string title, string subtitle, UIElement content)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeBrushes.Get("Text.Heading"),
            });
            stack.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 11,
                Foreground = ThemeBrushes.Get("Text.Muted"),
                Margin = new Thickness(0, 1, 0, 6),
            });
            stack.Children.Add(content);
            return new Border
            {
                Background = ThemeBrushes.Get("Surface.Field"),
                BorderBrush = ThemeBrushes.Get("Border.Card"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 10),
                Child = stack,
            };
        }

        CheckBox Toggle(string text, bool isChecked) => new()
        {
            Content = text,
            IsChecked = isChecked,
            FontSize = 12.5,
            Foreground = ThemeBrushes.Get("Text.Body"),
            Margin = new Thickness(0, 3, 18, 3),
        };

        var consoleBox = Combo(["series-s", "series-x"], state.SeriesS ? "series-s" : "series-x");
        var resBox = Combo(TequilaSettings.Resolutions, state.Resolution);

        var combos = new Dictionary<string, ComboBox>();
        var leftStack = new StackPanel();
        leftStack.Children.Add(Row("Console", consoleBox));
        leftStack.Children.Add(Row("Resolution", resBox));

        var rightStack = new StackPanel();
        var fields = TequilaSettings.Fields;
        for (var i = 0; i < fields.Length; i++)
        {
            var f = fields[i];
            var box = Combo(f.Choices, values.GetValueOrDefault(f.Id, TequilaSettings.Default));
            combos[f.Id] = box;
            (i < 5 ? leftStack : rightStack).Children.Add(Row(f.Label, box));
        }

        var native = Toggle("Experimental: Native PC renderer", state.Native);
        native.ToolTip = "Makes a Windows version of the game from your copy. The first start needs 7.5 GB and can take half an hour or more.";
        var skipIntro = Toggle("Skip intro", state.SkipIntro);
        var vsync = Toggle("VSync", state.Vsync);
        var overlay = Toggle("Performance overlay", state.PerfOverlay);
        var trophies = Toggle("Trophies", state.Trophies);
        var weather = Toggle("Dynamic weather fix", state.WeatherFix);
        var ultimate = Toggle("DLC: Ultimate Edition", state.UltimateEdition);
        var viceCity = Toggle("DLC: Vice City Pack", state.ViceCityPack);

        var toggleWrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        foreach (var t in new[] { native, skipIntro, vsync, overlay, trophies, weather, ultimate, viceCity })
            toggleWrap.Children.Add(t);

        var cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftCard = Section("Display & Upscaling", "Console, resolution, upscaler and frame generation.", leftStack);
        var rightCard = Section("Performance & Picture", "Frame-rate cap, Reflex, window mode and effects.", rightStack);
        Grid.SetColumn(rightCard, 2);
        cols.Children.Add(leftCard);
        cols.Children.Add(rightCard);

        var featuresCard = Section("Start Options & DLC", "Native PC renderer, gameplay toggles, and DLC options (LARP_OWNED).", toggleWrap);

        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock
        {
            Text = "Tequila — Game Settings",
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrushes.Get("Text.Heading"),
        });
        header.Children.Add(new TextBlock
        {
            Text = path,
            FontSize = 11,
            Foreground = ThemeBrushes.Get("Text.Muted"),
            Margin = new Thickness(0, 2, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        var status = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11.5,
            Foreground = ThemeBrushes.Get("Text.Muted"),
            Text = "Changes apply the next time the game starts. You can change other settings in-game by pressing F10.",
        };

        var root = new StackPanel { Margin = new Thickness(18, 12, 18, 6) };
        root.Children.Add(header);
        root.Children.Add(cols);
        root.Children.Add(featuresCard);
        root.Children.Add(status);

        var heapBtn = new Button { Content = "Nvidia Shader Heap", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
        var openBtn = new Button { Content = "Open settings.ini", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
        var saveBtn = new Button { Content = "Save", Style = (Style)FindResource("PatriotBlueButton"), Padding = new Thickness(20, 7, 20, 7), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var closeBtn = new Button { Content = "Close", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(16, 7, 16, 7), IsCancel = true };

        var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(heapBtn, Dock.Left);
        DockPanel.SetDock(openBtn, Dock.Left);
        footer.Children.Add(heapBtn);
        footer.Children.Add(openBtn);
        DockPanel.SetDock(closeBtn, Dock.Right);
        DockPanel.SetDock(saveBtn, Dock.Right);
        footer.Children.Add(closeBtn);
        footer.Children.Add(saveBtn);

        var window = NewDialog("Tequila — Game Settings", 960, 620);
        window.SizeToContent = SizeToContent.Height;
        var outer = new DockPanel { Margin = new Thickness(18, 0, 18, 14) };
        DockPanel.SetDock(footer, Dock.Bottom);
        outer.Children.Add(footer);
        outer.Children.Add(root);
        window.Content = outer;

        heapBtn.Click += async (_, _) =>
        {
            heapBtn.IsEnabled = false;
            try { status.Text = await SetTequilaShaderHeapAsync(); }
            finally { heapBtn.IsEnabled = true; }
        };

        openBtn.Click += (_, _) =>
        {
            try
            {
                if (!File.Exists(path))
                {
                    status.Text = "settings.ini does not exist yet. Start Tequila once or click Save to create it.";
                    return;
                }
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
            }
            catch (Exception ex) { status.Text = "Could not open file: " + ex.Message; }
        };

        saveBtn.Click += (_, _) =>
        {
            try
            {
                var next = TequilaService.LoadState();
                next.SeriesS = Chosen(consoleBox) == "series-s";
                next.Resolution = Chosen(resBox);
                next.Native = native.IsChecked == true;
                next.SkipIntro = skipIntro.IsChecked == true;
                next.Vsync = vsync.IsChecked == true;
                next.PerfOverlay = overlay.IsChecked == true;
                next.Trophies = trophies.IsChecked == true;
                next.WeatherFix = weather.IsChecked == true;
                next.UltimateEdition = ultimate.IsChecked == true;
                next.ViceCityPack = viceCity.IsChecked == true;
                TequilaService.SaveState(next);

                var changes = new Dictionary<string, string>();
                foreach (var (id, box) in combos)
                {
                    var chosen = Chosen(box);
                    var before = values.GetValueOrDefault(id, TequilaSettings.Default);
                    if (chosen != before && !(chosen == TequilaSettings.Default && Array.IndexOf(Array.Find(TequilaSettings.Fields, f => f.Id == id)!.Choices, before) < 0))
                        changes[id] = chosen;
                }
                if (changes.Count > 0) TequilaSettings.Save(changes);
                status.Text = "Saved. The new settings apply the next time the game starts.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                status.Text = "Could not save: " + ex.Message;
            }
        };

        closeBtn.Click += (_, _) => window.Close();
        window.ShowDialog();
    }

    /// <summary>Runs tequila.exe's own nvprofile command, asking Windows for administrator rights when needed.</summary>
    private async Task<string> SetTequilaShaderHeapAsync()
    {
        if (!TequilaService.IsInstalled) return "Install Tequila first.";
        if (_tqRunning) return "Close the game before changing the NVIDIA shader heap.";
        try
        {
            var code = await ProcessRunner.RunAsync(TequilaService.EngineExe, "nvprofile",
                TequilaService.Dir, line => TequilaLog(line), CancellationToken.None);
            if (code == 0) return "NVIDIA shader heap updated.";
            var start = new ProcessStartInfo(TequilaService.EngineExe, "nvprofile")
            {
                WorkingDirectory = TequilaService.Dir,
                UseShellExecute = true,
                Verb = "runas",
            };
            using var proc = Process.Start(start);
            if (proc == null) return "Could not start tequila.exe.";
            await proc.WaitForExitAsync();
            return proc.ExitCode == 0 ? "NVIDIA shader heap updated." : $"nvprofile exited with code {proc.ExitCode}.";
        }
        catch (Exception ex)
        {
            return "Could not set NVIDIA shader heap: " + ex.Message;
        }
    }
}
