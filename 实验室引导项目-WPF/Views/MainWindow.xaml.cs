using LabGuideWpf.ViewModels;
using System.ComponentModel;
using System.Windows;

namespace LabGuideWpf.Views
{
    /// <summary>
    /// 主窗口。XAML 负责布局，交互逻辑全部在 MainViewModel 中。
    /// 代码后置只保留窗口生命周期回调（加载 / 关闭）。
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainViewModel viewModel)
            {
                await viewModel.InitializeAsync();
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (DataContext is MainViewModel viewModel)
            {
                viewModel.Cleanup();
            }
        }
    }
}
