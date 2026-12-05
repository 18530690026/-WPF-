using Cognex.VisionPro;
using LabGuideWpf.Views;
using System;
using System.Windows;

namespace LabGuideWpf.Services
{
    /// <summary>
    /// 窗口导航抽象：ViewModel 只负责“要打开哪个窗口”，不直接 new Window
    /// </summary>
    public interface IWindowService
    {
        /// <summary>系统配置（基准点 / 旋转中心 / PLC 地址）</summary>
        void ShowSetting();

        /// <summary>相机配置，target: "Identification" 或 "Calibration"</summary>
        void ShowCameraConfig(string target);

        /// <summary>作业（ToolBlock）配置，target: "Identification" 或 "Calibration"</summary>
        void ShowJobConfig(string target);

        /// <summary>拟合旋转中心</summary>
        void ShowFindRotateCenter();

        /// <summary>9 点标定</summary>
        void ShowNPointCalibration();
    }

    /// <summary>
    /// 窗口服务：负责创建子窗口、装配 ViewModel、并把“保存”回写到 VPP 文件。
    /// </summary>
    public sealed class WindowService : IWindowService
    {
        private const string TargetCalibration = "Calibration";

        private readonly IVisionService _vision;
        private readonly IPlcService _plc;
        private readonly IConfigService _config;
        private readonly IDialogService _dialog;
        private readonly IAppLogger _logger;
        private readonly IUiDispatcher _ui;

        public WindowService(
            IVisionService vision,
            IPlcService plc,
            IConfigService config,
            IDialogService dialog,
            IAppLogger logger,
            IUiDispatcher ui)
        {
            _vision = vision ?? throw new ArgumentNullException(nameof(vision));
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        }

        private static Window Owner
        {
            get { return Application.Current != null ? Application.Current.MainWindow : null; }
        }

        public void ShowSetting()
        {
            var viewModel = new ViewModels.SettingViewModel(_config, _dialog);
            var window = new SettingWindow { DataContext = viewModel, Owner = Owner };

            viewModel.RequestClose += (s, saved) =>
            {
                if (window.IsLoaded)
                {
                    window.DialogResult = saved;
                }
            };

            window.ShowDialog();
        }

        public void ShowCameraConfig(string target)
        {
            bool identification = !IsCalibration(target);
            ICogAcqFifo fifo = identification ? _vision.IdentificationFifo : _vision.CalibrationFifo;

            var window = new CameraConfigWindow(fifo) { Owner = Owner };
            window.OnSave += _ => Save(identification);
            window.ShowDialog();
        }

        public void ShowJobConfig(string target)
        {
            bool identification = !IsCalibration(target);
            Cognex.VisionPro.ToolBlock.CogToolBlock toolBlock =
                identification ? _vision.IdentificationToolBlock : _vision.CalibrationToolBlock;

            var window = new ToolBlockEditWindow(toolBlock) { Owner = Owner };
            window.OnSave += _ => Save(identification);
            window.ShowDialog();
        }

        public void ShowFindRotateCenter()
        {
            var viewModel = new ViewModels.FindRotateCenterViewModel(_vision, _plc, _config, _dialog, _logger, _ui);
            var window = new FindRotateCenterWindow { DataContext = viewModel, Owner = Owner };
            window.ShowDialog();
        }

        public void ShowNPointCalibration()
        {
            var viewModel = new ViewModels.NPointCalibrationViewModel(_vision, _plc, _logger, _ui);
            var window = new NPointCalibrationWindow { DataContext = viewModel, Owner = Owner };
            window.ShowDialog();
        }

        private static bool IsCalibration(string target)
        {
            return string.Equals(target, TargetCalibration, StringComparison.OrdinalIgnoreCase);
        }

        private void Save(bool identification)
        {
            if (identification)
            {
                _vision.SaveIdentification();
            }
            else
            {
                _vision.SaveCalibration();
            }
        }
    }
}
