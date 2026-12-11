using System;
using System.Collections.Generic;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 全局浮层拦截与桌面端键盘/鼠标快捷键分发。
    /// </summary>
    public static class AppShortcuts
    {
        private static readonly List<Func<bool>> OverlayStack = new List<Func<bool>>();
        private static Action _onRefresh;
        private static Action _onSearch;
        private static Action _onPrevPage;
        private static Action _onNextPage;

#if WINDOWS_APP
        private static bool _attached;
#endif

        public static void PushOverlay(Func<bool> dismiss)
        {
            if (dismiss == null) return;
            OverlayStack.Remove(dismiss);
            OverlayStack.Add(dismiss);
        }

        public static void PopOverlay(Func<bool> dismiss)
        {
            if (dismiss == null) return;
            OverlayStack.Remove(dismiss);
        }

        public static bool TryDismissOverlay()
        {
            for (int i = OverlayStack.Count - 1; i >= 0; i--)
            {
                var handler = OverlayStack[i];
                if (handler != null && handler())
                {
                    return true;
                }
            }
            return false;
        }

        public static void RegisterPageActions(Action onRefresh, Action onSearch = null, Action onPrevPage = null, Action onNextPage = null)
        {
            _onRefresh = onRefresh;
            _onSearch = onSearch;
            _onPrevPage = onPrevPage;
            _onNextPage = onNextPage;
        }

        public static void ClearPageActions()
        {
            _onRefresh = null;
            _onSearch = null;
            _onPrevPage = null;
            _onNextPage = null;
            OverlayStack.Clear();
        }

#if WINDOWS_APP
        public static void AttachWindow()
        {
            if (_attached || Window.Current == null || Window.Current.CoreWindow == null)
            {
                return;
            }
            _attached = true;
            var core = Window.Current.CoreWindow;
            core.Dispatcher.AcceleratorKeyActivated += OnAcceleratorKeyActivated;
            core.PointerPressed += OnPointerPressed;
        }

        private static bool IsTextInputFocused()
        {
            var focused = FocusManager.GetFocusedElement();
            return focused is TextBox || focused is PasswordBox || focused is RichEditBox;
        }

        private static bool IsKeyDown(VirtualKey key)
        {
            var window = Window.Current;
            if (window == null || window.CoreWindow == null) return false;
            return (window.CoreWindow.GetKeyState(key) & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;
        }

        private static void OnAcceleratorKeyActivated(CoreDispatcher sender, AcceleratorKeyEventArgs args)
        {
            if (args.EventType != CoreAcceleratorKeyEventType.KeyDown &&
                args.EventType != CoreAcceleratorKeyEventType.SystemKeyDown)
            {
                return;
            }

            var key = args.VirtualKey;
            bool alt = IsKeyDown(VirtualKey.Menu);
            bool ctrl = IsKeyDown(VirtualKey.Control);

            if (key == VirtualKey.Escape)
            {
                if (TryDismissOverlay())
                {
                    args.Handled = true;
                }
                return;
            }

            if (alt && key == VirtualKey.Left)
            {
                if (!TryDismissOverlay())
                {
                    Nav.Back();
                }
                args.Handled = true;
                return;
            }

            if (key == VirtualKey.F5 && _onRefresh != null)
            {
                _onRefresh();
                args.Handled = true;
                return;
            }

            if (ctrl && key == VirtualKey.F)
            {
                if (_onSearch != null)
                {
                    _onSearch();
                }
                else
                {
                    Nav.Go(typeof(DiscuzAssistant.Pages.LibraryPage));
                }
                args.Handled = true;
                return;
            }

            if (!alt && !ctrl && !IsTextInputFocused())
            {
                if (key == VirtualKey.Left && _onPrevPage != null)
                {
                    _onPrevPage();
                    args.Handled = true;
                }
                else if (key == VirtualKey.Right && _onNextPage != null)
                {
                    _onNextPage();
                    args.Handled = true;
                }
            }
        }

        private static void OnPointerPressed(CoreWindow sender, PointerEventArgs args)
        {
            if (args.CurrentPoint.Properties.IsXButton1Pressed)
            {
                if (!TryDismissOverlay())
                {
                    Nav.Back();
                }
                args.Handled = true;
            }
        }
#endif
    }
}
