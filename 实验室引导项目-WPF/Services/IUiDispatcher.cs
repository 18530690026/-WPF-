using System;
using System.Windows;
using System.Windows.Threading;

namespace LabGuideWpf.Services
{
    /// <summary>
    /// UI 线程调度抽象：让 ViewModel 不必直接依赖 WPF 的 Dispatcher（便于单元测试）
    /// </summary>
    public interface IUiDispatcher
    {
        bool IsOnUiThread { get; }

        void Post(Action action);
    }

    public sealed class WpfUiDispatcher : IUiDispatcher
    {
        public bool IsOnUiThread
        {
            get
            {
                Dispatcher dispatcher = Application.Current != null ? Application.Current.Dispatcher : null;
                return dispatcher == null || dispatcher.CheckAccess();
            }
        }

        public void Post(Action action)
        {
            if (action == null)
            {
                return;
            }

            Dispatcher dispatcher = Application.Current != null ? Application.Current.Dispatcher : null;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            {
                // 没有可用的消息循环（例如单元测试 / 退出过程中）直接执行，避免任务丢失
                action();
                return;
            }

            if (dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
            }
        }
    }
}
