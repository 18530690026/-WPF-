using Cognex.VisionPro;
using System;
using System.ComponentModel;
using System.Windows;
using WF = System.Windows.Forms;

namespace LabGuideWpf.Views
{
    /// <summary>
    /// 相机配置窗口（WPF 外壳 + Cognex CogAcqFifoEditV2 编辑器）。
    /// 关闭窗口时触发 OnSave，由主界面负责把结果回写到 VPP 文件。
    /// </summary>
    public partial class CameraConfigWindow : Window
    {
        private readonly CogAcqFifoEditV2 _editor;

        /// <summary>
        /// 保存时触发的事件
        /// </summary>
        public event Action<ICogAcqFifo> OnSave;

        public CameraConfigWindow(ICogAcqFifo fifo)
        {
            InitializeComponent();

            _editor = new CogAcqFifoEditV2
            {
                Dock = WF.DockStyle.Fill,
                SuspendElectricRuns = false
            };
            EditorHost.Child = _editor;

            if (fifo != null)
            {
                _editor.Subject.Operator = fifo;
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            OnSave?.Invoke(_editor.Subject?.Operator);
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            // 先断开宿主引用再释放 WinForms 控件，避免句柄残留
            EditorHost.Child = null;
            _editor.Dispose();
        }
    }
}
