using Cognex.VisionPro.ToolBlock;
using System;
using System.ComponentModel;
using System.Windows;
using WF = System.Windows.Forms;

namespace LabGuideWpf.Views
{
    /// <summary>
    /// 作业编辑窗口（WPF 外壳 + Cognex CogToolBlockEditV2 编辑器）。
    /// 关闭窗口时触发 OnSave，由主界面负责把结果回写到 VPP 文件。
    /// </summary>
    public partial class ToolBlockEditWindow : Window
    {
        private readonly CogToolBlockEditV2 _editor;

        /// <summary>
        /// 保存TB时触发
        /// </summary>
        public event Action<CogToolBlock> OnSave;

        public ToolBlockEditWindow(CogToolBlock tb)
        {
            InitializeComponent();

            _editor = new CogToolBlockEditV2
            {
                Dock = WF.DockStyle.Fill,
                AllowDrop = true,
                ShowNodeToolTips = true,
                SuspendElectricRuns = false
            };
            EditorHost.Child = _editor;

            if (tb != null)
            {
                _editor.Subject = tb;
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            OnSave?.Invoke(_editor.Subject);
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            // 先断开宿主引用再释放 WinForms 控件，避免句柄残留
            EditorHost.Child = null;
            _editor.Dispose();
        }
    }
}
