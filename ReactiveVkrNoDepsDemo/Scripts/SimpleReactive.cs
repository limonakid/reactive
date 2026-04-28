using System;
using System.Collections.Generic;

namespace ReactiveVkrNoDepsDemo
{
    public struct Unit
    {
        public static readonly Unit Default = new Unit();
    }

    public sealed class ActionDisposable : IDisposable
    {
        private Action _dispose;
        public ActionDisposable(Action dispose) => _dispose = dispose;
        public void Dispose()
        {
            if (_dispose == null) return;
            var action = _dispose;
            _dispose = null;
            action();
        }
    }

    public sealed class CompositeDisposable : IDisposable
    {
        private readonly List<IDisposable> _items = new List<IDisposable>();
        private bool _disposed;

        public void Add(IDisposable disposable)
        {
            if (disposable == null) return;
            if (_disposed)
            {
                disposable.Dispose();
                return;
            }
            _items.Add(disposable);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                _items[i]?.Dispose();
            }
            _items.Clear();
        }
    }

    public sealed class SimpleSubject<T>
    {
        private event Action<T> Published;

        public IDisposable Subscribe(Action<T> handler)
        {
            Published += handler;
            return new ActionDisposable(() => Published -= handler);
        }

        public void Publish(T value)
        {
            Published?.Invoke(value);
        }
    }

    public sealed class ReactiveProperty<T>
    {
        private T _value;
        private event Action<T> Changed;

        public ReactiveProperty(T initialValue)
        {
            _value = initialValue;
        }

        public T Value
        {
            get => _value;
            set
            {
                if (EqualityComparer<T>.Default.Equals(_value, value)) return;
                _value = value;
                Changed?.Invoke(_value);
            }
        }

        public IDisposable Subscribe(Action<T> handler, bool emitImmediately = true)
        {
            Changed += handler;
            if (emitImmediately)
            {
                handler(_value);
            }
            return new ActionDisposable(() => Changed -= handler);
        }
    }
}
