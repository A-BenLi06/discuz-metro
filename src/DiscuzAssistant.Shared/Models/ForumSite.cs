using System;
using DiscuzAssistant.Helpers;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 一个论坛站点（多论坛归中管理的基本单元）。
    /// </summary>
    public enum ForumEngine { Discuz, Discourse }

    public class ForumSite : ObservableBase
    {
        private string _name;

        /// <summary>唯一键（规范化后的根地址）。</summary>
        public string Id { get; set; }

        /// <summary>显示名称。</summary>
        public string Name
        {
            get { return _name; }
            set { Set(ref _name, value); }
        }

        public ForumEngine Engine { get; set; }

        public string StorageKey { get { return Services.ForumStore.KeyFor(BaseUrl); } }

        /// <summary>规范化后的根地址，例如 http://bbs.pcbeta.com/forum。</summary>
        public string BaseUrl { get; set; }

        /// <summary>Metro 调色板索引（站点标识色）。</summary>
        public int ColorIndex { get; set; }

        /// <summary>是否为首次启动预置的站点。</summary>
        public bool IsBuiltIn { get; set; }

        public DateTime AddedAt { get; set; }

        private string _host;

        /// <summary>主机名（Cookie/缓存的键）。</summary>
        public string Host
        {
            get
            {
                if (_host == null)
                {
                    try
                    {
                        var uri = new Uri(BaseUrl, UriKind.Absolute);
                        _host = uri.Host;
                    }
                    catch
                    {
                        _host = Id ?? BaseUrl;
                    }
                }
                return _host;
            }
        }
    }
}
