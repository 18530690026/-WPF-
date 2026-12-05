using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LabGuideWpf.Services;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Net;

namespace LabGuideWpf.ViewModels
{
    /// <summary>
    /// 系统配置 ViewModel：基准点 / 旋转中心 / PLC 地址。
    /// 校验规则与原 SettingFrm 完全一致，保存时显式落盘 Config.ini。
    /// </summary>
    public partial class SettingViewModel : ObservableObject
    {
        private readonly IConfigService _config;
        private readonly IDialogService _dialog;

        /// <summary>true 表示窗口可以关闭（已保存或用户主动放弃修改）</summary>
        private bool _allowClose;

        public SettingViewModel(IConfigService config, IDialogService dialog)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));

            LoadFromConfig();
        }

        /// <summary>请求关闭窗口，参数 true 表示保存成功</summary>
        public event EventHandler<bool> RequestClose;

        [ObservableProperty]
        private string baseXText;

        [ObservableProperty]
        private string baseYText;

        [ObservableProperty]
        private string baseAText;

        [ObservableProperty]
        private string rotateCenterXText;

        [ObservableProperty]
        private string rotateCenterYText;

        [ObservableProperty]
        private string plcIpText;

        [ObservableProperty]
        private string errorMessage = string.Empty;

        [ObservableProperty]
        private bool hasError;

        private string _snapshot;

        private void LoadFromConfig()
        {
            BaseXText = _config.BaseX.ToString("0.###", CultureInfo.InvariantCulture);
            BaseYText = _config.BaseY.ToString("0.###", CultureInfo.InvariantCulture);
            BaseAText = _config.BaseA.ToString("0.###", CultureInfo.InvariantCulture);
            RotateCenterXText = _config.RotateCenterX.ToString("0.###", CultureInfo.InvariantCulture);
            RotateCenterYText = _config.RotateCenterY.ToString("0.###", CultureInfo.InvariantCulture);
            PlcIpText = _config.PlcIp;

            _snapshot = BuildSnapshot();
        }

        private string BuildSnapshot()
        {
            return string.Join("|", new[]
            {
                (BaseXText ?? string.Empty).Trim(),
                (BaseYText ?? string.Empty).Trim(),
                (BaseAText ?? string.Empty).Trim(),
                (RotateCenterXText ?? string.Empty).Trim(),
                (RotateCenterYText ?? string.Empty).Trim(),
                (PlcIpText ?? string.Empty).Trim()
            });
        }

        /// <summary>用户改了任意一个输入框就清掉上一轮的错误提示</summary>
        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);

            if (HasError && e.PropertyName != null && e.PropertyName.EndsWith("Text", StringComparison.Ordinal))
            {
                HasError = false;
                ErrorMessage = string.Empty;
            }
        }

        [RelayCommand]
        private void Save()
        {
            if (!TrySave())
            {
                return;
            }

            _allowClose = true;
            RequestClose?.Invoke(this, true);
        }

        [RelayCommand]
        private void Cancel()
        {
            _allowClose = true;
            RequestClose?.Invoke(this, false);
        }

        /// <summary>
        /// 窗口 Closing 时调用：有未保存修改则询问，返回 false 表示应取消关闭
        /// </summary>
        public bool CanClose()
        {
            if (_allowClose || BuildSnapshot() == _snapshot)
            {
                return true;
            }

            if (!_dialog.Confirm("参数已修改但尚未保存，是否保存后关闭？", "系统配置"))
            {
                return false;
            }

            if (!TrySave())
            {
                return false;
            }

            _allowClose = true;
            return true;
        }

        private bool TrySave()
        {
            if (!TryParseAll(out float baseX, out float baseY, out float baseA,
                             out float rotateCenterX, out float rotateCenterY,
                             out string plcIp, out string error))
            {
                ErrorMessage = error;
                HasError = true;
                return false;
            }

            _config.BaseX = baseX;
            _config.BaseY = baseY;
            _config.BaseA = baseA;
            _config.RotateCenterX = rotateCenterX;
            _config.RotateCenterY = rotateCenterY;
            _config.PlcIp = plcIp;
            _config.Save();

            _snapshot = BuildSnapshot();
            HasError = false;
            ErrorMessage = string.Empty;
            return true;
        }

        private bool TryParseAll(out float baseX, out float baseY, out float baseA,
                                 out float rotateCenterX, out float rotateCenterY,
                                 out string plcIp, out string error)
        {
            baseX = baseY = baseA = rotateCenterX = rotateCenterY = 0f;
            plcIp = (PlcIpText ?? string.Empty).Trim();
            error = null;

            if (!TryParseFloat(BaseXText, out baseX))
            {
                error = "基准点 X 必须为有效数字";
                return false;
            }
            if (!TryParseFloat(BaseYText, out baseY))
            {
                error = "基准点 Y 必须为有效数字";
                return false;
            }
            if (!TryParseFloat(BaseAText, out baseA))
            {
                error = "基准点 R（角度°）必须为有效数字";
                return false;
            }
            if (!TryParseFloat(RotateCenterXText, out rotateCenterX))
            {
                error = "旋转中心 X 必须为有效数字";
                return false;
            }
            if (!TryParseFloat(RotateCenterYText, out rotateCenterY))
            {
                error = "旋转中心 Y 必须为有效数字";
                return false;
            }
            if (!IPAddress.TryParse(plcIp, out _))
            {
                error = "PLC 地址不是合法的 IPv4 地址";
                return false;
            }

            return true;
        }

        private static bool TryParseFloat(string raw, out float value)
        {
            return float.TryParse((raw ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
