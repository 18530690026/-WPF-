using System;

namespace LabGuideWpf.Models
{
    /// <summary>
    /// 一条运行日志（界面绑定用）
    /// </summary>
    public sealed class LogEntry
    {
        public LogEntry(DateTime time, LogLevel level, string message)
        {
            Time = time;
            Level = level;
            Message = message ?? string.Empty;
        }

        public DateTime Time { get; }

        public LogLevel Level { get; }

        public string Message { get; }

        /// <summary>界面上显示的时间戳</summary>
        public string TimeText
        {
            get { return Time.ToString("HH:mm:ss"); }
        }

        /// <summary>落盘时使用的完整一行</summary>
        public string ToFileLine()
        {
            return string.Format("[{0:HH:mm:ss.fff}] [{1}] {2}", Time, Level.ToString().ToUpperInvariant(), Message);
        }
    }
}
