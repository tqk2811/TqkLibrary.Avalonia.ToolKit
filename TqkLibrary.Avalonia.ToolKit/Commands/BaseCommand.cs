using Avalonia;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace TqkLibrary.Avalonia.ToolKit.Commands
{
    public class BaseCommand : ICommand
    {
        protected readonly Dispatcher _dispatcher;
        protected BaseCommand() : this(Dispatcher.UIThread)
        {

        }
        protected BaseCommand(Dispatcher dispatcher)
        {
            this._dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public BaseCommand(Action execute) : this(execute, () => true)
        {
        }
        public BaseCommand(Action execute, Func<bool> canExecute) : this(execute, canExecute, Dispatcher.UIThread)
        {
        }
        public BaseCommand(Action execute, Func<bool> canExecute, Dispatcher dispatcher)
        {
            this._actionExecute = execute ?? throw new ArgumentNullException(nameof(execute));
            this._canExecute = canExecute ?? throw new ArgumentNullException(nameof(canExecute));
            this._dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }




        public BaseCommand(Func<Task> execute) : this(execute, () => true, Dispatcher.UIThread)
        {

        }
        public BaseCommand(Func<Task> execute, Func<bool> canExecute) : this(execute, canExecute, Dispatcher.UIThread)
        {

        }
        public BaseCommand(Func<Task> execute, Func<bool> canExecute, Dispatcher dispatcher)
        {
            this._funcExecute = execute ?? throw new ArgumentNullException(nameof(execute));
            this._canExecute = canExecute ?? throw new ArgumentNullException(nameof(canExecute));
            this._dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        readonly Func<bool>? _canExecute;
        readonly Action? _actionExecute;
        readonly Func<Task>? _funcExecute;

        public virtual bool CanExecute(object? parameter)
        {
            if (IsLocked) return false;
            return _canExecute?.Invoke() ?? true;
        }

        public virtual async void Execute(object? parameter)
        {
            if (_actionExecute is not null)
            {
                _actionExecute.Invoke();
            }
            else
            {
                using var l = LockButton();
                Task task = _dispatcher.TrueThreadInvokeAsync(() => _funcExecute!.Invoke()).Unwrap();
                await task;
            }
        }

        public event EventHandler? CanExecuteChanged;
        public virtual void FireCanExecuteChanged(object? sender, EventArgs e)
        {
            _ = _dispatcher.TrueThreadInvokeAsync(() => CanExecuteChanged?.Invoke(sender, e));
        }
        public virtual void FireCanExecuteChanged() => FireCanExecuteChanged(null, EventArgs.Empty);


        public virtual IDisposable LockButton() => new ButtonDisposable(this);

        readonly object _lockSync = new();
        object? _lockOwner = null;
        bool _isLocked = false;
        protected bool IsLocked
        {
            get { lock (_lockSync) return _isLocked; }
            private set
            {
                lock (_lockSync)
                {
                    _isLocked = value;
                    if (!value) _lockOwner = null;
                }
            }
        }
        private class ButtonDisposable : IDisposable
        {
            readonly BaseCommand _baseCommand;
            int _isReleased = 0;
            public ButtonDisposable(BaseCommand baseCommand)
            {
                this._baseCommand = baseCommand ?? throw new ArgumentNullException(nameof(baseCommand));
                try
                {
                    _ForceLock();
                }
                catch
                {
                    //we never acquired the lock: the finalizer must not release the current owner's lock
                    GC.SuppressFinalize(this);
                    throw;
                }
            }
            ~ButtonDisposable()
            {
                //never throw on the finalizer thread (it would terminate the process)
                if (Interlocked.Exchange(ref _isReleased, 1) != 0) return;
                try
                {
                    _ForceRelease(true);
                }
                catch
                {
                }
            }
            public void Dispose()
            {
                if (Interlocked.Exchange(ref _isReleased, 1) != 0) return;
                GC.SuppressFinalize(this);
                _ForceRelease();
            }
            void _ForceLock()
            {
                lock (_baseCommand._lockSync)
                {
                    if (_baseCommand._isLocked) throw new InvalidOperationException($"This button was locked");
                    _baseCommand._isLocked = true;
                    _baseCommand._lockOwner = this;
                }
                this._baseCommand.FireCanExecuteChanged();
            }
            void _ForceRelease(bool fromFinalizer = false)
            {
                lock (_baseCommand._lockSync)
                {
                    //only the current owner may unlock: a stale disposable must not release a newer lock
                    if (!ReferenceEquals(_baseCommand._lockOwner, this)) return;
                    _baseCommand._isLocked = false;
                    _baseCommand._lockOwner = null;
                }
                if (fromFinalizer)
                    this._baseCommand._dispatcher.Post(() => this._baseCommand.CanExecuteChanged?.Invoke(null, EventArgs.Empty));
                else
                    this._baseCommand.FireCanExecuteChanged();
            }
        }
    }
    public class BaseCommand<TParam> : BaseCommand
    {
        public BaseCommand(Action<TParam> execute) : this(execute, (p) => true)
        {
        }
        public BaseCommand(Action<TParam> execute, Func<TParam, bool> canExecute)
        {
            this._actionExecute = execute ?? throw new ArgumentNullException(nameof(execute));
            this._canExecute = canExecute ?? throw new ArgumentNullException(nameof(canExecute));
        }

        public BaseCommand(Func<TParam, Task> execute) : this(execute, (p) => true)
        {
        }
        public BaseCommand(Func<TParam, Task> execute, Func<TParam, bool> canExecute)
        {
            this._funcExecute = execute ?? throw new ArgumentNullException(nameof(execute));
            this._canExecute = canExecute ?? throw new ArgumentNullException(nameof(canExecute));
        }


        readonly Func<TParam, bool> _canExecute;
        readonly Action<TParam>? _actionExecute;
        readonly Func<TParam,Task>? _funcExecute;

        public override bool CanExecute(object? parameter)
        {
            if (IsLocked) return false;
            return _canExecute.Invoke((TParam)parameter!);
        }

        public override async void Execute(object? parameter)
        {
            if (_actionExecute is not null)
            {
                _actionExecute.Invoke((TParam)parameter!);
            }
            else
            {
                using var l = LockButton();
                Task task = _dispatcher.TrueThreadInvokeAsync(() => _funcExecute!.Invoke((TParam)parameter!)).Unwrap();
                await task;
            }
        }
    }
}
