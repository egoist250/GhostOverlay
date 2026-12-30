using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GhostOverlay.Models;
using GhostOverlay.Services;

namespace GhostOverlay;

public partial class SettingsWindow : Window
{
    private static readonly Brush HintBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x8E, 0xA4, 0xA8)));
    private static readonly Brush ErrorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0xA4, 0x9D)));

    private readonly Action<UserSettings>? _onPreviewSettings;
    private readonly Action? _onResetPanelPositions;
    private bool _suppressScaleEvents = true;

    internal SettingsWindow(UserSettings currentSettings, Action<UserSettings>? onPreviewSettings = null, Action? onResetPanelPositions = null)
    {
        ArgumentNullException.ThrowIfNull(currentSettings);
        _onPreviewSettings = onPreviewSettings;
        _onResetPanelPositions = onResetPanelPositions;
        InitializeComponent();
        if (_onResetPanelPositions == null)
        {
            ResetPanelPositionsButton.Visibility = Visibility.Collapsed;
        }

        LoadSettingsToControls(currentSettings);
        _suppressScaleEvents = false;
        Loaded += (_, _) => ClampToWorkArea();
    }

    private void OnResetPanelPositions(object sender, RoutedEventArgs e)
    {
        _onResetPanelPositions?.Invoke();
    }

    private void ClampToWorkArea()
    {
        Rect area = SystemParameters.WorkArea;
        double maxWidth = Math.Max(MinWidth, area.Width - 24);
        double maxHeight = Math.Max(MinHeight, area.Height - 24);
        MaxWidth = maxWidth;
        MaxHeight = maxHeight;
        bool offscreenTestPosition = Left < -5000 || Top < -5000;
        Width = Math.Min(Width, maxWidth);
        Height = Math.Min(Height, maxHeight);
        if (!offscreenTestPosition)
        {
            Left = area.Left + Math.Max(0, (area.Width - Width) / 2.0);
            Top = area.Top + Math.Max(0, (area.Height - Height) / 2.0);
        }
    }

    /// <summary>保存成功后的新设置；取消或关闭时为 null。</summary>
    internal UserSettings? ResultSettings { get; private set; }

    /// <summary>供测试/调用方核对当前控件组合出的设置草稿（不校验快捷键文本）。</summary>
    internal UserSettings BuildPreviewSettings() => BuildCandidateFromControls();

    private void LoadSettingsToControls(UserSettings settings)
    {
        _suppressScaleEvents = true;
        try
        {
            MapPanelBox.Text = settings.Shortcuts.MapPanel;
            GhostQueryBox.Text = settings.Shortcuts.GhostQuery;
            NextFloorBox.Text = settings.Shortcuts.NextFloor;
            PauseResumeBox.Text = settings.Shortcuts.PauseResume;
            ManualMapSelectBox.Text = settings.Shortcuts.ManualMapSelect;
            ManualEndBox.Text = settings.Shortcuts.ManualEndRound;

            ToggleModeRadio.IsChecked = settings.MapPanelMode == MapPanelActivationMode.Toggle;
            HoldModeRadio.IsChecked = settings.MapPanelMode == MapPanelActivationMode.Hold;

            LinkScaleCheckBox.IsChecked = settings.LinkPanelScale;
            double ui = ToSliderValue(settings.UiScalePercent);
            double map = ToSliderValue(settings.MapPanelScalePercent);
            double ghost = ToSliderValue(settings.GhostPanelScalePercent);
            UiScaleSlider.Value = ui;
            MapScaleSlider.Value = settings.LinkPanelScale ? ui : map;
            GhostScaleSlider.Value = settings.LinkPanelScale ? ui : ghost;
            RememberSettingsCheckBox.IsChecked = settings.RememberSettings;
            UpdateScalePresentation();
        }
        finally
        {
            _suppressScaleEvents = false;
        }
    }

    private static double ToSliderValue(double fractionPercent)
    {
        double clamped = UiScale.Snap(fractionPercent) * 100.0;
        double snapped = Math.Round(clamped / 5.0) * 5.0;
        return Math.Clamp(snapped, 40.0, 120.0);
    }

    private void UpdateScalePresentation()
    {
        bool linked = LinkScaleCheckBox.IsChecked == true;
        MapScaleSlider.IsEnabled = !linked;
        GhostScaleSlider.IsEnabled = !linked;
        UiScaleValueText.Text = UiScale.Format(UiScaleSlider.Value / 100.0);
        MapScaleValueText.Text = UiScale.Format(MapScaleSlider.Value / 100.0);
        GhostScaleValueText.Text = UiScale.Format(GhostScaleSlider.Value / 100.0);
    }

    private void OnScaleChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressScaleEvents || UiScaleValueText == null || MapScaleValueText == null || GhostScaleValueText == null)
        {
            return;
        }

        _suppressScaleEvents = true;
        try
        {
            bool linked = LinkScaleCheckBox.IsChecked == true;
            if (ReferenceEquals(sender, UiScaleSlider))
            {
                MapScaleSlider.Value = UiScaleSlider.Value;
                GhostScaleSlider.Value = UiScaleSlider.Value;
            }
            else if (linked)
            {
                double value = sender is Slider slider ? slider.Value : UiScaleSlider.Value;
                UiScaleSlider.Value = value;
                MapScaleSlider.Value = value;
                GhostScaleSlider.Value = value;
            }

            UpdateScalePresentation();
        }
        finally
        {
            _suppressScaleEvents = false;
        }

        FooterHintText.Foreground = HintBrush;
        FooterHintText.Text = "界面大小预览已实时应用；点击“保存设置”后生效。";
        RaisePreview();
    }

    private void OnLinkChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressScaleEvents || UiScaleValueText == null)
        {
            return;
        }

        _suppressScaleEvents = true;
        try
        {
            if (LinkScaleCheckBox.IsChecked == true)
            {
                MapScaleSlider.Value = UiScaleSlider.Value;
                GhostScaleSlider.Value = UiScaleSlider.Value;
            }

            UpdateScalePresentation();
        }
        finally
        {
            _suppressScaleEvents = false;
        }

        FooterHintText.Foreground = HintBrush;
        FooterHintText.Text = LinkScaleCheckBox.IsChecked == true
            ? "地图与鬼魂面板已恢复联动。"
            : "已取消联动，可分别拖动地图/鬼魂面板大小滑块微调。";
        RaisePreview();
    }

    private void OnResetUiDefaults(object sender, RoutedEventArgs e)
    {
        _suppressScaleEvents = true;
        try
        {
            LinkScaleCheckBox.IsChecked = true;
            UiScaleSlider.Value = 50.0;
            MapScaleSlider.Value = 50.0;
            GhostScaleSlider.Value = 50.0;
            UpdateScalePresentation();
        }
        finally
        {
            _suppressScaleEvents = false;
        }

        FooterHintText.Foreground = HintBrush;
        FooterHintText.Text = "已恢复默认界面大小 50%（两面板联动）；点击“保存设置”生效。";
        RaisePreview();
    }

    private void OnResetAllDefaults(object sender, RoutedEventArgs e)
    {
        LoadSettingsToControls(UserSettings.CreateDefault());
        FooterHintText.Foreground = HintBrush;
        FooterHintText.Text = "已填入全部默认值；点击“保存设置”后生效。";
        RaisePreview();
    }

    private void RaisePreview()
    {
        if (_onPreviewSettings != null)
        {
            _onPreviewSettings(BuildCandidateFromControls());
        }
    }

    private UserSettings BuildCandidateFromControls()
    {
        bool linked = LinkScaleCheckBox.IsChecked == true;
        double ui = UiScale.Snap(UiScaleSlider.Value / 100.0);
        double map = linked ? ui : UiScale.Snap(MapScaleSlider.Value / 100.0);
        double ghost = linked ? ui : UiScale.Snap(GhostScaleSlider.Value / 100.0);
        return new UserSettings
        {
            Shortcuts = new ShortcutSettings
            {
                MapPanel = MapPanelBox.Text,
                GhostQuery = GhostQueryBox.Text,
                NextFloor = NextFloorBox.Text,
                PauseResume = PauseResumeBox.Text,
                ManualMapSelect = ManualMapSelectBox.Text,
                ManualEndRound = ManualEndBox.Text,
            },
            MapPanelMode = HoldModeRadio.IsChecked == true ? MapPanelActivationMode.Hold : MapPanelActivationMode.Toggle,
            UiScalePercent = ui,
            LinkPanelScale = linked,
            MapPanelScalePercent = map,
            GhostPanelScalePercent = ghost,
            RememberSettings = RememberSettingsCheckBox.IsChecked == true,
        };
    }

    private void ShortcutBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box)
        {
            return;
        }

        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsModifierKey(key))
        {
            return;
        }

        if (!TryMapKeyToToken(key, out string token))
        {
            FooterHintText.Foreground = ErrorBrush;
            FooterHintText.Text = $"不支持的按键：{key}，请改用功能键、字母、数字或方向键。";
            return;
        }

        var parts = new List<string>();
        ModifierKeys modifiers = Keyboard.Modifiers;
        if ((modifiers & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((modifiers & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((modifiers & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((modifiers & ModifierKeys.Windows) != 0) parts.Add("Win");
        parts.Add(token);
        box.Text = string.Join("+", parts);
        FooterHintText.Foreground = HintBrush;
        FooterHintText.Text = string.Empty;
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        ResultSettings = null;
        DialogResult = false;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        UserSettings candidate = BuildCandidateFromControls();
        SettingsValidationResult result = SettingsValidator.Validate(candidate);
        if (!result.IsValid || result.Settings == null)
        {
            ShowValidationErrors(result.Errors);
            return;
        }

        ResultSettings = result.Settings;
        DialogResult = true;
    }

    private void ShowValidationErrors(IReadOnlyList<string> errors)
    {
        FooterHintText.Foreground = ErrorBrush;
        FooterHintText.Text = "设置未保存：" + string.Join("；", errors);
    }

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    private static bool IsModifierKey(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private static bool TryMapKeyToToken(Key key, out string token)
    {
        token = string.Empty;
        if (key is >= Key.F1 and <= Key.F24)
        {
            token = "F" + ((int)key - (int)Key.F1 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }

        if (key is >= Key.A and <= Key.Z)
        {
            token = key.ToString();
            return true;
        }

        if (key is >= Key.D0 and <= Key.D9)
        {
            token = ((int)key - (int)Key.D0).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }

        if (key is >= Key.NumPad0 and <= Key.NumPad9)
        {
            token = "Numpad" + ((int)key - (int)Key.NumPad0).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }

        token = key switch
        {
            Key.Space => "Space",
            Key.Tab => "Tab",
            Key.Return => "Enter",
            Key.Escape => "Esc",
            Key.Back => "Backspace",
            Key.Insert => "Insert",
            Key.Delete => "Delete",
            Key.Home => "Home",
            Key.End => "End",
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            Key.Up => "Up",
            Key.Down => "Down",
            Key.Left => "Left",
            Key.Right => "Right",
            Key.Pause => "Pause",
            Key.PrintScreen => "PrintScreen",
            Key.Scroll => "ScrollLock",
            Key.CapsLock => "CapsLock",
            Key.NumLock => "NumLock",
            Key.Add => "NumpadAdd",
            Key.Subtract => "NumpadSubtract",
            Key.Multiply => "NumpadMultiply",
            Key.Divide => "NumpadDivide",
            Key.Decimal => "NumpadDecimal",
            _ => string.Empty,
        };
        return token.Length > 0;
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
