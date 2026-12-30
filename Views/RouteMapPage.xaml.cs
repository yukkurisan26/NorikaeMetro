using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using Windows.UI.Xaml.Shapes;
using NorikaeMetro.Models;
using NorikaeMetro.Services;

namespace NorikaeMetro.Views
{
    public sealed partial class RouteMapPage : Page
    {
        private string _selectedStationName;
        private bool _ready;

        private static readonly string[] DefaultTokyoLines = new[]
        {
            "JR山手線",
            "JR中央線",
            "JR京浜東北線",
            "東京メトロ銀座線",
            "東京メトロ丸ノ内線"
        };

        public RouteMapPage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility = AppViewBackButtonVisibility.Visible;

            await LoadTokyoHubMapAsync();
            await LoadPrefecturesAsync();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            SystemNavigationManager.GetForCurrentView().BackRequested -= OnBackRequested;
            base.OnNavigatedFrom(e);
        }

        private void OnBackRequested(object sender, BackRequestedEventArgs e)
        {
            if (StationPopup.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                StationPopup.Visibility = Visibility.Collapsed;
                return;
            }
            if (Frame.CanGoBack) { e.Handled = true; Frame.GoBack(); }
        }

        private async Task LoadPrefecturesAsync()
        {
            try
            {
                var prefs = await TransitService.GetPrefecturesAsync(null);
                PrefPicker.ItemsSource = prefs;
                int idx = prefs.IndexOf("東京都");
                PrefPicker.SelectedIndex = idx >= 0 ? idx : (prefs.Count > 0 ? 0 : -1);
                _ready = true;
                if (PrefPicker.SelectedItem is string p)
                    await LoadLinesAsync(p);
            }
            catch { }
        }

        private async Task LoadLinesAsync(string pref)
        {
            try
            {
                var lines = await TransitService.GetLinesByPrefectureAsync(pref);
                _ready = false;
                LinePicker.ItemsSource = lines;
                LinePicker.SelectedIndex = -1;
                _ready = true;
            }
            catch { }
        }

        private async void PrefPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_ready) return;
            if (PrefPicker.SelectedItem is string p)
                await LoadLinesAsync(p);
        }

        private async void LinePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_ready) return;
            string line = LinePicker.SelectedItem as string;
            if (string.IsNullOrEmpty(line)) return;
            BusyBar.Visibility = Visibility.Visible;
            try
            {
                var data = await TransitService.GetLineStationsAsync(line);
                RenderLines(new List<MapLineData> { data });
            }
            catch { }
            finally { BusyBar.Visibility = Visibility.Collapsed; }
        }

        private async void ShowTokyoHub_Click(object sender, RoutedEventArgs e)
        {
            await LoadTokyoHubMapAsync();
        }

        private async Task LoadTokyoHubMapAsync()
        {
            BusyBar.Visibility = Visibility.Visible;
            try
            {
                var tasks = DefaultTokyoLines.Select(l => TransitService.GetLineStationsAsync(l)).ToArray();
                var lines = await Task.WhenAll(tasks);
                RenderLines(lines.Where(l => l != null && l.Stations.Count > 0).ToList());
            }
            catch { }
            finally { BusyBar.Visibility = Visibility.Collapsed; }
        }

        private void RenderLines(List<MapLineData> lines)
        {
            MapCanvas.Children.Clear();
            var allStations = lines.SelectMany(l => l.Stations)
                .Where(s => s.Latitude > 0 && s.Longitude > 0).ToList();
            if (allStations.Count == 0) return;

            double minLon = allStations.Min(s => s.Longitude);
            double maxLon = allStations.Max(s => s.Longitude);
            double minLat = allStations.Min(s => s.Latitude);
            double maxLat = allStations.Max(s => s.Latitude);

            double pad = 90;
            double width = 900;
            double height = 900;
            double spanLon = Math.Max(0.01, maxLon - minLon);
            double spanLat = Math.Max(0.01, maxLat - minLat);

            // Preserve geographic aspect ratio (cos ~35 deg for Japan)
            double scaleX = (width - pad * 2) / (spanLon * 0.82);
            double scaleY = (height - pad * 2) / spanLat;
            double scale = Math.Min(scaleX, scaleY);
            double offX = (width - spanLon * 0.82 * scale) / 2.0;
            double offY = (height - spanLat * scale) / 2.0;

            Func<StationSuggestion, Windows.Foundation.Point> project = s => new Windows.Foundation.Point(
                offX + (s.Longitude - minLon) * 0.82 * scale,
                offY + (maxLat - s.Latitude) * scale);

            // 1. Draw colored railway lines
            foreach (var line in lines)
            {
                var valid = line.Stations.Where(s => s.Latitude > 0 && s.Longitude > 0).ToList();
                if (valid.Count < 2) continue;
                var poly = new Polyline
                {
                    Stroke = new SolidColorBrush(ParseHex(line.ColorHex)),
                    StrokeThickness = 6,
                    StrokeLineJoin = PenLineJoin.Round
                };
                foreach (var st in valid)
                    poly.Points.Add(project(st));
                if (line.IsLoop)
                    poly.Points.Add(project(valid[0]));
                MapCanvas.Children.Add(poly);
            }

            // 2. Draw interactive station dots + crisp labels (deduplicated by station name)
            var drawn = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in lines)
            {
                foreach (var st in line.Stations)
                {
                    if (st.Latitude <= 0 || st.Longitude <= 0 || !drawn.Add(st.Name)) continue;
                    var pt = project(st);

                    var btn = new Button
                    {
                        Background = new SolidColorBrush(Colors.Transparent),
                        BorderThickness = new Thickness(0),
                        Padding = new Thickness(2),
                        Tag = st.Name
                    };
                    var sp = new StackPanel { Orientation = Orientation.Horizontal };
                    sp.Children.Add(new Ellipse
                    {
                        Width = 12,
                        Height = 12,
                        Fill = new SolidColorBrush(Colors.White),
                        Stroke = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)),
                        StrokeThickness = 2
                    });
                    var labelBorder = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                        Padding = new Thickness(3, 0, 3, 0),
                        Margin = new Thickness(3, 0, 0, 0),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(140, 120, 120, 120)),
                        BorderThickness = new Thickness(0.5)
                    };
                    labelBorder.Child = new TextBlock
                    {
                        Text = st.Name,
                        Foreground = new SolidColorBrush(Color.FromArgb(255, 20, 20, 20)),
                        FontSize = 11,
                        FontWeight = Windows.UI.Text.FontWeights.SemiBold
                    };
                    sp.Children.Add(labelBorder);
                    btn.Content = sp;
                    btn.Click += StationDot_Click;

                    Canvas.SetLeft(btn, pt.X - 8);
                    Canvas.SetTop(btn, pt.Y - 12);
                    MapCanvas.Children.Add(btn);
                }
            }

            MapScroll.ChangeView(120, 120, 0.9f, true);
        }

        private void StationDot_Click(object sender, RoutedEventArgs e)
        {
            string name = (sender as Button)?.Tag as string;
            if (string.IsNullOrEmpty(name)) return;
            _selectedStationName = name;
            PopupStationName.Text = name;
            StationPopup.Visibility = Visibility.Visible;
        }

        private void PickFrom_Click(object sender, RoutedEventArgs e)
        {
            StationPopup.Visibility = Visibility.Collapsed;
            Frame.Navigate(typeof(MainPage), new MapPickResult { Role = "from", StationName = _selectedStationName });
        }

        private void PickTo_Click(object sender, RoutedEventArgs e)
        {
            StationPopup.Visibility = Visibility.Collapsed;
            Frame.Navigate(typeof(MainPage), new MapPickResult { Role = "to", StationName = _selectedStationName });
        }

        private void PickTimetable_Click(object sender, RoutedEventArgs e)
        {
            StationPopup.Visibility = Visibility.Collapsed;
            Frame.Navigate(typeof(TimetablePage), _selectedStationName);
        }

        private void ClosePopup_Click(object sender, RoutedEventArgs e) { StationPopup.Visibility = Visibility.Collapsed; }
        private void ZoomIn_Click(object sender, RoutedEventArgs e) { MapScroll.ChangeView(null, null, Math.Min(3.0f, MapScroll.ZoomFactor + 0.35f)); }
        private void ZoomOut_Click(object sender, RoutedEventArgs e) { MapScroll.ChangeView(null, null, Math.Max(0.5f, MapScroll.ZoomFactor - 0.35f)); }
        private void Back_Click(object sender, RoutedEventArgs e) { if (Frame.CanGoBack) Frame.GoBack(); }

        private static Color ParseHex(string hex)
        {
            try
            {
                string h = (hex ?? "#8CC63F").TrimStart('#');
                if (h.Length == 6)
                    return Color.FromArgb(255, Convert.ToByte(h.Substring(0, 2), 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16));
            }
            catch { }
            return Color.FromArgb(255, 140, 198, 63);
        }
    }
}
