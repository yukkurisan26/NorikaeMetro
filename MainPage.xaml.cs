using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using NorikaeMetro.Models;
using NorikaeMetro.Services;
using NorikaeMetro.Views;

namespace NorikaeMetro
{
    public sealed class MapPickResult
    {
        public string Role { get; set; } // "from" | "to"
        public string StationName { get; set; }
    }

    public sealed partial class MainPage : Page
    {
        private int _timeType = 1;
        private int _sortOrder = 0;
        private int _suggestSeq;
        private TextBox _activeBox;
        private bool _suppressSuggest;
        private List<SavedSearch> _saved = new List<SavedSearch>();

        public MainPage()
        {
            this.InitializeComponent();
            this.NavigationCacheMode = NavigationCacheMode.Enabled;
            ResetToNow();
            UpdateConditionUI();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (e.Parameter is MapPickResult pick && !string.IsNullOrEmpty(pick.StationName))
            {
                _suppressSuggest = true;
                if (pick.Role == "from") FromBox.Text = pick.StationName;
                else if (pick.Role == "to") ToBox.Text = pick.StationName;
                _suppressSuggest = false;
                MainPivot.SelectedIndex = 0;
            }
            await RefreshSavedAsync();
        }

        private void ResetToNow()
        {
            var now = DateTimeOffset.Now;
            RouteDatePicker.Date = now;
            RouteTimePicker.Time = new TimeSpan(now.Hour, now.Minute, 0);
        }

        private DateTimeOffset SelectedDateTime()
        {
            var d = RouteDatePicker.Date;
            var t = RouteTimePicker.Time;
            return new DateTimeOffset(d.Year, d.Month, d.Day, t.Hours, t.Minutes, 0, TimeSpan.FromHours(9));
        }

        private void UpdateConditionUI()
        {
            string tt = _timeType == 4 ? "到着" : (_timeType == 3 ? "始発" : (_timeType == 2 ? "終電" : "出発"));
            DateTimeLabel.Text = SelectedDateTime().ToString("yyyy年MM月dd日(ddd) HH:mm") + " " + tt;
            SortLabel.Text = _sortOrder == 1 ? "乗換回数順" : (_sortOrder == 2 ? "料金が安い順" : "到着が早い順");

            HighlightTypeBtn(TypeDepBtn, _timeType == 1);
            HighlightTypeBtn(TypeArrBtn, _timeType == 4);
            HighlightTypeBtn(TypeFirstBtn, _timeType == 3);
            HighlightTypeBtn(TypeLastBtn, _timeType == 2);
        }

        private static void HighlightTypeBtn(Button btn, bool active)
        {
            btn.Background = new SolidColorBrush(active ? Color.FromArgb(255, 140, 198, 63) : Color.FromArgb(255, 50, 50, 50));
            btn.Foreground = new SolidColorBrush(active ? Colors.Black : Colors.White);
        }

        private void FromBox_GotFocus(object sender, RoutedEventArgs e) { _activeBox = FromBox; }
        private void ToBox_GotFocus(object sender, RoutedEventArgs e) { _activeBox = ToBox; }
        private void ViaBox_GotFocus(object sender, RoutedEventArgs e) { _activeBox = ViaBox; }

        private async void FromBox_TextChanged(object sender, TextChangedEventArgs e) { await HandleSuggestAsync(FromBox); }
        private async void ToBox_TextChanged(object sender, TextChangedEventArgs e) { await HandleSuggestAsync(ToBox); }
        private async void ViaBox_TextChanged(object sender, TextChangedEventArgs e) { await HandleSuggestAsync(ViaBox); }

        private async Task HandleSuggestAsync(TextBox box)
        {
            if (_suppressSuggest) return;
            _activeBox = box;
            string q = box.Text.Trim();
            int seq = ++_suggestSeq;
            if (q.Length < 1)
            {
                SuggestList.Visibility = Visibility.Collapsed;
                return;
            }
            await Task.Delay(260);
            if (seq != _suggestSeq) return;
            var list = await TransitService.SuggestStationsAsync(q);
            if (seq != _suggestSeq) return;
            if (list.Count > 0)
            {
                SuggestList.ItemsSource = list;
                SuggestList.Visibility = Visibility.Visible;
            }
            else
            {
                SuggestList.Visibility = Visibility.Collapsed;
            }
        }

        private void SuggestList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var s = e.ClickedItem as StationSuggestion;
            if (s == null || _activeBox == null) return;
            _suppressSuggest = true;
            _activeBox.Text = s.Name;
            _suppressSuggest = false;
            SuggestList.Visibility = Visibility.Collapsed;
        }

        private void SwapButton_Click(object sender, RoutedEventArgs e)
        {
            _suppressSuggest = true;
            string tmp = FromBox.Text;
            FromBox.Text = ToBox.Text;
            ToBox.Text = tmp;
            _suppressSuggest = false;
            SuggestList.Visibility = Visibility.Collapsed;
        }

        private void AddViaButton_Click(object sender, RoutedEventArgs e)
        {
            ViaAddRow.Visibility = Visibility.Collapsed;
            ViaInputRow.Visibility = Visibility.Visible;
            ViaBox.Focus(FocusState.Programmatic);
        }

        private void RemoveViaButton_Click(object sender, RoutedEventArgs e)
        {
            ViaBox.Text = "";
            ViaInputRow.Visibility = Visibility.Collapsed;
            ViaAddRow.Visibility = Visibility.Visible;
        }

        private void DateTimeButton_Click(object sender, RoutedEventArgs e)
        {
            ConditionPanel.Visibility = ConditionPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            UpdateConditionUI();
        }

        private void TimeType_Click(object sender, RoutedEventArgs e)
        {
            var b = sender as Button;
            int t;
            if (b != null && int.TryParse(b.Tag as string, out t)) _timeType = t;
            UpdateConditionUI();
        }

        private void NowButton_Click(object sender, RoutedEventArgs e)
        {
            _timeType = 1;
            ResetToNow();
            UpdateConditionUI();
        }

        private void SortButton_Click(object sender, RoutedEventArgs e)
        {
            _sortOrder = (_sortOrder + 1) % 3;
            UpdateConditionUI();
        }

        private async void SearchButton_Click(object sender, RoutedEventArgs e)
        {
            await RunSearchAsync(new RouteSearchQuery
            {
                From = FromBox.Text.Trim(),
                To = ToBox.Text.Trim(),
                Via = ViaBox.Text.Trim(),
                DateTime = SelectedDateTime(),
                TimeType = _timeType,
                SortOrder = _sortOrder
            });
        }

        private async Task RunSearchAsync(RouteSearchQuery query)
        {
            SuggestList.Visibility = Visibility.Collapsed;
            StatusText.Text = "";
            if (string.IsNullOrWhiteSpace(query.From) || string.IsNullOrWhiteSpace(query.To))
            {
                StatusText.Text = "出発駅と到着駅を入力してください。";
                return;
            }
            SearchButton.IsEnabled = false;
            LoadingBar.Visibility = Visibility.Visible;
            try
            {
                var routes = await TransitService.SearchRoutesAsync(query);
                if (routes.Count == 0)
                {
                    StatusText.Text = "ルートが見つかりませんでした。駅名を確認してください。";
                    return;
                }
                await BookmarkStore.AddHistoryAsync(query);
                Frame.Navigate(typeof(RouteResultPage), new RouteResultArgs { Query = query, Routes = routes });
            }
            catch (Exception ex)
            {
                StatusText.Text = "検索に失敗しました: " + ex.Message;
            }
            finally
            {
                SearchButton.IsEnabled = true;
                LoadingBar.Visibility = Visibility.Collapsed;
            }
        }

        private async Task RefreshSavedAsync()
        {
            _saved = await BookmarkStore.LoadAsync();
            HistoryList.ItemsSource = null;
            HistoryList.ItemsSource = _saved;
            EmptyHistoryText.Visibility = _saved.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void HistoryList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var s = e.ClickedItem as SavedSearch;
            if (s == null) return;
            _suppressSuggest = true;
            FromBox.Text = s.From ?? "";
            ToBox.Text = s.To ?? "";
            if (!string.IsNullOrWhiteSpace(s.Via))
            {
                ViaBox.Text = s.Via;
                ViaAddRow.Visibility = Visibility.Collapsed;
                ViaInputRow.Visibility = Visibility.Visible;
            }
            _suppressSuggest = false;
            _timeType = s.TimeType;
            _sortOrder = s.SortOrder;
            UpdateConditionUI();
            await RunSearchAsync(new RouteSearchQuery
            {
                From = s.From,
                To = s.To,
                Via = s.Via,
                DateTime = DateTimeOffset.Now,
                TimeType = s.TimeType,
                SortOrder = s.SortOrder
            });
        }

        private async void ToggleStar_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            string id = btn == null ? null : btn.Tag as string;
            var item = _saved.FirstOrDefault(x => x.Id == id);
            if (item == null) return;
            item.IsBookmark = !item.IsBookmark;
            await BookmarkStore.SaveAsync(_saved);
            await RefreshSavedAsync();
        }

        private async void DeleteSaved_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            string id = btn == null ? null : btn.Tag as string;
            var item = _saved.FirstOrDefault(x => x.Id == id);
            if (item == null) return;
            _saved.Remove(item);
            await BookmarkStore.SaveAsync(_saved);
            await RefreshSavedAsync();
        }

        private void OpenMap_Click(object sender, RoutedEventArgs e)
        {
            DrawerOverlay.Visibility = Visibility.Collapsed;
            Frame.Navigate(typeof(RouteMapPage));
        }

        private void OpenTimetable_Click(object sender, RoutedEventArgs e)
        {
            DrawerOverlay.Visibility = Visibility.Collapsed;
            Frame.Navigate(typeof(TimetablePage));
        }

        private void OpenStatus_Click(object sender, RoutedEventArgs e)
        {
            DrawerOverlay.Visibility = Visibility.Collapsed;
            Frame.Navigate(typeof(ServiceStatusPage));
        }

        private void OpenDrawer_Click(object sender, RoutedEventArgs e)
        {
            DrawerOverlay.Visibility = Visibility.Visible;
        }

        private void CloseDrawer_Tapped(object sender, TappedRoutedEventArgs e)
        {
            DrawerOverlay.Visibility = Visibility.Collapsed;
        }

        private void DrawerSearch_Click(object sender, RoutedEventArgs e)
        {
            DrawerOverlay.Visibility = Visibility.Collapsed;
            MainPivot.SelectedIndex = 0;
        }

        private void DrawerBookmarks_Click(object sender, RoutedEventArgs e)
        {
            DrawerOverlay.Visibility = Visibility.Collapsed;
            MainPivot.SelectedIndex = 1;
        }
    }
}
