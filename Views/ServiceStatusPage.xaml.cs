using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using NorikaeMetro.Services;

namespace NorikaeMetro.Views
{
    public sealed partial class ServiceStatusPage : Page
    {
        private sealed class AreaChoice
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public override string ToString() { return Name; }
        }

        private readonly List<AreaChoice> _areas = new List<AreaChoice>
        {
            new AreaChoice { Id = "4", Name = "関東" },
            new AreaChoice { Id = "2", Name = "北海道" },
            new AreaChoice { Id = "3", Name = "東北" },
            new AreaChoice { Id = "5", Name = "中部" },
            new AreaChoice { Id = "6", Name = "近畿" },
            new AreaChoice { Id = "7", Name = "中国" },
            new AreaChoice { Id = "8", Name = "四国" },
            new AreaChoice { Id = "9", Name = "九州" }
        };

        private bool _ready;

        public ServiceStatusPage()
        {
            this.InitializeComponent();
            AreaPicker.ItemsSource = _areas;
            AreaPicker.SelectedIndex = 0;
            _ready = true;
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility = AppViewBackButtonVisibility.Visible;
            await LoadAreaAsync("4");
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

        private async void AreaPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_ready) return;
            var a = AreaPicker.SelectedItem as AreaChoice;
            if (a != null) await LoadAreaAsync(a.Id);
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            var a = AreaPicker.SelectedItem as AreaChoice;
            await LoadAreaAsync(a != null ? a.Id : "4");
        }

        private async Task LoadAreaAsync(string areaId)
        {
            BusyBar.Visibility = Visibility.Visible;
            ErrorText.Text = "";
            StatusPanel.Children.Clear();
            try
            {
                var res = await TransitService.GetServiceStatusAsync(areaId);
                AreaTitle.Text = res.AreaName;
                UpdateLabel.Text = string.IsNullOrEmpty(res.UpdateTimeText) ? "" : (res.UpdateTimeText + " 現在");

                foreach (var item in res.Items)
                {
                    var card = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(255, 28, 28, 28)),
                        Padding = new Thickness(14, 12, 14, 12),
                        Margin = new Thickness(0, 0, 0, 10)
                    };
                    var sp = new StackPanel();
                    sp.Children.Add(new TextBlock
                    {
                        Text = item.LineName + (string.IsNullOrEmpty(item.CompanyName) ? "" : ("（" + item.CompanyName + "）")),
                        Foreground = new SolidColorBrush(Colors.White),
                        FontSize = 18,
                        FontWeight = Windows.UI.Text.FontWeights.SemiLight,
                        TextWrapping = TextWrapping.Wrap
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = item.Status,
                        Foreground = new SolidColorBrush(item.IsTrouble ? Color.FromArgb(255, 230, 0, 126) : Color.FromArgb(255, 0, 178, 229)),
                        FontSize = 16,
                        FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                        Margin = new Thickness(0, 4, 0, 4)
                    });
                    if (!string.IsNullOrEmpty(item.Message))
                    {
                        sp.Children.Add(new TextBlock
                        {
                            Text = item.Message,
                            Foreground = new SolidColorBrush(Color.FromArgb(255, 210, 210, 210)),
                            FontSize = 13,
                            TextWrapping = TextWrapping.Wrap
                        });
                    }
                    if (!string.IsNullOrEmpty(item.UpdateText))
                    {
                        sp.Children.Add(new TextBlock
                        {
                            Text = item.UpdateText,
                            Foreground = new SolidColorBrush(Color.FromArgb(255, 140, 140, 140)),
                            FontSize = 11,
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Margin = new Thickness(0, 6, 0, 0)
                        });
                    }
                    card.Child = sp;
                    StatusPanel.Children.Add(card);
                }
            }
            catch (Exception ex)
            {
                ErrorText.Text = "運行情報を取得できませんでした: " + ex.Message;
            }
            finally
            {
                BusyBar.Visibility = Visibility.Collapsed;
            }
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack) Frame.GoBack();
        }
    }
}
