using System.Diagnostics;
using System.Timers;
using TqkLibrary.Avalonia.ToolKit.Interfaces;
using TqkLibrary.Avalonia.ToolKit.Interfaces.Services;
using TqkLibrary.Utils;

namespace TqkLibrary.Avalonia.ToolKit.Collections.ObservableCollections
{
    public class SaveStorageObservableCollection<TData, TViewModel> : SaveObservableCollection<TData, TViewModel>, IDisposable
      where TData : class
      where TViewModel : class, IViewModel<TData>
    {
        readonly IDataStorageService _dataStorageService;
        readonly Func<TData, TViewModel> _func;
        readonly string _key;
        readonly System.Timers.Timer _timer;
        readonly SemaphoreSlim _saveLock = new(1, 1);
        readonly object _pendingLock = new();
        List<TData>? _pendingDatas = null;
        bool _isDisposed = false;
        public SaveStorageObservableCollection(
            IDataStorageService dataStorageService,
            Func<TData, TViewModel> func,
            string? key = null
            )
        {
            this._dataStorageService = dataStorageService ?? throw new ArgumentNullException(nameof(dataStorageService));
            this._func = func ?? throw new ArgumentNullException(nameof(func));
            this._key = key ?? typeof(List<TData>).GetNameFixed(true);
            this._timer = new System.Timers.Timer(500);//debounce 500 ms
            this._timer.AutoReset = false;
            this._timer.Elapsed += _timer_Elapsed;
            this.OnSave += SaveStorageObservableCollection_OnSave;
            _ = PreLoad();
        }
        /// <summary>
        /// Stops the debounce timer and flushes the last pending change to storage.
        /// The flush is fire-and-forget (not awaited): if the application exits immediately after
        /// Dispose, the final change may be lost.
        /// </summary>
        public void Dispose()
        {
            lock (_pendingLock)
            {
                if (_isDisposed) return;
                _isDisposed = true;
            }
            _timer.Stop();
            _timer.Dispose();
            //flush the change still waiting for debounce (not blocking: Dispose may run on the UI thread / browser)
            _ = SavePendingAsync();
        }

        private void SaveStorageObservableCollection_OnSave(UpdateData updateData)
        {
            lock (_pendingLock)
            {
                if (_isDisposed) return;
                this._pendingDatas = updateData.CurrentDatas.ToList();
                this._timer.Stop();
                this._timer.Start();
            }
        }
        private async void _timer_Elapsed(object? sender, ElapsedEventArgs e)
        {
            await SavePendingAsync();
        }

        async Task SavePendingAsync()
        {
            //serialize saves so an older snapshot can never overwrite a newer one
            await _saveLock.WaitAsync().ConfigureAwait(false);
            try
            {
                List<TData>? datas;
                lock (_pendingLock)
                {
                    datas = _pendingDatas;
                    _pendingDatas = null;
                }
                if (datas is not null)
                    await _dataStorageService.SetAsync(_key, datas).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error on save: {ex.GetType().FullName}: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
            }
            finally
            {
                _saveLock.Release();
            }
        }

        async Task PreLoad()
        {
            try
            {
                var datas = await _dataStorageService.GetAsync<List<TData>>(_key);
                if (datas is not null)
                    await this.LoadAsync(datas, _func);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error on {nameof(PreLoad)}: {ex.GetType().FullName}: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
            }
        }

    }
}