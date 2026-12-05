using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LabGuideWpf.Behaviors
{
    /// <summary>
    /// 让系统标题栏跟随深色头部配色（Win10 1903+ / Win11 生效，老系统自动忽略）。
    /// 用法：&lt;Window behaviors:DarkTitleBarBehavior.IsEnabled="True" /&gt;
    /// </summary>
    public static class DarkTitleBarBehavior
    {
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;

        public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(DarkTitleBarBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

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
            var window = d as Window;
            if (window == null)
            {
                return;
            }

            if ((bool)e.NewValue)
            {
                if (new WindowInteropHelper(window).Handle != IntPtr.Zero)
                {
                    Apply(window);
                }
                else
                {
                    window.SourceInitialized += OnSourceInitialized;
                }
            }
            else
            {
                window.SourceInitialized -= OnSourceInitialized;
            }
        }

        private static void OnSourceInitialized(object sender, EventArgs e)
        {
            var window = sender as Window;
            if (window != null)
            {
                window.SourceInitialized -= OnSourceInitialized;
                Apply(window);
            }
        }

        private static void Apply(Window window)
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(window).Handle;
                if (handle == IntPtr.Zero)
                {
                    return;
                }

                int enabled = 1;
                if (DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
                {
                    // 旧版本 Windows 10 使用 19 号属性
                    DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref enabled, sizeof(int));
                }
            }
            catch
            {
                // 系统不支持时保持默认标题栏即可
            }
        }

        [DllImport("dwmapi.dll", SetLastError = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int attributeValue, int size);
    }
}
