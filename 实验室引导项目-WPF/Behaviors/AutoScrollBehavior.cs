using System;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace LabGuideWpf.Behaviors
{
    /// <summary>
    /// ListBox 自动滚动到最新一行的附加行为（日志面板用）。
    /// 用法：&lt;ListBox behaviors:AutoScrollBehavior.IsEnabled="True" /&gt;
    /// </summary>
    public static class AutoScrollBehavior
    {
        public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(AutoScrollBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

        private static readonly DependencyProperty HookProperty = DependencyProperty.RegisterAttached(
            "Hook",
            typeof(ScrollHook),
            typeof(AutoScrollBehavior),
            new PropertyMetadata(null));

        public static void SetIsEnabled(DependencyObject element, bool value)
        {
            element.SetValue(IsEnabledProperty, value);
        }

        public static bool GetIsEnabled(DependencyObject element)
        {
            return (bool)element.GetValue(IsEnabledProperty);
        }

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var listBox = d as ListBox;
            if (listBox == null)
            {
                return;
            }

            if ((bool)e.NewValue)
            {
                listBox.Loaded += OnListBoxLoaded;
                listBox.Unloaded += OnListBoxUnloaded;
                if (listBox.IsLoaded)
                {
                    AttachHook(listBox);
                }
            }
            else
            {
                listBox.Loaded -= OnListBoxLoaded;
                listBox.Unloaded -= OnListBoxUnloaded;
                DetachHook(listBox);
            }
        }

        private static void OnListBoxLoaded(object sender, RoutedEventArgs e)
        {
            var listBox = (ListBox)sender;
            listBox.Loaded -= OnListBoxLoaded;
            AttachHook(listBox);
        }

        private static void OnListBoxUnloaded(object sender, RoutedEventArgs e)
        {
            DetachHook((ListBox)sender);
        }

        private static void AttachHook(ListBox listBox)
        {
            if (listBox.GetValue(HookProperty) != null)
            {
                return;
            }
            listBox.SetValue(HookProperty, new ScrollHook(listBox));
        }

        private static void DetachHook(ListBox listBox)
        {
            var hook = listBox.GetValue(HookProperty) as ScrollHook;
            if (hook != null)
            {
                hook.Detach();
                listBox.ClearValue(HookProperty);
            }
        }

        /// <summary>监听 Items 集合变化（VirtualizingStackPanel 下 Items 即 ItemCollection）</summary>
        private sealed class ScrollHook
        {
            private readonly ListBox _listBox;
            private readonly INotifyCollectionChanged _items;

            public ScrollHook(ListBox listBox)
            {
                _listBox = listBox;
                _items = listBox.Items as INotifyCollectionChanged;
                if (_items != null)
                {
                    _items.CollectionChanged += OnCollectionChanged;
                }
            }

            public void Detach()
            {
                if (_items != null)
                {
                    _items.CollectionChanged -= OnCollectionChanged;
                }
            }

            private void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
            {
                if (e.Action != NotifyCollectionChangedAction.Add)
                {
                    return;
                }

                // 等布局完成后再滚动，否则新增项还没有容器
                _listBox.Dispatcher.BeginInvoke(
                    new Action(ScrollToEnd),
                    DispatcherPriority.Background);
            }

            private void ScrollToEnd()
            {
                int count = _listBox.Items.Count;
                if (count > 0)
                {
                    _listBox.ScrollIntoView(_listBox.Items[count - 1]);
                }
            }
        }
    }
}
