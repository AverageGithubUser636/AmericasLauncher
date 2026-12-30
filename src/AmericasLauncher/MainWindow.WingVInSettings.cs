// SPDX-License-Identifier: GPL-2.0-only
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using AmericasLauncher.Services;

namespace AmericasLauncher;

/// <summary>
/// Modern tabbed Game Settings dialog for WingVIn (%LOCALAPPDATA%\wingvin\config.toml).
/// Organizes the most useful settings into Display, Graphics, Quality of Life, Advanced Graphics, and General &amp; System.
/// </summary>
public partial class MainWindow
{
    private void WingVInGameSettings_Click(object sender, RoutedEventArgs e)
    {
        if (!WingVInService.IsInstalled)
        {
            LocBox.Show("Install WingVIn first.", "WingVIn — Game Settings", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (ResolveWingVInGameFolder() is { } gameFolder)
        {
            try { WingVInService.WriteGameDir(gameFolder); } catch { }
        }

        var values = WingVInService.ReadConfig();
        string GetStr(string sec, string key, string fallback) =>
            values.TryGetValue((sec, key), out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;
        bool GetBool(string sec, string key, bool fallback) =>
            values.TryGetValue((sec, key), out var v)
                ? (string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || v == "1")
                : fallback;

        var pending = new List<Func<(string Section, string Key, string RawTomlValue)>>();

        UIElement MakeComboRow(string label, string sec, string key, (string Value, string Label)[] items, string fallback, string? tip = null)
        {
            var current = GetStr(sec, key, fallback);
            var box = new ComboBox
            {
                Width = 220,
                Height = 32,
                DisplayMemberPath = "Label",
                SelectedValuePath = "Value",
                ItemsSource = items.Select(i => new { i.Value, i.Label }).ToList(),
                ToolTip = tip
            };
            var match = items.FirstOrDefault(i => string.Equals(i.Value, current, StringComparison.OrdinalIgnoreCase));
            box.SelectedValue = match.Value ?? fallback;
            pending.Add(() => (sec, key, $"\"{(string)(box.SelectedValue ?? fallback)}\""));
            return SettingsRow(label, box, tip);
        }

        UIElement MakeIntComboRow(string label, string sec, string key, (string Value, string Label)[] items, string fallback, string? tip = null)
        {
            var current = GetStr(sec, key, fallback);
            var box = new ComboBox
            {
                Width = 220,
                Height = 32,
                DisplayMemberPath = "Label",
                SelectedValuePath = "Value",
                ItemsSource = items.Select(i => new { i.Value, i.Label }).ToList(),
                ToolTip = tip
            };
            var match = items.FirstOrDefault(i => string.Equals(i.Value, current, StringComparison.OrdinalIgnoreCase));
            box.SelectedValue = match.Value ?? fallback;
            pending.Add(() => (sec, key, (string)(box.SelectedValue ?? fallback)));
            return SettingsRow(label, box, tip);
        }

        UIElement MakeCheckRow(string label, string sec, string key, bool fallback, string? tip = null)
        {
            var cb = new CheckBox
            {
                Content = label,
                IsChecked = GetBool(sec, key, fallback),
                Foreground = ThemeBrushes.Get("Text.Primary"),
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 10),
                ToolTip = tip
            };
            pending.Add(() => (sec, key, cb.IsChecked == true ? "true" : "false"));
            return cb;
        }

        UIElement MakeTextRow(string label, string sec, string key, string fallback, string? tip = null)
        {
            var tb = new TextBox
            {
                Text = GetStr(sec, key, fallback),
                Width = 220,
                Height = 32,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(8, 0, 8, 0),
                ToolTip = tip
            };
            pending.Add(() =>
            {
                var text = tb.Text.Trim();
                if (text.Length == 0) text = fallback;
                return (sec, key, $"\"{text.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"");
            });
            return SettingsRow(label, tb, tip);
        }

        UIElement SettingsRow(string label, FrameworkElement control, string? tip)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBlock
            {
                Text = label,
                FontSize = 13,
                Foreground = ThemeBrushes.Get("Text.Body"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0),
                TextWrapping = TextWrapping.Wrap,
                ToolTip = tip
            };
            Grid.SetColumn(control, 1);
            grid.Children.Add(tb);
            grid.Children.Add(control);
            return grid;
        }

        Border MakeCard(string title, string subtitle, IEnumerable<UIElement> children)
        {
            var stack = new StackPanel();
            var heading = Txt(title, 14, "Text.Heading");
            heading.FontWeight = FontWeights.SemiBold;
            stack.Children.Add(heading);
            var sub = Txt(subtitle, 12, "Text.Muted");
            sub.Margin = new Thickness(0, 2, 0, 12);
            sub.TextWrapping = TextWrapping.Wrap;
            stack.Children.Add(sub);
            foreach (var c in children) stack.Children.Add(c);
            return new Border
            {
                Background = ThemeBrushes.Get("Surface.Inset"),
                BorderBrush = ThemeBrushes.Get("Border.Divider"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 14, 18, 10),
                Margin = new Thickness(0, 0, 12, 12),
                Child = stack
            };
        }

        Grid TwoColumn(UIElement left, UIElement right)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(left, 0);
            Grid.SetColumn(right, 1);
            grid.Children.Add(left);
            grid.Children.Add(right);
            return grid;
        }

        // ── Tab 1: Display ──
        var displayTab = TwoColumn(
            MakeCard("Screen & Window", "Resolution, fullscreen mode, aspect ratio and VSync.",
            [
                MakeTextRow("Output resolution", "display", "output", "monitor", "e.g. monitor, 1920x1080, 2560x1440, 3840x2160"),
                MakeComboRow("Aspect ratio", "display", "aspect_ratio",
                [
                    ("auto", "Match Monitor"), ("16:9", "16:9"), ("16:10", "16:10"),
                    ("21:9", "21:9"), ("32:9", "32:9")
                ], "auto"),
                MakeCheckRow("Fullscreen (borderless)", "display", "fullscreen", true),
                MakeCheckRow("VSync", "display", "vsync", false, "Stops tearing; adds some input lag."),
            ]),
            MakeCard("Pacing & Overlay", "Frame pacing, menu FPS cap, Anti-Lag 2 and performance HUD.",
            [
                MakeComboRow("Frame start", "display", "frame_start",
                [
                    ("anti_lag", "AMD Anti-Lag 2"), ("present_timed", "Present Timed"), ("off", "Off")
                ], "anti_lag"),
                MakeIntComboRow("Frame latency", "display", "frame_latency",
                [
                    ("1", "1 (Lowest latency)"), ("2", "2 (Smoother pipelining)")
                ], "1"),
                MakeComboRow("Menu frame rate cap", "display", "menu_frame_rate",
                [
                    ("off", "Off (Unlimited)"), ("60", "60 FPS"), ("30", "30 FPS")
                ], "off"),
                MakeComboRow("Anti-aliasing", "display", "anti_aliasing",
                [
                    ("taa2", "TAA 2"), ("taa", "TAA"), ("off", "Off")
                ], "taa2"),
                MakeComboRow("Performance HUD (F3)", "display", "perf_hud",
                [
                    ("off", "Off"), ("mini", "Mini"), ("fps", "FPS"), ("frame", "Frame"), ("full", "Full"), ("ultra", "Ultra")
                ], "off"),
                MakeComboRow("HUD corner", "display", "perf_hud_corner",
                [
                    ("top_left", "Top Left"), ("top_middle", "Top Middle"), ("top_right", "Top Right"),
                    ("bottom_left", "Bottom Left"), ("bottom_middle", "Bottom Middle"), ("bottom_right", "Bottom Right")
                ], "top_left"),
            ])
        );

        // ── Tab 2: Graphics ──
        var graphicsTab = TwoColumn(
            MakeCard("Upscaling & Frame Generation", "FSR 4 / FSR 3, XeFG and neural rendering options.",
            [
                MakeComboRow("Upscaler", "display", "upscaler",
                [
                    ("title", "Title Default"), ("fsr4", "AMD FSR 4"), ("fsr3", "AMD FSR 3"), ("off", "Off")
                ], "title"),
                MakeComboRow("Upscaler quality", "display", "upscaler_quality",
                [
                    ("native", "Native AA"), ("ultra_quality", "Ultra Quality"), ("quality", "Quality"),
                    ("balanced", "Balanced"), ("performance", "Performance"), ("ultra_performance", "Ultra Performance")
                ], "quality"),
                MakeComboRow("Frame generation", "display", "frame_generation",
                [
                    ("off", "Off"), ("fsr", "AMD FSR"), ("xefg", "Intel XeFG"),
                    ("lite", "DLSS Lite"), ("full", "DLSS Full")
                ], "off"),
                MakeComboRow("Texture detail", "display", "texture_detail",
                [
                    ("full", "100% (Full)"), ("half", "50% (Half)"), ("quarter", "25% (Quarter)")
                ], "full"),
                MakeCheckRow("Neural rendering (DLSSNR-AMD)", "display", "neural_rendering", false, "RDNA 3/4 only; requires setup files."),
                MakeCheckRow("Frame generation guard", "display", "frame_generation_guard", false),
            ]),
            MakeCard("Ray Tracing & Reflections", "Ray-traced lighting, reflections and regeneration.",
            [
                MakeComboRow("Ray tracing", "display", "ray_tracing",
                [
                    ("on", "On"), ("off", "Minimal (experimental)"), ("custom", "Custom")
                ], "on"),
                MakeComboRow("Ray tracing quality", "display", "ray_tracing_quality",
                [
                    ("console", "Console"), ("high", "High"), ("ultra", "Ultra")
                ], "console"),
                MakeCheckRow("Ray-traced reflections", "display", "ray_traced_reflections", true),
                MakeCheckRow("Ray-traced lighting", "display", "ray_traced_lighting", true),
                MakeCheckRow("Full reflections", "display", "full_reflections", false),
                MakeCheckRow("Ray regeneration", "display", "ray_regeneration", false),
                MakeCheckRow("Planar car mirrors", "display", "planar_car_mirrors", false, "Draw car mirrors directly with the mirror pass."),
            ])
        );

        // ── Tab 3: Quality of Life ──
        var qolTab = TwoColumn(
            MakeCard("Startup & Gameplay", "Skip intros, fast boot options and gameplay conveniences.",
            [
                MakeComboRow("Skip videos", "title", "skip_bink",
                [
                    ("intro", "Intro only"), ("off", "Off"), ("not_looping", "Non-looping"), ("all", "All videos")
                ], "intro"),
                MakeCheckRow("Skip Press Play (load newest save)", "title", "skip_press_play", true),
                MakeCheckRow("Show WingVIn splash screen", "title", "splash", true),
                MakeCheckRow("WingVIn page in pause menu", "title", "menu", true),
                MakeCheckRow("Achievement popups", "title", "achievement_popups", true),
                MakeCheckRow("Enable add-ons / DLC entitlement", "title", "add_ons", true, "Reports store add-ons as owned."),
            ]),
            MakeCard("World & Extras", "Optional enhancements and Discord Rich Presence.",
            [
                MakeCheckRow("First-person mode", "title", "first_person", true),
                MakeCheckRow("Free-roam rain", "title", "free_roam_rain", false),
                MakeCheckRow("Phone extras", "title", "phone_extras", false),
                MakeCheckRow("Fast simulation", "title", "fast_simulation", false),
                MakeCheckRow("Discord Rich Presence", "discord", "status", false),
                MakeCheckRow("Discord: show mission", "discord", "mission", true),
                MakeCheckRow("Discord: show location", "discord", "location", true),
                MakeCheckRow("Discord: show elapsed time", "discord", "elapsed", true),
            ])
        );

        // ── Tab 4: Advanced Graphics ──
        var advTab = TwoColumn(
            MakeCard("Post-Processing & Atmosphere", "Camera effects, clouds, fog, rain and colour grading.",
            [
                MakeCheckRow("Vignette & colour gradient", "display", "vignette", true),
                MakeCheckRow("Depth of field", "display", "depth_of_field", true),
                MakeCheckRow("Heat haze", "display", "heat_haze", true),
                MakeCheckRow("Clearer rain", "display", "clearer_rain", false),
                MakeCheckRow("Softer highlights", "display", "softer_highlights", false),
                MakeCheckRow("Detailed clouds", "display", "detailed_clouds", false),
                MakeCheckRow("Remove warm colour filter", "display", "colour_filter", false),
                MakeComboRow("Fog smoothing", "display", "fog_smoothing",
                [
                    ("filter", "Filter (Default)"), ("full", "Full"), ("off", "Off")
                ], "filter"),
            ]),
            MakeCard("Shaders, Water & Detail", "Fine-grained rendering quality and shader replacements.",
            [
                MakeComboRow("Fast shaders", "display", "fast_shaders",
                [
                    ("auto", "Auto"), ("true", "On (All compatible)"), ("false", "Off")
                ], "auto"),
                MakeComboRow("Small objects culling", "display", "small_objects",
                [
                    ("default", "Default"), ("fewer", "Fewer"), ("fewest", "Fewest")
                ], "default"),
                MakeCheckRow("Water reflection filter", "display", "water_filter", true),
                MakeCheckRow("Stronger water reflections", "display", "stronger_water_reflections", false),
                MakeCheckRow("Realistic window glass", "display", "window_glass", false),
                MakeCheckRow("Smooth reflection shadows", "display", "smooth_reflection_shadows", false),
                MakeCheckRow("Sharp reflection shadows", "display", "sharp_reflection_shadows", false),
                MakeCheckRow("Radiance cache", "display", "radiance_cache", false),
            ])
        );

        // ── Tab 5: General & System ──
        var generalTab = TwoColumn(
            MakeCard("Console, Shaders & GPU", "Console target, shader precompilation and AMD options.",
            [
                MakeComboRow("Console profile", "title", "console",
                [
                    ("series-x", "Xbox Series X"), ("series-s", "Xbox Series S (lower VRAM)")
                ], "series-x"),
                MakeComboRow("Precompile shaders", "run", "precompile",
                [
                    ("all", "All shaders"), ("smart", "Essential shaders first"), ("first", "Previously used"), ("off", "Off")
                ], "all"),
                MakeCheckRow("Memory compression (Radeon RX 9000)", "driver", "memory_compression", true),
                MakeCheckRow("Refresh slots (frame gen)", "display", "refresh_slots", true),
                MakeCheckRow("XeFG async compute", "display", "xefg_async", true),
                MakeCheckRow("Frame catch-up", "display", "frame_catch_up", true),
            ]),
            MakeCard("Audio & Input", "Sound output, keyboard/mouse and controller support.",
            [
                MakeCheckRow("Mute audio", "audio", "mute", false),
                MakeCheckRow("DualSense speaker", "audio", "controller_speaker", true),
                MakeCheckRow("Keyboard & mouse enabled", "input", "keyboard_mouse", true),
                MakeCheckRow("Keyboard input for mods", "input", "keyboard_to_title", false),
                MakeCheckRow("Mouse capture for mods", "input", "mouse_capture", false),
                MakeCheckRow("Steam Controller HD haptics", "input", "steam_haptics", true),
            ])
        );

        var pages = new (string Label, UIElement Content)[]
        {
            ("Display", displayTab),
            ("Graphics", graphicsTab),
            ("Quality of Life", qolTab),
            ("Advanced Graphics", advTab),
            ("General & System", generalTab),
        };

        var tabBar = new WrapPanel { Margin = new Thickness(0, 12, 0, 14) };
        var contentHost = new ContentControl();
        var tabButtons = new List<ToggleButton>();

        void SelectTab(int index)
        {
            for (var i = 0; i < tabButtons.Count; i++)
            {
                var active = i == index;
                tabButtons[i].IsChecked = active;
                tabButtons[i].Background = ThemeBrushes.Get(active ? "Accent.Red" : "Surface.Input");
                tabButtons[i].Foreground = ThemeBrushes.Get(active ? "Text.OnAccent" : "Text.Body");
            }
            contentHost.Content = pages[index].Content;
        }

        for (var i = 0; i < pages.Length; i++)
        {
            var idx = i;
            var btn = new ToggleButton
            {
                Content = pages[i].Label,
                Padding = new Thickness(16, 7, 16, 7),
                Margin = new Thickness(0, 0, 8, 6),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btn.Click += (_, _) => SelectTab(idx);
            tabButtons.Add(btn);
            tabBar.Children.Add(btn);
        }
        SelectTab(0);

        var win = NewDialog("WingVIn — Game Settings", 980, 620);
        win.SizeToContent = SizeToContent.Height;
        win.MaxHeight = 760;

        var statusText = Txt("Changes apply on the next launch. You can also adjust settings in-game from the WingVIn pause menu page.", 12, "Text.Muted");
        statusText.Margin = new Thickness(0, 6, 0, 0);

        var openBtn = new Button
        {
            Content = "Open config.toml",
            Style = (Style)FindResource("SecondaryButton"),
            Padding = new Thickness(14, 7, 14, 7),
            Margin = new Thickness(0, 0, 8, 0)
        };
        openBtn.Click += (_, _) => OpenWingVInConfig();

        var saveBtn = new Button
        {
            Content = "Save",
            Style = (Style)FindResource("PatriotBlueButton"),
            Padding = new Thickness(20, 7, 20, 7),
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        saveBtn.Click += (_, _) =>
        {
            try
            {
                var updates = pending.Select(p => p()).ToList();
                WingVInService.WriteConfig(updates);
                statusText.Text = "Saved to config.toml. You can also adjust settings in-game from the WingVIn pause menu page.";
                statusText.Foreground = ThemeBrushes.Get("Status.Success");
            }
            catch (Exception ex)
            {
                statusText.Text = "Failed to save config.toml: " + ex.Message;
                statusText.Foreground = ThemeBrushes.Get("Status.DangerMuted");
            }
        };

        var closeBtn = new Button
        {
            Content = "Close",
            Style = (Style)FindResource("SecondaryButton"),
            Padding = new Thickness(16, 7, 16, 7),
            IsCancel = true
        };

        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var leftFooter = new StackPanel { Orientation = Orientation.Horizontal };
        leftFooter.Children.Add(openBtn);
        DockPanel.SetDock(leftFooter, Dock.Left);
        var rightFooter = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        rightFooter.Children.Add(saveBtn);
        rightFooter.Children.Add(closeBtn);
        DockPanel.SetDock(rightFooter, Dock.Right);
        footer.Children.Add(leftFooter);
        footer.Children.Add(rightFooter);

        var header = new StackPanel();
        var titleText = Txt("WingVIn — Game Settings", 20, "Text.Heading");
        titleText.FontWeight = FontWeights.Bold;
        header.Children.Add(titleText);
        var pathText = Txt(WingVInService.ConfigPath, 11.5, "Text.Muted");
        pathText.Margin = new Thickness(0, 2, 0, 0);
        header.Children.Add(pathText);

        var root = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
        root.Children.Add(header);
        root.Children.Add(tabBar);
        root.Children.Add(new ScrollViewer
        {
            Content = contentHost,
            MaxHeight = 460,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        });
        root.Children.Add(statusText);
        root.Children.Add(footer);
        win.Content = root;
        win.ShowDialog();
    }
}
