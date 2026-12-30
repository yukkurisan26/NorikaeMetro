using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using NorikaeMetro.Models;
using NorikaeMetro.Services;

namespace NorikaeMetro.Views
{
    public sealed partial class TimetablePage : Page
    {
        private string _stationId;
        private TimetableDirection _selectedDir;
        private int _dayKind = 1;
        private List<TimetableDirection> _directions = new List<TimetableDirection>();

        public TimetablePage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility = AppViewBackButtonVisibility.Visible;

            var dt = DateTime.Now.DayOfWeek;
            _dayKind = dt == DayOfWeek.Sunday ? 4 : (dt == DayOfWeek.Saturday ? 2 : 1);
            UpdateDayButtons();

            string param = e.Parameter as string;
            if (!string.IsNullOrWhiteSpace(param))
            {
                if (param.AllCharsDigit())
                    await LoadDirectionsAsync(param, "");
                else
                {
                    QueryBox.Text = param;
                    await SearchStationsAsync(param);
                }
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            SystemNavigationManager.GetForCurrentView().BackRequested -= OnBackRequested;
            base.OnNavigatedFrom(e);
        }

        private void OnBackRequested(object sender, BackRequestedEventArgs e)
        {
            if (Frame.CanGoBack) { e.Handled = true; Frame.GoBack(); }
        }

        private async void SearchStation_Click(object sender, RoutedEventArgs e)
        {
            await SearchStationsAsync(QueryBox.Text.Trim());
        }

        private async Task SearchStationsAsync(string q)
        {
            StatusMsg.Text = "";
            if (string.IsNullOrEmpty(q)) { StatusMsg.Text = "駅名を入力してください。"; return; }
            BusyBar.Visibility = Visibility.Visible;
            try
            {
                var list = await TransitService.SearchTimetableStationsAsync(q);
                if (list.Count == 0)
                {
                    StatusMsg.Text = "該当する駅が見つかりませんでした。";
                    return;
                }
                StationList.ItemsSource = list;
                StationList.Visibility = Visibility.Visible;
                DirectionList.Visibility = Visibility.Collapsed;
                TimetableScroll.Visibility = Visibility.Collapsed;
                DayTabsGrid.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex) { StatusMsg.Text = "取得に失敗しました: " + ex.Message; }
            finally { BusyBar.Visibility = Visibility.Collapsed; }
        }

        private async void StationList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var s = e.ClickedItem as StationSuggestion;
            if (s == null) return;
            await LoadDirectionsAsync(s.StationCode, s.Name);
        }

        private async Task LoadDirectionsAsync(string stationId, string displayName)
        {
            _stationId = stationId;
            StatusMsg.Text = "";
            BusyBar.Visibility = Visibility.Visible;
            try
            {
                _directions = await TransitService.GetStationDirectionsAsync(stationId);
                if (_directions.Count == 0)
                {
                    StatusMsg.Text = "路線一覧を取得できませんでした。";
                    return;
                }
                StationTitle.Text = !string.IsNullOrEmpty(_directions[0].StationName) ? _directions[0].StationName : displayName;
                LineSubtitle.Text = "路線・方面を選択してください";
                DirectionList.ItemsSource = _directions;
                StationList.Visibility = Visibility.Collapsed;
                DirectionList.Visibility = Visibility.Visible;
                TimetableScroll.Visibility = Visibility.Collapsed;
                DayTabsGrid.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex) { StatusMsg.Text = "路線取得に失敗しました: " + ex.Message; }
            finally { BusyBar.Visibility = Visibility.Collapsed; }
        }

        private async void DirectionList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var d = e.ClickedItem as TimetableDirection;
            if (d == null) return;
            _selectedDir = d;
            await LoadTimetableAsync();
        }

        private async Task LoadTimetableAsync()
        {
            if (_selectedDir == null) return;
            StatusMsg.Text = "";
            BusyBar.Visibility = Visibility.Visible;
            try
            {
                var res = await TransitService.GetTimetableAsync(_selectedDir.StationId, _selectedDir.GroupId, _dayKind);
                StationTitle.Text = !string.IsNullOrEmpty(res.StationName) ? res.StationName : _selectedDir.StationName;
                LineSubtitle.Text = res.RailName + " " + res.DirectionName + "方面";
                RenderTimetable(res);
                StationList.Visibility = Visibility.Collapsed;
                DirectionList.Visibility = Visibility.Collapsed;
                DayTabsGrid.Visibility = Visibility.Visible;
                TimetableScroll.Visibility = Visibility.Visible;
                UpdateDayButtons();
            }
            catch (Exception ex) { StatusMsg.Text = "時刻表の取得に失敗しました: " + ex.Message; }
            finally { BusyBar.Visibility = Visibility.Collapsed; }
        }

        private void RenderTimetable(TimetableResult res)
        {
            TimetablePanel.Children.Clear();
            int nowHour = DateTime.Now.Hour;
            FrameworkElement scrollTarget = null;

            foreach (var h in res.Hours)
            {
                if (h.Departures.Count == 0) continue;

                // Lime-green hour badge (matches 2013 screenshot 1!)
                var hourBadge = new Border
                {
                    Background = new SolidColorBrush(h.Hour == nowHour ? Color.FromArgb(255, 140, 198, 63) : Color.FromArgb(255, 58, 84, 28)),
                    Width = 44,
                    Height = 36,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 12, 0, 6)
                };
                hourBadge.Child = new TextBlock
                {
                    Text = h.Hour.ToString("00"),
                    Foreground = new SolidColorBrush(Colors.White),
                    FontSize = 18,
                    FontWeight = Windows.UI.Text.FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                TimetablePanel.Children.Add(hourBadge);
                if (h.Hour == nowHour && scrollTarget == null) scrollTarget = hourBadge;

                foreach (var dep in h.Departures)
                {
                    var row = new Grid { Padding = new Thickness(0, 8, 0, 8), BorderBrush = new SolidColorBrush(Color.FromArgb(255, 42, 42, 42)), BorderThickness = new Thickness(0, 0, 0, 1) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    row.Children.Add(new TextBlock
                    {
                        Text = dep.TimeText,
                        Foreground = new SolidColorBrush(Colors.White),
                        FontSize = 20,
                        FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center
                    });

                    var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    var top = new StackPanel { Orientation = Orientation.Horizontal };
                    top.Children.Add(new TextBlock
                    {
                        Text = dep.KindName,
                        Foreground = new SolidColorBrush(ParseHex(dep.KindColorHex)),
                        FontSize = 13,
                        FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                        Margin = new Thickness(0, 0, 8, 0)
                    });
                    if (dep.IsFirstStation)
                    {
                        var firstBadge = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 80, 80, 80)), Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(0, 0, 6, 0) };
                        firstBadge.Child = new TextBlock { Text = "始発", Foreground = new SolidColorBrush(Colors.White), FontSize = 10 };
                        top.Children.Add(firstBadge);
                    }
                    if (!string.IsNullOrEmpty(dep.TrackText))
                        top.Children.Add(new TextBlock { Text = dep.TrackText, Foreground = new SolidColorBrush(Color.FromArgb(255, 170, 170, 170)), FontSize = 12 });
                    right.Children.Add(top);

                    string line2 = (string.IsNullOrEmpty(dep.TrainName) ? "" : dep.TrainName + " ") + (dep.Destination ?? "");
                    if (!string.IsNullOrWhiteSpace(line2))
                        right.Children.Add(new TextBlock { Text = line2.Trim(), Foreground = new SolidColorBrush(Color.FromArgb(255, 220, 220, 220)), FontSize = 13 });

                    Grid.SetColumn(right, 1);
                    row.Children.Add(right);
                    TimetablePanel.Children.Add(row);
                }
            }

            if (scrollTarget != null)
            {
                _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                {
                    try { scrollTarget.StartBringIntoView(); } catch { }
                });
            }
        }

        private void UpdateDayButtons()
        {
            WeekdayBtn.Foreground = new SolidColorBrush(_dayKind == 1 ? Colors.White : Color.FromArgb(255, 102, 102, 102));
            SatBtn.Foreground = new SolidColorBrush(_dayKind == 2 ? Colors.White : Color.FromArgb(255, 102, 102, 102));
            HolidayBtn.Foreground = new SolidColorBrush(_dayKind == 4 ? Colors.White : Color.FromArgb(255, 102, 102, 102));
        }

        private async void DayKind_Click(object sender, RoutedEventArgs e)
        {
            int k;
            if (int.TryParse((sender as Button)?.Tag as string, out k))
            {
                _dayKind = k;
                UpdateDayButtons();
                await LoadTimetableAsync();
            }
        }

        private void ShowDirections_Click(object sender, RoutedEventArgs e)
        {
            TimetableScroll.Visibility = Visibility.Collapsed;
            DayTabsGrid.Visibility = Visibility.Collapsed;
            DirectionList.Visibility = Visibility.Visible;
        }

        private void Back_Click(object sender, RoutedEventArgs e) { if (Frame.CanGoBack) Frame.GoBack(); }
        private void Home_Click(object sender, RoutedEventArgs e) { Frame.Navigate(typeof(MainPage)); }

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

    internal static class StringExtensions
    {
        public static bool AllCharsDigit(this string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (!char.IsDigit(c)) return false;
            return true;
        }
    }
}
