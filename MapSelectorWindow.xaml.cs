using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GhostOverlay.Models;

namespace GhostOverlay;

public partial class MapSelectorWindow : Window
{
    private sealed record MapListItem(string MapId, string Label);

    private readonly IReadOnlyList<MapDefinition> _maps;
    private readonly string? _currentMapId;

    internal MapSelectorWindow(IReadOnlyList<MapDefinition> maps, string? currentMapId, bool canEndSurvey = false)
    {
        ArgumentNullException.ThrowIfNull(maps);
        _maps = maps;
        _currentMapId = currentMapId;
        InitializeComponent();
        Loaded += (_, _) => ClampToWorkArea();
        EndSurveyButton.Visibility = canEndSurvey ? Visibility.Visible : Visibility.Collapsed;
        ApplyFilter(string.Empty);
    }

    private void ClampToWorkArea()
    {
        Rect area = SystemParameters.WorkArea;
        MaxWidth = Math.Max(360, area.Width - 24);
        MaxHeight = Math.Max(400, area.Height - 24);
        bool offscreenTestPosition = Left < -5000 || Top < -5000;
        Width = Math.Min(Width, MaxWidth);
        Height = Math.Min(Height, MaxHeight);
        if (!offscreenTestPosition)
        {
            Left = area.Left + Math.Max(0, (area.Width - Width) / 2.0);
            Top = area.Top + Math.Max(0, (area.Height - Height) / 2.0);
        }
    }

    public string? SelectedMapId { get; private set; }

    public bool EndSurveyRequested { get; private set; }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        SearchHintText.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApplyFilter(SearchBox.Text);
    }

    private void ApplyFilter(string? query)
    {
        string term = (query ?? string.Empty).Trim();
        var items = new List<MapListItem>();
        foreach (MapDefinition map in _maps)
        {
            bool match = term.Length == 0 ||
                         map.Id.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                         map.NameZh.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                         map.NameEn.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                         (map.Aliases ?? new List<string>()).Any(alias => alias.Contains(term, StringComparison.OrdinalIgnoreCase));
            if (!match)
            {
                continue;
            }

            bool restricted = map.Id.EndsWith("_restricted", StringComparison.OrdinalIgnoreCase);
            string name = map.NameZh;
            if (restricted && !name.Contains("限制区域", StringComparison.Ordinal))
            {
                name += "（限制区域）";
            }
            string detail = map.AlternateLayouts.Count > 0
                ? $"{map.SizeZh} · {1 + map.AlternateLayouts.Count} 套入口方案，每套 7 件固定可能点"
                : $"{map.SizeZh} · {map.Floors.Count} 个楼层，共 7 件固定可能点";
            items.Add(new MapListItem(map.Id, name + "\n" + detail));
        }

        MapsList.ItemsSource = items;
        EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (items.Count == 0)
        {
            MapsList.SelectedIndex = -1;
            OkButton.IsEnabled = false;
            return;
        }

        MapListItem? selected = items.FirstOrDefault(item =>
            !string.IsNullOrWhiteSpace(_currentMapId) &&
            string.Equals(item.MapId, _currentMapId, StringComparison.OrdinalIgnoreCase)) ?? items[0];
        MapsList.SelectedItem = selected;
        OkButton.IsEnabled = true;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        OkButton.IsEnabled = MapsList.SelectedItem is MapListItem;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (MapsList.SelectedItem is MapListItem item)
        {
            SelectedMapId = item.MapId;
            DialogResult = true;
        }
    }

    private void OnEndSurvey(object sender, RoutedEventArgs e)
    {
        EndSurveyRequested = true;
        SelectedMapId = null;
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        SelectedMapId = null;
        DialogResult = false;
    }

    private void OnCloseWindowClick(object sender, RoutedEventArgs e)
    {
        SelectedMapId = null;
        DialogResult = false;
    }

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not Button)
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
}
