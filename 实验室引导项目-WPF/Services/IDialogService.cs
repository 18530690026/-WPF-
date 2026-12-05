using System.Linq;
using System.Windows;

namespace LabGuideWpf.Services
{
    /// <summary>
    /// 消息提示抽象：ViewModel 不直接弹 MessageBox，便于替换为自定义提示窗或单元测试
    /// </summary>
    public interface IDialogService
    {
        void ShowInfo(string message, string title = "提示");

        void ShowWarning(string message, string title = "提示");

        void ShowError(string message, string title = "错误");

        bool Confirm(string message, string title = "确认");
    }

    public sealed class DialogService : IDialogService
    {
        public void ShowInfo(string message, string title = "提示")
        {
            MessageBox.Show(Owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public void ShowWarning(string message, string title = "提示")
        {
            MessageBox.Show(Owner, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public void ShowError(string message, string title = "错误")
        {
            MessageBox.Show(Owner, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        public bool Confirm(string message, string title = "确认")
        {
            return MessageBox.Show(Owner, message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question)
                   == MessageBoxResult.OK;
        }

        private static Window Owner
        {
            get
            {
                Window active = Application.Current != null ? Application.Current.Windows
                    .OfType<Window>()
                    .FirstOrDefault(w => w.IsActive) : null;
                return active ?? (Application.Current != null ? Application.Current.MainWindow : null);
            }
        }
    }
}
