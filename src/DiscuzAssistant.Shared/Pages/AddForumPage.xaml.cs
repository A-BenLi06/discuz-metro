using System;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.ViewModels;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 添加论坛：校验论坛接口后归中到首页。
    /// </summary>
    public sealed partial class AddForumPage : Page
    {
        public class SuggestionItem
        {
            public string Name { get; set; }
            public string Url { get; set; }
            public Models.ForumEngine Engine { get; set; }
        }

        public static readonly SuggestionItem[] Suggestions =
        {
            new SuggestionItem { Name = "其乐社区", Url = "https://keylol.com" },
            new SuggestionItem { Name = "Discourse Meta", Url = "https://meta.discourse.org", Engine = Models.ForumEngine.Discourse },
            new SuggestionItem { Name = "LINUX DO", Url = "https://linux.do", Engine = Models.ForumEngine.Discourse },
            new SuggestionItem { Name = "远景论坛", Url = "bbs.pcbeta.com" },
            new SuggestionItem { Name = "卡饭论坛", Url = "bbs.kafan.cn" },
            new SuggestionItem { Name = "无忧启动", Url = "bbs.wuyou.net" },
            new SuggestionItem { Name = "恩山无线", Url = "www.right.com.cn/forum" },
            new SuggestionItem { Name = "精睿网安", Url = "bbs.vc52.cn" },
            new SuggestionItem { Name = "PCEVA", Url = "bbs.pceva.com.cn" }
        };

        private string _lastAutoName;

        public AddForumPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentScroll);
            SuggestionList.ItemsSource = Suggestions;
        }

        private async void OnAdd(object sender, RoutedEventArgs e)
        {
            if (AddBusy.IsActive)
            {
                return;
            }
            AddBusy.IsActive = true;
            AddButton.IsEnabled = false;
            try
            {
                var session = await AppState.AddSiteAsync(UrlBox.Text, NameBox.Text,
                    EngineBox.SelectedIndex == 1 ? Models.ForumEngine.Discourse : Models.ForumEngine.Discuz);
                AppState.SectionsDirty = true;
                Banner.Queue("已添加：" + session.Site.Name, BannerKind.Success);
                if (Frame != null && Frame.Content == this) Nav.Back();
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError(ex.Message);
            }
            finally
            {
                AddBusy.IsActive = false;
                AddButton.IsEnabled = true;
            }
        }

        private void OnSuggestion(object sender, SelectionChangedEventArgs e)
        {
            var suggestion = ((ComboBox)sender).SelectedItem as SuggestionItem;
            if (suggestion != null)
            {
                UrlBox.Text = suggestion.Url;
                EngineBox.SelectedIndex = suggestion.Engine == Models.ForumEngine.Discourse ? 1 : 0;
                if (string.IsNullOrWhiteSpace(NameBox.Text) || NameBox.Text == _lastAutoName)
                {
                    NameBox.Text = suggestion.Name;
                    _lastAutoName = suggestion.Name;
                }
            }
        }

        private void OnInputKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                OnAdd(sender, e);
            }
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
