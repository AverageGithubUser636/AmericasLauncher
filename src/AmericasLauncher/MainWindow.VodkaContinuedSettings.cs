// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AmericasLauncher.Models;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// Modern, compact, single-screen Game Settings dialog for Vodka Continued (styled like Suspect Game Settings).
/// Shows only the important settings.ini options plus Resolution, Native PC renderer, Skip intro, and DLC toggles.
/// </summary>
public partial class MainWindow
{
    private const string VcUltimateId = "9PN4LLBR8RCH";
    private const string VcViceCityId = "9PLVSSH8849X";

    private (bool Ultimate, bool ViceCity) ReadVodkaContinuedDlc(RunnerProfile profile)
    {
        var raw = _launchStore.Get(profile.Id)?.Env?.GetValueOrDefault("LARP_OWNED") ?? "";
        return (raw.Contains(VcUltimateId, StringComparison.OrdinalIgnoreCase),
                raw.Contains(VcViceCityId, StringComparison.OrdinalIgnoreCase));
    }

    private string? SaveVodkaContinuedDlc(RunnerProfile profile, bool ultimate, bool viceCity)
    {
        var options = _launchStore.Get(profile.Id);
        var env = new Dictionary<string, string>(options?.Env ?? new(), StringComparer.OrdinalIgnoreCase);
        var ids = new List<string>();
        if (ultimate) ids.Add(VcUltimateId);
        if (viceCity) ids.Add(VcViceCityId);
        if (ids.Count > 0) env["LARP_OWNED"] = string.Join(",", ids);
        else env.Remove("LARP_OWNED");
        _launchStore.Set(profile.Id, new RunnerLaunchOptions { Env = env, ExtraArgs = options?.ExtraArgs ?? "" });
        return _launchStore.Save();
    }

    private void ShowVodkaContinuedGameSettings(RunnerProfile profile, string path, Action<string> log)
    {
        var text = File.Exists(path) ? File.ReadAllText(path) : "";
        var (hasUltimate, hasViceCity) = ReadVodkaContinuedDlc(profile);
        var hasSkipIntro = VodkaArgs(_launchStore.Get(profile.Id)?.ExtraArgs ?? "").Contains(VodkaSkipIntroArg);

        static string Nice(string v) => v switch
        {
            "default" => "Default",
            "ultrawide" => "Ultrawide (native)",
            "dlss" => "DLSS", "fsr" => "FSR", "xess" => "XeSS",
            "rcas" => "RCAS", "cas" => "CAS",
            "on" => "On", "off" => "Off",
            "boost" => "Boost",
            _ => v.Length > 0 && char.IsLetter(v[0]) ? char.ToUpperInvariant(v[0]) + v[1..] : v,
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

        CheckBox Toggle(string key, string label, bool? forceChecked = null)
        {
            var isChecked = forceChecked ?? (ReadGameValue(text, key)?.Equals("on", StringComparison.OrdinalIgnoreCase) == true);
            return new CheckBox
            {
                Content = label,
                IsChecked = isChecked,
                Tag = key,
                FontSize = 12.5,
                Foreground = ThemeBrushes.Get("Text.Body"),
                Margin = new Thickness(0, 3, 18, 3),
            };
        }

        // Left card: Display & Upscaling
        var resChoices = VodkaResolutions.Select(r => r.Tag).ToArray();
        var currentRes = _config.Resolution.GetValueOrDefault(profile.Id, "default");
        var resBox = Combo(resChoices, currentRes);

        var leftSpecs = new (string Key, string Label, string[] Choices)[]
        {
            ("display_mode", "Window mode", ["default", "borderless", "windowed"]),
            ("frame_rate", "Frame-rate cap", ["default", "20", "30", "40", "60"]),
            ("upscaler", "Upscaler", ["default", "off", "dlss", "fsr", "xess"]),
            ("upscaler_mode", "Upscaler mode", ["default", "native", "ultra quality", "quality", "balanced", "performance", "ultra performance"]),
            ("upscaler_sharpening", "Sharpening", ["default", "off", "0.1", "0.2", "0.3", "0.4", "0.5", "0.6", "0.7", "0.8", "0.9", "1"]),
            ("frame_generation", "Frame generation", ["default", "off", "2x", "3x", "4x"]),
            ("frame_generator", "Frame generator", ["default", "dlss", "fsr", "xess"]),
        };

        var rightSpecs = new (string Key, string Label, string[] Choices)[]
        {
            ("reflex", "NVIDIA Reflex", ["default", "off", "on", "boost"]),
            ("ray_reconstruction", "Ray Reconstruction", ["default", "off", "on"]),
            ("neural_rendering", "Neural Rendering (DLSS 5)", ["default", "off", "on"]),
            ("frame_warp", "Reflex 2 Frame Warp", ["default", "off", "on"]),
            ("texture_detail", "Texture detail", ["default", "full", "1 level down", "2 levels down"]),
            ("draw_scale", "Draw distance", ["default", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%", "125%", "150%"]),
            ("crowd_density", "Crowd density", ["default", "0%", "10%", "25%", "40%", "50%", "65%", "75%", "85%", "100%", "125%", "150%"]),
            ("traffic_density", "Traffic density", ["default", "0%", "10%", "25%", "40%", "50%", "65%", "75%", "85%", "100%", "125%", "150%"]),
        };

        var combos = new Dictionary<string, ComboBox>();
        var displayStack = new StackPanel();
        displayStack.Children.Add(Row("Resolution", resBox));
        foreach (var (key, label, choices) in leftSpecs)
        {
            var box = Combo(choices, ReadGameValue(text, key) ?? "default");
            combos[key] = box;
            displayStack.Children.Add(Row(label, box));
        }

        var perfStack = new StackPanel();
        foreach (var (key, label, choices) in rightSpecs)
        {
            var box = Combo(choices, ReadGameValue(text, key) ?? "default");
            combos[key] = box;
            perfStack.Children.Add(Row(label, box));
        }

        var skipIntroBox = Toggle("_skip_intro", "Skip intro", hasSkipIntro);
        var dlcUltimate = Toggle("_dlc_ultimate", "DLC: Ultimate Edition", hasUltimate);
        var dlcViceCity = Toggle("_dlc_vicecity", "DLC: Vice City Pack", hasViceCity);

        var iniToggles = new[]
        {
            Toggle("hdr", "HDR10"),
            Toggle("first_person", "First-person view"),
            Toggle("motion_blur", "Motion blur"),
            Toggle("depth_of_field", "Depth of field"),
            Toggle("vignette", "Vignette"),
            Toggle("aim_vignette", "Aim vignette"),
            Toggle("dark_edges", "Dark screen edges"),
            Toggle("heat_haze", "Heat haze"),
        };

        var toggleWrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        toggleWrap.Children.Add(VodkaContinuedNativeBox(profile));
        toggleWrap.Children.Add(skipIntroBox);
        foreach (var t in iniToggles) toggleWrap.Children.Add(t);
        toggleWrap.Children.Add(dlcUltimate);
        toggleWrap.Children.Add(dlcViceCity);

        var cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftCard = Section("Display & Upscaling", "Resolution, window mode, frame pacing, upscaler and frame generation.", displayStack);
        var rightCard = Section("Latency, Ray Tracing & World", "Reflex, Ray Reconstruction, DLSS 5, textures and draw distances.", perfStack);
        Grid.SetColumn(rightCard, 2);
        cols.Children.Add(leftCard);
        cols.Children.Add(rightCard);

        var effectsCard = Section("Features, Post-Processing & DLC", "Native PC renderer, effects, Skip intro, and DLC toggles (LARP_OWNED).", toggleWrap);

        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock
        {
            Text = "Vodka Continued — Game Settings",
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
            Text = "Changes apply to settings.ini. Resolution, Native PC renderer, Skip intro and DLC apply on next start. You can change other settings in-game by pressing F10.",
        };

        var root = new StackPanel { Margin = new Thickness(18, 12, 18, 6) };
        root.Children.Add(header);
        root.Children.Add(cols);
        root.Children.Add(effectsCard);
        root.Children.Add(status);

        var openBtn = new Button { Content = "Open settings.ini", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
        var saveBtn = new Button { Content = "Save", Style = (Style)FindResource("PatriotBlueButton"), Padding = new Thickness(20, 7, 20, 7), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var closeBtn = new Button { Content = "Close", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(16, 7, 16, 7), IsCancel = true };

        var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(openBtn, Dock.Left);
        footer.Children.Add(openBtn);
        DockPanel.SetDock(closeBtn, Dock.Right);
        DockPanel.SetDock(saveBtn, Dock.Right);
        footer.Children.Add(closeBtn);
        footer.Children.Add(saveBtn);

        var window = NewDialog("Vodka Continued — Game Settings", 960, 640);
        window.SizeToContent = SizeToContent.Height;
        var outer = new DockPanel { Margin = new Thickness(18, 0, 18, 14) };
        DockPanel.SetDock(footer, Dock.Bottom);
        outer.Children.Add(footer);
        outer.Children.Add(root);
        window.Content = outer;

        openBtn.Click += (_, _) =>
        {
            try
            {
                if (!File.Exists(path))
                {
                    status.Text = "settings.ini does not exist yet. Start Vodka Continued once first.";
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
                _config.Resolution[profile.Id] = Chosen(resBox);
                _configService.Save(_config);
                SetVodkaSkipIntro(profile, skipIntroBox.IsChecked == true);
                var dlcErr = SaveVodkaContinuedDlc(profile, dlcUltimate.IsChecked == true, dlcViceCity.IsChecked == true);

                foreach (var (key, box) in combos)
                    WriteGameValue(path, key, Chosen(box));
                foreach (var t in iniToggles)
                    WriteGameValue(path, (string)t.Tag, t.IsChecked == true ? "on" : "off");

                log("Saved Vodka Continued game settings.");
                status.Text = dlcErr == null
                    ? $"Saved settings and DLC options to {path}."
                    : $"Saved settings.ini, but DLC options could not be saved: {dlcErr}";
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
