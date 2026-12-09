using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    public sealed partial class LibraryPage : Page
    {
        public const string BookmarksView = "bookmarks";
        private enum View { Latest, Search, Saved }
        private View _view;
        private int _generation;
        private string _query = "";

        public LibraryPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentRoot);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (e.NavigationMode == NavigationMode.New)
            {
                _view = e.Parameter as string == BookmarksView ? View.Saved : View.Latest;
                Query.Text = "";
            }
            await LoadAsync(_view);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _generation++;
            base.OnNavigatedFrom(e);
        }

        private async Task LoadAsync(View view)
        {
            await AppState.InitializeAsync();
            var generation = ++_generation;
            _view = view;
            var query = _query;
            var results = new List<ThreadItem>();
            var errors = new List<string>();
            var label = Strings.Get(view == View.Latest ? "LatestTitle" : view == View.Search ? "SearchTitle" : "BookmarksTitle");
            TitleText.Text = label;
            Status.Text = "";
            Results.ItemsSource = null;
            Busy.Visibility = Visibility.Visible;
            try
            {
                if (view == View.Saved)
                {
                    foreach (var item in await BookmarkStore.ListAsync())
                    {
                        var session = AppState.Sessions.FirstOrDefault(s => s.Site.Id == item.Host);
                        if (session == null) continue;
                        item.Host = session.Host;
                        item.ForumName = session.Site.Name;
                        results.Add(item);
                    }
                }
                else
                {
                    var tasks = AppState.Sessions.ToArray().Select(async session =>
                    {
                        try
                        {
                            var topics = view == View.Latest ? await session.Api.GetLatestAsync() : await session.Api.SearchAsync(query);
                            if (generation != _generation) return;
                            foreach (var topic in topics)
                            {
                                topic.Host = session.Host;
                                topic.ForumName = session.Site.Name;
                                results.Add(topic);
                            }
                            Results.ItemsSource = results.OrderByDescending(t => t.Dateline).ToList();
                        }
                        catch (Exception ex) { errors.Add(session.Site.Name + " · " + ex.Message); }
                    });
                    await Task.WhenAll(tasks);
                }
                if (generation != _generation) return;
                Results.ItemsSource = view == View.Saved ? results : results.OrderByDescending(t => t.Dateline).ToList();
                string summary = results.Count == 0 && errors.Count == 0
                    ? Strings.Get(view == View.Saved ? "NoBookmarks" : view == View.Search ? "NoSearchResults" : "NoLatestTopics")
                    : string.Format(Strings.Get("TopicCount"), results.Count);
                Status.Text = summary +
                    (errors.Count > 0 ? "\n" + string.Join("\n", errors) : "");
            }
            catch (Exception ex) { if (generation == _generation) Status.Text = ex.Message; }
            finally { if (generation == _generation) Busy.Visibility = Visibility.Collapsed; }
        }

        private async void OnSearch(object sender, RoutedEventArgs e)
        {
            _query = Query.Text.Trim();
            if (_query.Length > 0) await LoadAsync(View.Search);
        }

        private void OnKey(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter) { e.Handled = true; OnSearch(sender, e); }
        }

        private async void OnLatest(object sender, RoutedEventArgs e) { await LoadAsync(View.Latest); }
        private async void OnSaved(object sender, RoutedEventArgs e) { await LoadAsync(View.Saved); }
        private void OnBack(object sender, RoutedEventArgs e) { Nav.Back(); }
        private void OnOpen(object sender, ItemClickEventArgs e)
        {
            var topic = (ThreadItem)e.ClickedItem;
            Nav.Go(typeof(ThreadPage), new ThreadNavArgs { Host = topic.Host, Tid = topic.Tid, Subject = topic.Subject });
        }
    }
}
