using Cognex.VisionPro;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LabGuideWpf.Services;
using System;
using System.Globalization;

namespace LabGuideWpf.ViewModels
{
    /// <summary>
    /// 拟合旋转中心 ViewModel：PLC 触发三次旋转 → 每次识别取点 → 三点拟合圆心。
    /// 算法与原 FindRotateCenterFrm 保持一致（含共线/重合的除零保护）。
    /// </summary>
    public partial class FindRotateCenterViewModel : LoggingViewModelBase
    {
        private const string CalibOutputRecordKey = "CogCalibNPointToNPointTool1.OutputImage";

        private readonly IVisionService _vision;
        private readonly IPlcService _plc;
        private readonly IConfigService _config;
        private readonly IDialogService _dialog;

        private float _x1, _y1;
        private float _x2, _y2;
        private float _x3, _y3;
        private float _cx, _cy;

        private bool _subscribed;

        public FindRotateCenterViewModel(
            IVisionService vision,
            IPlcService plc,
            IConfigService config,
            IDialogService dialog,
            IAppLogger logger,
            IUiDispatcher ui)
            : base(logger, ui)
        {
            _vision = vision ?? throw new ArgumentNullException(nameof(vision));
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));
        }

        [ObservableProperty]
        private string point1Text = "X: -- , Y: --";

        [ObservableProperty]
        private string point2Text = "X: -- , Y: --";

        [ObservableProperty]
        private string point3Text = "X: -- , Y: --";

        [ObservableProperty]
        private string centerText = "X: -- , Y: --";

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveCenterCommand))]
        private bool hasValidCenter;

        [ObservableProperty]
        private ICogRecord displayRecord;

        /// <summary>窗口加载时挂接 PLC 事件（只订阅一次）</summary>
        public void Attach()
        {
            if (_subscribed)
            {
                return;
            }
            _subscribed = true;
            _plc.CenterCalibrationNoChanged += OnCenterCalibrationNoChanged;
            Log("已进入旋转中心标定，等待 PLC 触发拍照");
        }

        /// <summary>窗口关闭时退订，避免全局单例事件持有已关闭窗口的引用</summary>
        public void Detach()
        {
            if (!_subscribed)
            {
                return;
            }
            _subscribed = false;
            _plc.CenterCalibrationNoChanged -= OnCenterCalibrationNoChanged;
        }

        private void OnCenterCalibrationNoChanged(int num)
        {
            try
            {
                Log($"{num} 次旋转到位");

                bool runOk = _vision.Run(_vision.IdentificationToolBlock, out string runError);

                ICogRecord record = _vision.CreateDisplayRecord(_vision.IdentificationToolBlock, CalibOutputRecordKey);
                if (record != null)
                {
                    Ui.Post(() => DisplayRecord = record);
                }

                if (!runOk)
                {
                    Log($"{num}次识别NG：{runError}，未发送确认编号");
                    return;
                }

                object xObj = _vision.IdentificationToolBlock.Outputs["X"]?.Value;
                object yObj = _vision.IdentificationToolBlock.Outputs["Y"]?.Value;
                if (xObj == null || yObj == null)
                {
                    Log($"{num}次识别NG：输出坐标 X/Y 为空");
                    return;
                }

                float x = Convert.ToSingle(xObj);
                float y = Convert.ToSingle(yObj);
                Log($"{num} 次识别完成");

                if (num == 1)
                {
                    _x1 = x;
                    _y1 = y;
                    HasValidCenter = false;
                    Ui.Post(() => Point1Text = Format(x, y));
                }
                else if (num == 2)
                {
                    _x2 = x;
                    _y2 = y;
                    Ui.Post(() => Point2Text = Format(x, y));
                }
                else if (num == 3)
                {
                    _x3 = x;
                    _y3 = y;
                    Ui.Post(() => Point3Text = Format(x, y));
                }

                Log("目标位置采集完成，发起下次旋转");
                _plc.CenterCalibrationCheckNo = num;

                if (num == 3)
                {
                    Log("三次旋转完成，开始计算圆心");
                    if (TryCalcCircleCenter(_x1, _y1, _x2, _y2, _x3, _y3, out _cx, out _cy))
                    {
                        HasValidCenter = true;
                        Ui.Post(() => CenterText = Format(_cx, _cy));
                        Log($"圆心拟合成功：X={_cx:F3}, Y={_cy:F3}");
                    }
                    else
                    {
                        HasValidCenter = false;
                        Ui.Post(() => CenterText = "拟合失败（三点共线或重合）");
                        Log("圆心拟合失败：三点近似共线或存在重合点，请增大旋转角度后重测");
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"第 {num} 次旋转中心标定异常：" + ex.Message);
            }
        }

        private bool CanSaveCenter()
        {
            return HasValidCenter
                   && !float.IsNaN(_cx) && !float.IsInfinity(_cx)
                   && !float.IsNaN(_cy) && !float.IsInfinity(_cy);
        }

        [RelayCommand(CanExecute = nameof(CanSaveCenter))]
        private void SaveCenter()
        {
            _config.RotateCenterX = _cx;
            _config.RotateCenterY = _cy;
            _config.Save();

            Log(Models.LogLevel.Success, $"已保存旋转中心：X={_cx:F3}, Y={_cy:F3}");
            _dialog.ShowInfo($"旋转中心已保存到配置文件。\r\n\r\nX: {_cx:F3}\r\nY: {_cy:F3}", "保存成功");
        }

        private static string Format(float x, float y)
        {
            return string.Format(CultureInfo.InvariantCulture, "X: {0:F2} , Y: {1:F2}", x, y);
        }

        /// <summary>
        /// 三点求圆心（行列式判零，防止三点共线或重合导致除零）
        /// </summary>
        private static bool TryCalcCircleCenter(float px1, float py1, float px2, float py2, float px3, float py3,
                                                out float x, out float y)
        {
            double a = px1 - px2;
            double b = py1 - py2;
            double c = px1 - px3;
            double d = py1 - py3;
            double denom = a * d - b * c;

            if (Math.Abs(denom) < 1e-6)
            {
                x = 0;
                y = 0;
                return false;
            }

            double e = ((px1 * px1 - px2 * px2) - (py2 * py2 - py1 * py1)) / 2.0;
            double f = ((px1 * px1 - px3 * px3) - (py3 * py3 - py1 * py1)) / 2.0;

            x = (float)((e * d - b * f) / denom);
            y = (float)((a * f - e * c) / denom);

            return !float.IsNaN(x) && !float.IsInfinity(x) && !float.IsNaN(y) && !float.IsInfinity(y);
        }
    }
}
