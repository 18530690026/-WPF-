using LabGuideWpf.Models;
using System;
using System.IO;
using System.Text;

namespace LabGuideWpf.Services
{
    /// <summary>
    /// 日志落盘服务（界面上的日志由 ViewModel 维护，这里只负责写文件）
    /// </summary>
    public interface IAppLogger
    {
        void Write(LogLevel level, string message);
    }

    /// <summary>
    /// 按天滚动的文本日志：Logs\yyyy-MM-dd.log
    /// </summary>
    public sealed class FileLogger : IAppLogger
    {
        private readonly object _lock = new object();

        public void Write(LogLevel level, string message)
        {
            try
            {
                var entry = new LogEntry(DateTime.Now, level, message);
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
                string logFile = Path.Combine(logDir, DateTime.Now.ToString("yyyy-MM-dd") + ".log");

                lock (_lock)
                {
                    if (!Directory.Exists(logDir))
                    {
                        Directory.CreateDirectory(logDir);
                    }
                    File.AppendAllText(logFile, entry.ToFileLine() + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch
            {
                // 日志落盘失败不得影响主业务流程
            }
        }
    }
}
