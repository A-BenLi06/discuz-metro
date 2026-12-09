using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Data;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 滚动到底自动加载下一页的集合（ListView 原生支持 ISupportIncrementalLoading）。
    /// </summary>
    public class IncrementalList<T> : ObservableCollectionShim<T>, ISupportIncrementalLoading
    {
        private readonly Func<Task<IList<T>>> _loadNextPage;
        private readonly CoreDispatcher _dispatcher;
        private int _busy;
        private bool _hasMore = true;

        public IncrementalList(Func<Task<IList<T>>> loadNextPage)
        {
            if (loadNextPage == null)
            {
                throw new ArgumentNullException("loadNextPage");
            }
            _loadNextPage = loadNextPage;
            var window = Window.Current;
            _dispatcher = window != null ? window.Dispatcher : null;
        }

        public bool HasMoreItems
        {
            get { return _hasMore && System.Threading.Volatile.Read(ref _busy) == 0; }
        }

        public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
        {
            return LoadMoreCoreAsync().AsAsyncOperation();
        }

        private async Task<LoadMoreItemsResult> LoadMoreCoreAsync()
        {
            if (System.Threading.Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            {
                return new LoadMoreItemsResult { Count = 0 };
            }
            try
            {
                var items = await _loadNextPage();
                if (items == null || items.Count == 0)
                {
                    _hasMore = false;
                    return new LoadMoreItemsResult { Count = 0 };
                }

                if (_dispatcher != null && !_dispatcher.HasThreadAccess)
                {
                    await _dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => AddRange(items));
                }
                else
                {
                    AddRange(items);
                }
                return new LoadMoreItemsResult { Count = (uint)items.Count };
            }
            catch
            {
                // 网络失败时允许继续尝试下一页
                return new LoadMoreItemsResult { Count = 0 };
            }
            finally
            {
                System.Threading.Volatile.Write(ref _busy, 0);
            }
        }
    }

    /// <summary>带批量插入的 ObservableCollection。</summary>
    public class ObservableCollectionShim<T> : System.Collections.ObjectModel.ObservableCollection<T>
    {
        public void AddRange(IEnumerable<T> items)
        {
            foreach (var item in items)
            {
                Add(item);
            }
        }
    }
}
