using Cognex.VisionPro;
using Cognex.VisionPro.CalibFix;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LabGuideWpf.Models;
using LabGuideWpf.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace LabGuideWpf.ViewModels
{
    /// <summary>
    /// 9 点标定 ViewModel：PLC 到位信号 → 延时稳定 → 视觉取像素坐标 → 与机械坐标配对 → 求解并保存。
    /// 逻辑与原 NPointCalibrationFrm 一致。
    /// </summary>
    public partial class NPointCalibrationViewModel : LoggingViewModelBase
    {
        /// <summary>到位后防抖稳定延时（ms）</summary>
        private const int StabilizeDelayMs = 1000;

        /// <summary>9 点标定 RMS 误差阈值（VisionPro ComputedRMSError 单位：未标定像素）</summary>
        private const double MaxRmsErrorPx = 10.0;

        private const string CalibToolName = "CogCalibNPointToNPointTool1";

        private readonly IVisionService _vision;
        private readonly IPlcService _plc;

        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private CogCalibNPointToNPoint _calib;
        private bool _closed;

        public NPointCalibrationViewModel(
            IVisionService vision,
            IPlcService plc,
            IAppLogger logger,
            IUiDispatcher ui)
            : base(logger, ui)
        {
            _vision = vision ?? throw new ArgumentNullException(nameof(vision));
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));
        }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(StartListenCommand))]
        [NotifyCanExecuteChangedFor(nameof(ClearPointsCommand))]
        private bool isListening;

        [ObservableProperty]
        private string pointCountText = "0 / 9";

        [ObservableProperty]
        private string rmsText = "--";

        [ObservableProperty]
        private string calibrateStateText = "未标定";

        [ObservableProperty]
        private ICogRecord displayRecord;

        /// <summary>窗口加载时初始化标定工具引用</summary>
        public void Attach()
        {
            CogCalibNPointToNPointTool tool = _vision.IdentificationToolBlock?.Tools[CalibToolName] as CogCalibNPointToNPointTool;
            _calib = tool?.Calibration;

            if (_calib == null)
            {
                Log(LogLevel.Warning, "未找到九点标定工具 " + CalibToolName + "，标定功能不可用");
                return;
            }

            UpdatePointCount();
            Log("已就绪，点击“开始监听”后等待 PLC 到位信号");
        }

        /// <summary>窗口关闭：退订事件并取消进行中的延时</summary>
        public void Detach()
        {
            if (_closed)
            {
                return;
            }
            _closed = true;

            _plc.NPointCalibrationNoChanged -= OnNPointCalibrationNoChanged;

            try
            {
                _cts.Cancel();
            }
            catch
            {
                // 忽略重复取消
            }
        }

        private bool CanOperate()
        {
            return _calib != null && !_closed;
        }

        [RelayCommand(CanExecute = nameof(CanOperate))]
        private void StartListen()
        {
            _plc.NPointCalibrationNoChanged -= OnNPointCalibrationNoChanged;
            _plc.NPointCalibrationNoChanged += OnNPointCalibrationNoChanged;

            IsListening = true;
            Log(LogLevel.Success, "已开始监听 9 点标定到位事件");
        }

        [RelayCommand(CanExecute = nameof(CanOperate))]
        private void ClearPoints()
        {
            for (int i = _calib.NumPoints - 1; i > -1; i--)
            {
                _calib.DeletePointPair(i);
            }

            UpdatePointCount();
            RmsText = "--";
            CalibrateStateText = "未标定";
            Log("已清除全部标定点对");
        }

        private async void OnNPointCalibrationNoChanged(int no)
        {
            try
            {
                if (_calib == null || _closed)
                {
                    return;
                }

                // 1. 到位提示 + 防抖稳定
                Log($"{no} 次到位，等待稳定后开始识别");
                await Task.Delay(StabilizeDelayMs, _cts.Token);

                // 2. 后台线程执行标定视觉工具
                string runError = null;
                bool runOk = await Task.Run(() => _vision.Run(_vision.CalibrationToolBlock, out runError), _cts.Token);

                ICogRecord record = _vision.CreateDisplayRecord(_vision.CalibrationToolBlock, null);
                if (record != null)
                {
                    Ui.Post(() => DisplayRecord = record);
                }

                if (!runOk)
                {
                    Log(LogLevel.Error, $"{no}次识别NG：{runError ?? "未通过"}，已跳过本次点对");
                    return;
                }

                object xObj = _vision.CalibrationToolBlock.Outputs["X"]?.Value;
                object yObj = _vision.CalibrationToolBlock.Outputs["Y"]?.Value;
                if (xObj == null || yObj == null)
                {
                    Log(LogLevel.Error, $"{no}次识别NG：输出像素坐标 X/Y 为空");
                    return;
                }

                // 3. 像素坐标 + 当前机械坐标快照
                double x = Convert.ToDouble(xObj);
                double y = Convert.ToDouble(yObj);
                float mechX = _plc.PosX;
                float mechY = _plc.PosY;
                Log($"识别成功，像素坐标 x: {x:F3}, y: {y:F3}");

                // 4. 写入点对
                _calib.AddPointPair(x, y, mechX, mechY);
                Log($"已添加点对：像素({x:F3}, {y:F3}) ↔ 机械({mechX:F3}, {mechY:F3})");
                UpdatePointCount();

                // 5. 通知 PLC 进入下一点
                _plc.NPointCalibrationCheckNo = no;

                // 6. 满 9 点求解标定矩阵并校验 RMS
                if (no >= 9)
                {
                    Log("已达到 9 个点对，开始计算标定结果");
                    _calib.Calibrate();

                    if (!_calib.Calibrated)
                    {
                        CalibrateStateText = "求解失败";
                        Log(LogLevel.Error, "标定矩阵求解失败，请检查点对分布后重新标定");
                        return;
                    }

                    double rms = _calib.ComputedRMSError;
                    Ui.Post(() => RmsText = rms.ToString("F4"));
                    Log($"标定完成，RMS 误差 {rms:F4} px");

                    if (rms > MaxRmsErrorPx)
                    {
                        CalibrateStateText = "RMS 超限";
                        Log(LogLevel.Warning,
                            $"RMS 误差({rms:F4} px)超过阈值({MaxRmsErrorPx} px)，未覆盖保存 VPP，建议重新标定");
                        return;
                    }

                    _vision.SaveIdentification();
                    CalibrateStateText = "标定成功";
                    Log(LogLevel.Success, "标定结果已保存：" + Common.Vision.IdentificationTbPath);
                }
            }
            catch (OperationCanceledException)
            {
                // 窗口关闭主动取消延时，属于正常流程
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, $"第 {no} 次标定处理异常：" + ex.Message);
            }
        }

        private void UpdatePointCount()
        {
            int count = _calib == null ? 0 : Math.Max(0, _calib.NumPoints);
            Ui.Post(() => PointCountText = count + " / 9");
        }
    }
}
