using LabGuideWpf.ViewModels;
using System.ComponentModel;
using System.Windows;

namespace LabGuideWpf.Views
{
    /// <summary>系统配置窗口（纯 View，绑定 SettingViewModel）</summary>
    public partial class SettingWindow : Window
    {
        public SettingWindow()
        {
            InitializeComponent();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (DataContext is SettingViewModel viewModel && !viewModel.CanClose())
            {
                e.Cancel = true;
            }
        }
    }
}
