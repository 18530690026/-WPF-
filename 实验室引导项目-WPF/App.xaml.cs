using LabGuideWpf.Services;
using LabGuideWpf.ViewModels;
using LabGuideWpf.Views;
using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace LabGuideWpf
{
    /// <summary>
    /// 应用程序入口（组合根）。
    /// 依赖关系在这里一次性装配：Service → ViewModel → View，ViewModel 内部不 new 窗口、不碰控件。
    /// </summary>
    public partial class App : Application
    {
        private static readonly object _fatalLogLock = new object();

        protected override void OnStartup(StartupEventArgs e)
        {
            // Cognex 的可视化控件是 WinForms / ActiveX 控件，必须先初始化 WinForms 视觉样式
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

            // 兜底：UI 线程未处理异常时给出提示并落盘，避免工控现场直接闪退无痕迹
            DispatcherUnhandledException += OnDispatcherUnhandledException;

            base.OnStartup(e);

            // ---------- 服务层 ----------
            var logger = new FileLogger();
            var uiDispatcher = new WpfUiDispatcher();
            var config = new ConfigService();
            var vision = new VisionService();
            var plc = new PlcService();
            var dialog = new DialogService();
            var windows = new WindowService(vision, plc, config, dialog, logger, uiDispatcher);

            // ---------- ViewModel ----------
            var mainViewModel = new MainViewModel(vision, plc, config, windows, dialog, logger, uiDispatcher);

            // ---------- View ----------
            var window = new MainWindow { DataContext = mainViewModel };
            MainWindow = window;

            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteFatalLog(e.Exception);

            MessageBox.Show(
                "程序发生未处理异常：\r\n" + e.Exception.Message + "\r\n\r\n详细信息已写入 Logs 目录。",
                "未处理异常",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            // 标记为已处理，避免线程被终止导致界面直接消失
            e.Handled = true;
        }

        private static void WriteFatalLog(Exception ex)
        {
            try
            {
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
                string logFile = Path.Combine(logDir, DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                lock (_fatalLogLock)
                {
                    if (!Directory.Exists(logDir))
                    {
                        Directory.CreateDirectory(logDir);
                    }
                    File.AppendAllText(
                        logFile,
                        $"[{DateTime.Now:HH:mm:ss.fff}] [FATAL] {ex}{Environment.NewLine}",
                        Encoding.UTF8);
                }
            }
            catch
            {
                // 异常日志落盘失败不应再次抛出
            }
        }
    }
}
