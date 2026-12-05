using LabGuideWpf.ViewModels;
using System;
using System.Windows;

namespace LabGuideWpf.Views
{
    /// <summary>拟合旋转中心窗口（纯 View，绑定 FindRotateCenterViewModel）</summary>
    public partial class FindRotateCenterWindow : Window
    {
        public FindRotateCenterWindow()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is FindRotateCenterViewModel viewModel)
            {
                viewModel.Attach();
            }
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            if (DataContext is FindRotateCenterViewModel viewModel)
            {
                viewModel.Detach();
            }
        }
    }
}
