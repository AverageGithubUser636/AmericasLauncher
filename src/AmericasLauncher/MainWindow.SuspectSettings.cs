// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// Modern Game Settings dialog for Suspect (Classic &amp; Native): edits the important keys in data\7952987A\settings.ini
/// while preserving all comments and untouched lines.
/// </summary>
public partial class MainWindow
{
    private void SuspectGameSettings_Click(object sender, RoutedEventArgs e) => ShowSuspectGameSettings();

    private static string SuspectSettingsPath(bool native)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var alt = Path.Combine(local, native ? "suspect-native" : "suspect-classic", "data", "7952987A", "settings.ini");
        if (File.Exists(alt)) return alt;
        var primary = Path.Combine(SuspectPackage.DirFor(native), "data", "7952987A", "settings.ini");
        if (File.Exists(primary)) return primary;
        return alt;
    }

    private static string? SuspectIniKey(string line)
    {
        var t = line.Trim();
        if (t.Length == 0 || t[0] is ';' or '#' or '[') return null;
        var eq = t.IndexOf('=');
        return eq <= 0 ? null : t[..eq].Trim();
    }

    private static Dictionary<string, string> LoadSuspectSettings(string path)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return map;
        foreach (var line in File.ReadAllLines(path))
        {
            if (SuspectIniKey(line) is not { } key) continue;
            var value = line[(line.IndexOf('=') + 1)..].Split(';', '#')[0].Trim();
            map[key] = value;
        }
        return map;
    }

    private static void SaveSuspectSettings(string path, IReadOnlyDictionary<string, string> changes)
    {
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string> { "[picture]" };
        var updated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < lines.Count; i++)
        {
            if (SuspectIniKey(lines[i]) is not { } key) continue;
            if (changes.TryGetValue(key, out var val))
            {
                lines[i] = $"{key} = {val}";
                updated.Add(key);
            }
        }
        foreach (var (key, val) in changes)
            if (!updated.Contains(key))
                lines.Add($"{key} = {val}");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n");
    }

    private void ShowSuspectGameSettings()
    {
        var native = SuspectIsNative;
        var path = SuspectSettingsPath(native);
        var values = LoadSuspectSettings(path);
        var edition = native ? "Native" : "Classic";

        static string Nice(string v) => v switch
        {
            "default" => "Default",
            "dlss" => "DLSS", "fsr" => "FSR", "dittosr" => "DittoSR", "mvfg" => "MVFG", "ditto" => "DittoSR",
            "unlimited" => "Unlimited",
            "boost" => "Boost",
            "on" => "On", "off" => "Off",
            _ => v.Length > 0 && char.IsLetter(v[0]) ? char.ToUpperInvariant(v[0]) + v[1..] : v,
        };

        ComboBox Combo(string[] choices, string current)
        {
            var box = new ComboBox
            {
                Style = (Style)FindResource("ModernComboBox"),
                MinWidth = 210,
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
            var row = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = ThemeBrushes.Get("Text.Body"),
                Margin = new Thickness(0, 0, 12, 0),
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
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeBrushes.Get("Text.Heading"),
            });
            stack.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 11.5,
                Foreground = ThemeBrushes.Get("Text.Muted"),
                Margin = new Thickness(0, 2, 0, 10),
            });
            stack.Children.Add(content);
            return new Border
            {
                Background = ThemeBrushes.Get("Surface.Field"),
                BorderBrush = ThemeBrushes.Get("Border.Card"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 12),
                Child = stack,
            };
        }

        CheckBox Toggle(string key, string label, bool defaultOn = false)
        {
            var raw = values.GetValueOrDefault(key, "default");
            var isChecked = raw.Equals("on", StringComparison.OrdinalIgnoreCase)
                            || (defaultOn && raw.Equals("default", StringComparison.OrdinalIgnoreCase));
            return new CheckBox
            {
                Content = label,
                IsChecked = isChecked,
                Tag = key,
                Foreground = ThemeBrushes.Get("Text.Body"),
                Margin = new Thickness(0, 4, 16, 4),
            };
        }

        string Get(string key) => values.GetValueOrDefault(key, "default");

        var comboSpecs = new (string Key, string Label, string[] Choices)[]
        {
            ("language", "Language", new[] { "default", "en", "de", "fr", "pl", "tr", "zh-CN", "zh-TW", "es", "pt-BR", "ru", "it", "cs" }),
            ("resolution", "Resolution", new[] { "default", "3840x2160", "5120x1440", "3440x1440", "2560x1440", "1920x1080", "1664x936", "1280x720" }),
            ("frame_rate", "Frame-rate cap", new[] { "default", "30", "40", "60", "120", "144", "240", "unlimited" }),
            ("upscaler", "Upscaler", new[] { "default", "off", "dlss", "fsr", "dittosr" }),
            ("upscaler_mode", "Upscaler mode", new[] { "default", "native", "ultra quality", "quality", "balanced", "performance", "ultra performance" }),
            ("upscaler_sharpening", "Sharpening", new[] { "default", "off", "0.1", "0.2", "0.3", "0.4", "0.5", "0.6", "0.7", "0.8", "0.9", "1" }),
            ("frame_generation", "Frame generation", new[] { "default", "off", "2x", "3x", "4x", "5x", "6x" }),
            ("frame_generator", "Frame generator", new[] { "default", "dlss", "fsr", "mvfg", "ditto" }),
            ("reflex", "NVIDIA Reflex", new[] { "default", "off", "on", "boost" }),
            ("frame_warp", "NVIDIA Frame Warp", new[] { "default", "off", "on" }),
            ("texture_detail", "Texture detail", new[] { "default", "full", "1 level down", "2 levels down" }),
            ("crowd_density", "Crowd density", new[] { "default", "0%", "10%", "25%", "40%", "50%", "65%", "75%", "85%", "100%", "125%", "150%" }),
            ("traffic_density", "Traffic density", new[] { "default", "0%", "10%", "25%", "40%", "50%", "65%", "75%", "85%", "100%", "125%", "150%" }),
            ("draw_distance", "Draw distance", new[] { "default", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%", "125%", "150%" }),
        };

        var combos = new Dictionary<string, ComboBox>();
        var displayStack = new StackPanel();
        var perfStack = new StackPanel();
        for (var i = 0; i < comboSpecs.Length; i++)
        {
            var (key, label, choices) = comboSpecs[i];
            var box = Combo(choices, Get(key));
            combos[key] = box;
            (i < 8 ? displayStack : perfStack).Children.Add(Row(label, box));
        }

        var toggles = new[]
        {
            Toggle("nvapi_cvv", "NVAPI CPU-Visible VRAM (CVV)"),
            Toggle("first_person", "First-person view (F7)"),
            Toggle("motion_blur", "Motion blur"),
            Toggle("vignette", "Vignette"),
            Toggle("aim_vignette", "Aim vignette"),
            Toggle("depth_of_field", "Depth of field"),
            Toggle("lens_flare", "Lens flare"),
            Toggle("heat_haze", "Heat haze"),
            Toggle("dark_edges", "Dark edges"),
            Toggle("screen_overlay", "Screen overlay"),
        };
        var toggleWrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        foreach (var t in toggles) toggleWrap.Children.Add(t);

        var cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftCard = Section("Display & Upscaling", "Resolution, frame pacing, upscaler and frame generation.", displayStack);
        var rightCard = Section("Latency & World", "Reflex, Frame Warp, texture detail and draw distances.", perfStack);
        Grid.SetColumn(rightCard, 2);
        cols.Children.Add(leftCard);
        cols.Children.Add(rightCard);

        var effectsCard = Section("Post-Processing & Features", "Toggle camera effects and Suspect Native options. Menu style is changed in-game (F10).", toggleWrap);

        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        header.Children.Add(new TextBlock
        {
            Text = $"Suspect {edition} — Game Settings",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrushes.Get("Text.Heading"),
        });
        header.Children.Add(new TextBlock
        {
            Text = path,
            FontSize = 11.5,
            Foreground = ThemeBrushes.Get("Text.Muted"),
            Margin = new Thickness(0, 3, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        var status = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Foreground = ThemeBrushes.Get("Text.Muted"),
            Text = "Changes are written to settings.ini. Most apply live in-game; resolution and CVV apply on next start.",
        };

        var root = new StackPanel { Margin = new Thickness(20, 18, 20, 10) };
        root.Children.Add(header);
        root.Children.Add(cols);
        root.Children.Add(effectsCard);
        root.Children.Add(status);

        var openBtn = new Button { Content = "Open settings.ini", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
        var saveBtn = new Button { Content = "Save", Style = (Style)FindResource("PatriotBlueButton"), Padding = new Thickness(20, 7, 20, 7), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var closeBtn = new Button { Content = "Close", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(16, 7, 16, 7), IsCancel = true };

        var window = NewDialog($"Suspect {edition} — Game Settings", 900, 680);
        window.Content = DialogLayout(new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, openBtn, saveBtn, closeBtn);

        openBtn.Click += (_, _) =>
        {
            try
            {
                if (!File.Exists(path))
                {
                    status.Text = "settings.ini does not exist yet. Start Suspect once or click Save to create it.";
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
                var changes = new Dictionary<string, string>();
                foreach (var (key, box) in combos)
                    changes[key] = Chosen(box);
                foreach (var t in toggles)
                    changes[(string)t.Tag] = t.IsChecked == true ? "on" : "off";
                SaveSuspectSettings(path, changes);
                status.Text = $"Saved to {path}.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                status.Text = "Could not save: " + ex.Message;
            }
        };

        closeBtn.Click += (_, _) => window.Close();
        window.ShowDialog();
    }
}
