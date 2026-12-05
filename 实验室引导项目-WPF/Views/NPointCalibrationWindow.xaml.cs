using LabGuideWpf.ViewModels;
using System;
using System.Windows;

namespace LabGuideWpf.Views
{
    /// <summary>九点标定窗口（纯 View，绑定 NPointCalibrationViewModel）</summary>
    public partial class NPointCalibrationWindow : Window
    {
        public NPointCalibrationWindow()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is NPointCalibrationViewModel viewModel)
            {
                viewModel.Attach();
            }
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            if (DataContext is NPointCalibrationViewModel viewModel)
            {
                viewModel.Detach();
            }
        }
    }
}
