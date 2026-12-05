using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LabGuideWpf.Models;
using LabGuideWpf.Services;
using System;
using System.Collections.ObjectModel;

namespace LabGuideWpf.ViewModels
{
    /// <summary>
    /// 带日志能力的 ViewModel 基类：
    /// 同时把日志写入文件（IAppLogger）与界面集合（Logs），并做长度上限保护。
    /// </summary>
    public abstract partial class LoggingViewModelBase : ObservableObject
    {
        /// <summary>界面最多保留的日志条数，防止长时间运行内存增长</summary>
        protected const int MaxLogItems = 300;

        private readonly IAppLogger _logger;
        private readonly IUiDispatcher _ui;

        protected LoggingViewModelBase(IAppLogger logger, IUiDispatcher ui)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        }

        /// <summary>界面日志（绑定到 ListBox）</summary>
        public ObservableCollection<LogEntry> Logs { get; } = new ObservableCollection<LogEntry>();

        protected IUiDispatcher Ui
        {
            get { return _ui; }
        }

        /// <summary>写入一条日志，级别按内容自动推断</summary>
        protected void Log(string message)
        {
            Log(DetectLevel(message), message);
        }

        /// <summary>写入一条指定级别的日志</summary>
        protected void Log(LogLevel level, string message)
        {
            var entry = new LogEntry(DateTime.Now, level, message);
            _logger.Write(level, message);

            _ui.Post(() =>
            {
                if (Logs.Count >= MaxLogItems)
                {
                    Logs.RemoveAt(0);
                }
                Logs.Add(entry);
            });
        }

        /// <summary>清空界面日志命令（各窗口日志面板的「清空」按钮共用）</summary>
        [RelayCommand]
        private void ClearLogEntries()
        {
            ClearLog();
        }

        /// <summary>清空界面日志（不影响已落盘的文件日志）</summary>
        protected void ClearLog()
        {
            _ui.Post(() => Logs.Clear());
        }

        private static LogLevel DetectLevel(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return LogLevel.Info;
            }

            if (message.IndexOf("失败", StringComparison.Ordinal) >= 0
                || message.IndexOf("异常", StringComparison.Ordinal) >= 0
                || message.IndexOf("错误", StringComparison.Ordinal) >= 0
                || message.IndexOf("NG", StringComparison.Ordinal) >= 0)
            {
                return LogLevel.Error;
            }

            if (message.IndexOf("警告", StringComparison.Ordinal) >= 0
                || message.IndexOf("未连接", StringComparison.Ordinal) >= 0
                || message.IndexOf("未就绪", StringComparison.Ordinal) >= 0
                || message.IndexOf("未加载", StringComparison.Ordinal) >= 0
                || message.IndexOf("忽略", StringComparison.Ordinal) >= 0)
            {
                return LogLevel.Warning;
            }

            if (message.IndexOf("成功", StringComparison.Ordinal) >= 0
                || message.IndexOf("完成", StringComparison.Ordinal) >= 0
                || message.IndexOf("已保存", StringComparison.Ordinal) >= 0)
            {
                return LogLevel.Success;
            }

            return LogLevel.Info;
        }
    }
}
