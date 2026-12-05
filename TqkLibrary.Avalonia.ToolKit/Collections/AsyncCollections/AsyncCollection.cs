using Avalonia.Threading;
using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using TqkLibrary.Avalonia.ToolKit.Interfaces;

namespace TqkLibrary.Avalonia.ToolKit.Collections.AsyncCollections
{
    public class AsyncCollection<TData, TViewModel> : 
        IList<TViewModel>, 
        IList, 
        INotifyPropertyChanged, 
        INotifyCollectionChanged, 
        IMainThread
        where TViewModel : IViewModel<TData>
    {
        #region INotifyPropertyChanged
        public virtual event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged(PropertyChangedEventArgs e) => PropertyChanged?.Invoke(this, e);
        protected virtual void NotifyPropertyChange([CallerMemberName] string name = "") => OnPropertyChanged(new PropertyChangedEventArgs(name));

        #endregion

        #region INotifyCollectionChanged
        public virtual event NotifyCollectionChangedEventHandler? CollectionChanged;
        protected virtual void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
        {
            CollectionChanged?.Invoke(this, e);
            //Dispatcher.InvokeAsync(() => CollectionChanged?.Invoke(this, e));
        }
        protected virtual void FireCollectionReset()
        {
            Dispatcher.VerifyAccess();
            foreach (int keyPage in _pages.Keys)
            {
                foreach (int keyIndex in _pages[keyPage].Items.Keys)
                {
                    _pages[keyPage].Items[keyIndex].ViewModel = default;
                    _pages[keyPage].Items[keyIndex].DisableFetchCount = 0;
                }
                ;
            }
#if DEBUG
            Debug.WriteLine($"==================Reset================");
#endif
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
        void FireItemReplace(PageData.ItemData itemData, int index, TViewModel? newItem, TViewModel? oldItem
#if DEBUG
            , [CallerMemberName] string callFrom = ""
#endif
            )
        {
            Dispatcher.VerifyAccess();
            if (!ReferenceEquals(newItem, oldItem))
            {
#if DEBUG
                Debug.WriteLine($"[{callFrom}] Replace index {index} from {(oldItem is null ? "null" : nameof(oldItem))} to {(newItem is null ? "null" : nameof(newItem))}");
#endif
                if (oldItem is null && newItem is not null)
                    itemData.DisableFetchCount = 1;
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Replace, newItem, oldItem, index));
            }
        }
        #endregion



        readonly IRemoteDataReadonly<TData> _asyncData;
        readonly Func<TData, TViewModel> _func;


        public Dispatcher Dispatcher { get; } = Dispatcher.UIThread;

        public virtual int PageSize { get; } = 50;
        public virtual int FetchTimeout { get; set; } = 30000;
        public virtual int PageTimeout { get; set; }
#if DEBUG
        = 10000;
#else
        = 30000;
#endif
        public virtual bool IsLoading { get; protected set; } = false;


        public AsyncCollection(
           IRemoteDataReadonly<TData> asyncData,
           Func<TData, TViewModel> func,
           int pageSize = 50
           )
        {
            _asyncData = asyncData ?? throw new ArgumentNullException(nameof(asyncData));
            _func = func ?? throw new ArgumentNullException(nameof(func));
            PageSize = pageSize;
        }






        #region IList<TViewModel>, IList
        public TViewModel this[int index]//current bropblem loop fetch all item
        {
            get
            {
                Dispatcher.VerifyAccess();
                //main thread access only

                int pageIndex = index / PageSize;
                int pageOffset = index % PageSize;

                // remove stale pages
                CleanUpPages();

                bool isShouldRequestPage = !_pages.ContainsKey(pageIndex);//should request if was not request
                if (!isShouldRequestPage)
                    isShouldRequestPage = _pages[pageIndex].Items.All(x => x.Value.ViewModel is null);//page was reset
                if (!isShouldRequestPage && _pages[pageIndex].Items[pageOffset].DisableFetchCount > 0)//disable RequestPage by noti CollectionChanged
                {
                    _pages[pageIndex].Items[pageOffset].DisableFetchCount--;
                    isShouldRequestPage = false;
#if DEBUG
                    Debug.WriteLine($"Skip RequestPage at {index}");
#endif
                }
                if (isShouldRequestPage)
                {
                    RequestPage(pageIndex);

                    // if accessing upper 50% then request next page
                    if (pageOffset > PageSize / 2 && pageIndex < Count / PageSize)
                        RequestPage(pageIndex + 1);

                    // if accessing lower 50% then request prev page
                    if (pageOffset < PageSize / 2 && pageIndex > 0)
                        RequestPage(pageIndex - 1);
                }
                var result = _pages[pageIndex].Items[pageOffset].ViewModel;
#if DEBUG
                Debug.WriteLine($"Get at {index}, values is {(result is null ? "null" : "not null")}");
#endif
                return result!;
            }
            set => throw new NotSupportedException();
        }
        object? IList.this[int index]
        {
            get => this[index];
            set => throw new NotSupportedException();
        }


        int _count = -1;
        Task? _taskFetchCount;
        public int Count
        {
            get
            {
                if (_count == -1)
                {
                    //only one count request in flight; UI reads Count many times while binding
                    if (_taskFetchCount is null || _taskFetchCount.IsCompleted)
                    {
                        Task taskFetchCount = Task.Run(() => FetchCountAsync(false));
                        _ = taskFetchCount.ContinueWith(
                            t => Debug.WriteLine($"Fetch count failed: {t.Exception?.GetBaseException()}"),
                            CancellationToken.None,
                            TaskContinuationOptions.OnlyOnFaulted,
                            TaskScheduler.Default);
                        _taskFetchCount = taskFetchCount;
                    }
                    return 0;
                }
                return _count;
            }
        }

        public bool IsReadOnly => false;
        public bool IsFixedSize => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;


        [Obsolete] public void Add(TViewModel item) => throw new NotSupportedException();
        [Obsolete] public void Clear() => throw new NotSupportedException();
        public bool Contains(TViewModel item) => _pages.ViewModels.Contains(item);
        [Obsolete] public void CopyTo(TViewModel[] array, int arrayIndex) => throw new NotSupportedException();
        [Obsolete] public int IndexOf(TViewModel item) => -1;
        [Obsolete] public void Insert(int index, TViewModel item) => throw new NotSupportedException();
        [Obsolete] public bool Remove(TViewModel item) => throw new NotSupportedException();
        [Obsolete] public void RemoveAt(int index) => throw new NotSupportedException();

        [Obsolete] int IList.Add(object? value) => throw new NotSupportedException();
        bool IList.Contains(object? value) => Contains((TViewModel)value!);
        [Obsolete] int IList.IndexOf(object? value) => IndexOf((TViewModel)value!);
        [Obsolete] void IList.Insert(int index, object? value) => Insert(index, (TViewModel)value!);
        [Obsolete] void IList.Remove(object? value) => throw new NotSupportedException();
        [Obsolete] void ICollection.CopyTo(Array array, int index) => throw new NotSupportedException();


        public IEnumerator<TViewModel> GetEnumerator()
        {
            for (int i = 0; i < Count; i++)
            {
                yield return this[i]!;
            }
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        #endregion



        #region page
        class PageData
        {
            public class ItemData
            {
                public TViewModel? ViewModel { get; set; }
                public int DisableFetchCount { get; set; } = 0;
            }
            public PageData(int pageSize)
            {
                Items = new();
                for (int i = 0; i < pageSize; i++)
                {
                    Items[i] = new ItemData() { ViewModel = default };
                }
            }
            public Dictionary<int, ItemData> Items { get; }
            public DateTime TouchTime { get; set; } = DateTime.Now;
            public Task? TaskFetchPage { get; set; }
        }
        class DictPageData : Dictionary<int, PageData>
        {
            public IEnumerable<TViewModel?> ViewModels
            {
                get
                {
                    foreach (PageData pageData in Values.ToList())
                    {
                        foreach (PageData.ItemData itemData in pageData.Items.Values)
                        {
                            yield return itemData.ViewModel;
                        }
                    }
                }
            }
        }

        private readonly DictPageData _pages = new();

        protected virtual void RequestPage(int pageIndex)
        {
            Dispatcher.VerifyAccess();

            if (!_pages.ContainsKey(pageIndex))
                _pages[pageIndex] = new PageData(PageSize);

            if (_pages[pageIndex].TaskFetchPage is null ||
                _pages[pageIndex].TaskFetchPage!.IsCompleted &&
                    ((DateTime.Now - _pages[pageIndex].TouchTime).TotalMilliseconds > PageTimeout || _pages[pageIndex].Items.All(x => x.Value.ViewModel is null))

                )
            {
                //make new fetch
                Task task = Task.Run<Task>(() => FetchPageAsync(pageIndex)).Unwrap();
                _pages[pageIndex].TaskFetchPage = task;
                //observe and log fetch errors instead of hiding them
                _ = task.ContinueWith(
                    t => Debug.WriteLine($"Fetch page {pageIndex} failed: {t.Exception?.GetBaseException()}"),
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted,
                    TaskScheduler.Default);
            }
        }
        protected virtual void CleanUpPages()
        {
            Dispatcher.VerifyAccess();

            foreach (int keyPage in _pages.Keys.ToList())
            {
                if (
                    _pages[keyPage].Items.Values.Any(x => x.ViewModel is not null) &&
                    (DateTime.Now - _pages[keyPage].TouchTime).TotalMilliseconds > PageTimeout
                    )
                {
                    foreach (int keyIndex in _pages[keyPage].Items.Keys)
                    {
                        TViewModel? oldItem = _pages[keyPage].Items[keyIndex].ViewModel;
                        TViewModel? newItem = default;
                        _pages[keyPage].Items[keyIndex].ViewModel = newItem;
                        FireItemReplace(_pages[keyPage].Items[keyIndex], keyPage * PageSize + keyIndex, newItem, oldItem);
                    }
                    ;
                }
            }
        }

        #region Fetch
        protected virtual async Task FetchCountAsync(bool force = false)
        {
            using CancellationTokenSource timeout = new(FetchTimeout);
            int count = await _asyncData.CountAsync(timeout.Token);
            //update _count on the UI thread together with the Reset notification
            await Dispatcher.TrueThreadInvokeAsync(() =>
            {
                if (count != _count || force)
                {
                    _count = count;
                    FireCollectionReset();
                }
            });
        }
        protected virtual async Task FetchPageAsync(int pageIndex)
        {
#if DEBUG
            Debug.WriteLine($"Start Fetch page {pageIndex}");
#endif
            using CancellationTokenSource timeout = new(FetchTimeout);
            IEnumerable<TData> datas = await _asyncData.GetsAsync(pageIndex, PageSize, timeout.Token);
            await Dispatcher.TrueThreadInvokeAsync(() =>
            {
                int indexInPage = 0;
                _pages[pageIndex].TouchTime = DateTime.Now;
                //guard against a source returning more than PageSize items (Items only has keys 0..PageSize-1)
                foreach (var data in datas.Take(PageSize))
                {
                    TViewModel newItem = _func(data);
                    TViewModel? oldItem = _pages[pageIndex].Items[indexInPage].ViewModel;
                    _pages[pageIndex].Items[indexInPage].ViewModel = newItem;
                    FireItemReplace(_pages[pageIndex].Items[indexInPage], pageIndex * PageSize + indexInPage, newItem, oldItem);
                    indexInPage++;
                }
            });
#if DEBUG
            Debug.WriteLine($"End Fetch page {pageIndex}");
#endif
        }
        #endregion

        #endregion
    }
}