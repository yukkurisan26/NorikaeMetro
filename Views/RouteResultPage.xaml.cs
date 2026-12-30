using System;
using System.Collections.Generic;
using System.Linq;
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
    public sealed class RouteResultArgs
    {
        public RouteSearchQuery Query { get; set; }
        public List<TransitRoute> Routes { get; set; }
    }

    public sealed partial class RouteResultPage : Page
    {
        private RouteSearchQuery _query;
        private bool _starred;

        public RouteResultPage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility = AppViewBackButtonVisibility.Visible;

            var args = e.Parameter as RouteResultArgs;
            if (args == null || args.Routes == null) return;
            _query = args.Query;
            HeaderTitle.Text = _query != null ? _query.SummaryLine : "ルート検索結果";

            RoutePivot.Items.Clear();
            foreach (var r in args.Routes)
            {
                var item = new PivotItem
                {
                    Header = "ルート" + r.Index,
                    Margin = new Thickness(12, 4, 12, 0),
                    Content = BuildRouteView(r)
                };
                RoutePivot.Items.Add(item);
            }

            if (_query != null)
            {
                var saved = await BookmarkStore.LoadAsync();
                _starred = saved.Any(x => x.IsBookmark && x.From == _query.From && x.To == _query.To && (x.Via ?? "") == (_query.Via ?? ""));
                UpdateStarUI();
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

        private UIElement BuildRouteView(TransitRoute route)
        {
            var root = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };

            // Dark Summary Card (2013 WP7 style)
            var sumBorder = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 31, 31, 31)), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 0, 14) };
            var sumGrid = new Grid();
            sumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sumLeft = new StackPanel();
            sumLeft.Children.Add(new TextBlock { Text = route.TimeRange, Foreground = new SolidColorBrush(Colors.White), FontSize = 24, FontWeight = Windows.UI.Text.FontWeights.SemiLight });
            var meta = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            meta.Children.Add(new TextBlock { Text = route.TotalTime ?? "", Foreground = new SolidColorBrush(Color.FromArgb(255, 220, 220, 220)), FontSize = 14, Margin = new Thickness(0, 0, 14, 0) });
            meta.Children.Add(new TextBlock { Text = route.TransferLabel, Foreground = new SolidColorBrush(Color.FromArgb(255, 220, 220, 220)), FontSize = 14, Margin = new Thickness(0, 0, 14, 0) });
            meta.Children.Add(new TextBlock { Text = route.PriceLabel, Foreground = new SolidColorBrush(Color.FromArgb(255, 140, 198, 63)), FontSize = 15, FontWeight = Windows.UI.Text.FontWeights.SemiBold });
            sumLeft.Children.Add(meta);
            sumGrid.Children.Add(sumLeft);

            if (!string.IsNullOrEmpty(route.BadgesText))
            {
                var badge = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 70, 70, 70)), Padding = new Thickness(6, 2, 6, 2), VerticalAlignment = VerticalAlignment.Top };
                badge.Child = new TextBlock { Text = route.BadgesText, Foreground = new SolidColorBrush(Colors.White), FontSize = 12, FontWeight = Windows.UI.Text.FontWeights.Bold };
                Grid.SetColumn(badge, 1);
                sumGrid.Children.Add(badge);
            }
            sumBorder.Child = sumGrid;
            root.Children.Add(sumBorder);

            // Legs Timeline
            for (int i = 0; i < route.Legs.Count; i++)
            {
                var leg = route.Legs[i];
                var lineBrush = new SolidColorBrush(ParseHex(leg.LineColorHex));

                // Station row
                var stGrid = new Grid { Margin = new Thickness(0, 2, 0, 0) };
                stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                stGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var timeTb = new TextBlock { Text = leg.TimeText ?? "", Foreground = new SolidColorBrush(Colors.White), FontSize = 13, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                stGrid.Children.Add(timeTb);

                var dot = new Ellipse { Width = 14, Height = 14, Fill = leg.IsFirst ? new SolidColorBrush(Color.FromArgb(255, 0, 149, 217)) : (leg.IsLast ? new SolidColorBrush(Color.FromArgb(255, 230, 0, 126)) : new SolidColorBrush(Colors.White)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(dot, 1);
                stGrid.Children.Add(dot);

                var stName = new TextBlock { Text = leg.StationName, Foreground = new SolidColorBrush(Colors.White), FontSize = 20, FontWeight = Windows.UI.Text.FontWeights.SemiLight, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(stName, 2);
                stGrid.Children.Add(stName);

                if (!string.IsNullOrEmpty(leg.StationCode))
                {
                    var infoBtn = new Button { Content = "時刻", FontSize = 11, Padding = new Thickness(8, 3, 8, 3), Background = new SolidColorBrush(Color.FromArgb(255, 36, 36, 36)), Foreground = new SolidColorBrush(Color.FromArgb(255, 200, 200, 200)), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(255, 90, 90, 90)), VerticalAlignment = VerticalAlignment.Center, Tag = leg.StationCode };
                    infoBtn.Click += StationTimetable_Click;
                    Grid.SetColumn(infoBtn, 3);
                    stGrid.Children.Add(infoBtn);
                }
                root.Children.Add(stGrid);

                // Transit segment (skip after final destination)
                if (!leg.IsLast)
                {
                    var segGrid = new Grid { Margin = new Thickness(0, 0, 0, 0) };
                    segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                    segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                    segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var durTb = new TextBlock { Text = leg.DurationText ?? "", Foreground = new SolidColorBrush(Color.FromArgb(255, 160, 160, 160)), FontSize = 11, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                    segGrid.Children.Add(durTb);

                    var bar = new Rectangle { Width = leg.IsWalk ? 3 : 6, Fill = lineBrush, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 2), MinHeight = 46 };
                    Grid.SetColumn(bar, 1);
                    segGrid.Children.Add(bar);

                    var detail = new StackPanel { Margin = new Thickness(6, 8, 0, 8) };
                    detail.Children.Add(new TextBlock { Text = leg.RailName, Foreground = new SolidColorBrush(Color.FromArgb(255, 240, 240, 240)), FontSize = 15, FontWeight = Windows.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                    var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
                    if (!string.IsNullOrEmpty(leg.PlatformText))
                        sub.Children.Add(new TextBlock { Text = leg.PlatformText, Foreground = new SolidColorBrush(Color.FromArgb(255, 140, 198, 63)), FontSize = 12, Margin = new Thickness(0, 0, 10, 0) });
                    if (!string.IsNullOrEmpty(leg.PriceText))
                        sub.Children.Add(new TextBlock { Text = leg.PriceText, Foreground = new SolidColorBrush(Color.FromArgb(255, 190, 190, 190)), FontSize = 12 });
                    detail.Children.Add(sub);

                    if (leg.Stops.Count > 0)
                    {
                        var stopsPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
                        foreach (var stop in leg.Stops)
                            stopsPanel.Children.Add(new TextBlock { Text = (stop.Time ?? "") + "  " + stop.Name, Foreground = new SolidColorBrush(Color.FromArgb(255, 150, 150, 150)), FontSize = 12 });
                        var toggle = new Button { Content = "途中停車駅 (" + leg.Stops.Count + "駅) ▼", FontSize = 11, Background = new SolidColorBrush(Colors.Transparent), Foreground = new SolidColorBrush(Color.FromArgb(255, 0, 149, 217)), BorderThickness = new Thickness(0), Padding = new Thickness(0, 4, 0, 0), Tag = stopsPanel };
                        toggle.Click += (s, ev) =>
                        {
                            var b = s as Button;
                            var p = b?.Tag as StackPanel;
                            if (p == null) return;
                            p.Visibility = p.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                            b.Content = "途中停車駅 (" + leg.Stops.Count + "駅) " + (p.Visibility == Visibility.Visible ? "▲" : "▼");
                        };
                        detail.Children.Add(toggle);
                        detail.Children.Add(stopsPanel);
                    }

                    Grid.SetColumn(detail, 2);
                    segGrid.Children.Add(detail);
                    root.Children.Add(segGrid);
                }
            }

            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
        }

        private void StationTimetable_Click(object sender, RoutedEventArgs e)
        {
            var code = (sender as Button)?.Tag as string;
            if (!string.IsNullOrEmpty(code))
                Frame.Navigate(typeof(TimetablePage), code);
        }

        private void UpdateStarUI()
        {
            StarBtn.Icon = new SymbolIcon(_starred ? Symbol.SolidStar : Symbol.OutlineStar);
            StarBtn.Label = _starred ? "登録済" : "登録";
        }

        private async void Bookmark_Click(object sender, RoutedEventArgs e)
        {
            if (_query == null) return;
            var saved = await BookmarkStore.LoadAsync();
            var item = saved.FirstOrDefault(x => x.From == _query.From && x.To == _query.To && (x.Via ?? "") == (_query.Via ?? ""));
            if (item == null)
            {
                item = new SavedSearch
                {
                    From = _query.From,
                    To = _query.To,
                    Via = _query.Via,
                    TimeType = _query.TimeType,
                    SortOrder = _query.SortOrder,
                    TimestampTicks = _query.DateTime.Ticks,
                    IsBookmark = true
                };
                saved.Insert(0, item);
                _starred = true;
            }
            else
            {
                item.IsBookmark = !item.IsBookmark;
                _starred = item.IsBookmark;
            }
            await BookmarkStore.SaveAsync(saved);
            UpdateStarUI();
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack) Frame.GoBack();
        }

        private void OpenStatus_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(ServiceStatusPage));
        }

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
