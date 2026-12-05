using Cognex.VisionPro;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LabGuideWpf.Models;
using LabGuideWpf.Services;
using System;
using System.Threading;
using System.Threading.Tasks;
using Timer = System.Timers.Timer;

namespace LabGuideWpf.ViewModels
{
    /// <summary>
    /// 主界面 ViewModel：视觉识别 + 机械手偏移下发 + 设备状态。
    /// 业务算法与原 Form1.testing() 保持一致，差异仅在于：
    ///   ① 界面状态通过数据绑定更新（不再直接操作控件）；
    ///   ② 线程切换、弹窗、窗口打开全部通过服务抽象完成。
    /// </summary>
    public partial class MainViewModel : LoggingViewModelBase
    {
        /// <summary>识别 ToolBlock 中用于显示的图像子记录</summary>
        private const string CalibOutputRecordKey = "CogCalibNPointToNPointTool1.OutputImage";

        private readonly IVisionService _vision;
        private readonly IPlcService _plc;
        private readonly IConfigService _config;
        private readonly IWindowService _windows;
        private readonly IDialogService _dialog;

        private Timer _clockTimer;

        /// <summary>0/1 自旋锁：防止手动测试与 PLC 触发并发重入同一检测流程</summary>
        private int _isTesting;

        private bool _initialized;
        private bool _closed;

        public MainViewModel(
            IVisionService vision,
            IPlcService plc,
            IConfigService config,
            IWindowService windows,
            IDialogService dialog,
            IAppLogger logger,
            IUiDispatcher ui)
            : base(logger, ui)
        {
            _vision = vision ?? throw new ArgumentNullException(nameof(vision));
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _windows = windows ?? throw new ArgumentNullException(nameof(windows));
            _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));

            ClockText = DateTime.Now.ToString("MM-dd  HH:mm:ss");
        }

        #region 可绑定状态

        [ObservableProperty]
        private bool isVppLoaded;

        [ObservableProperty]
        private string vppStateText = "VPP 未加载";

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ConnectPlcCommand))]
        [NotifyCanExecuteChangedFor(nameof(DisconnectPlcCommand))]
        private bool isPlcConnected;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ConnectPlcCommand))]
        [NotifyCanExecuteChangedFor(nameof(DisconnectPlcCommand))]
        private bool isPlcConnecting;

        [ObservableProperty]
        private string plcStateText = "PLC 未连接";

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(StartLiveCommand))]
        [NotifyCanExecuteChangedFor(nameof(StopLiveCommand))]
        private bool isLivePreviewRunning;

        /// <summary>绑到 CogDisplayHost.LiveFifo：非空即开始预览，置空即停止</summary>
        [ObservableProperty]
        private ICogAcqFifo liveFifo;

        /// <summary>绑到 CogDisplayHost.Record：识别画面</summary>
        [ObservableProperty]
        private ICogRecord identificationRecord;

        [ObservableProperty]
        private string clockText = "--";

        [ObservableProperty]
        private string posXText = "--";

        [ObservableProperty]
        private string posYText = "--";

        [ObservableProperty]
        private string posRText = "--";

        [ObservableProperty]
        private string lastAngleText = "--";

        [ObservableProperty]
        private string lastOffsetRText = "--";

        [ObservableProperty]
        private string lastOffsetXText = "--";

        [ObservableProperty]
        private string lastOffsetYText = "--";

        [ObservableProperty]
        private string lastRunTimeText = "尚未执行";

        [ObservableProperty]
        private string runStateText = "待机";

        [ObservableProperty]
        private RunState runPhase = RunState.Idle;

        #endregion

        #region 生命周期

        /// <summary>窗口加载完成后调用（由 View 的 Loaded 事件触发一次）</summary>
        [RelayCommand]
        public async Task InitializeAsync()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;

            _plc.CommunicationError += OnPlcCommunicationError;
            _plc.MeasureNoChanged += OnMeasureNoChanged;

            StartClock();

            Log("系统启动，开始加载视觉作业文件");
            Task loadTask = LoadVppAsync();
            await ConnectPlcAsync();
            await loadTask;
        }

        /// <summary>窗口关闭时调用：退订事件、停止定时器、释放设备</summary>
        public void Cleanup()
        {
            if (_closed)
            {
                return;
            }
            _closed = true;

            _plc.MeasureNoChanged -= OnMeasureNoChanged;
            _plc.CommunicationError -= OnPlcCommunicationError;

            if (_clockTimer != null)
            {
                _clockTimer.Stop();
                _clockTimer.Dispose();
                _clockTimer = null;
            }

            try
            {
                LiveFifo = null;
            }
            catch
            {
                // 忽略预览停止异常
            }

            _plc.Disconnect();
            _vision.DisconnectCameras();

            try
            {
                _config.Save();
            }
            catch
            {
                // 忽略关闭时配置保存异常
            }
        }

        private void StartClock()
        {
            _clockTimer = new Timer(1000) { AutoReset = true };
            _clockTimer.Elapsed += (s, e) => Ui.Post(TickStatus);
            _clockTimer.Start();
            TickStatus();
        }

        private void TickStatus()
        {
            ClockText = DateTime.Now.ToString("MM-dd  HH:mm:ss");
            PosXText = _plc.PosX.ToString("F3");
            PosYText = _plc.PosY.ToString("F3");
            PosRText = _plc.PosR.ToString("F3");
            RefreshConnectionState();
        }

        #endregion

        #region VPP 加载

        private async Task LoadVppAsync()
        {
            try
            {
                await _vision.LoadAsync();

                IsVppLoaded = true;
                VppStateText = "VPP 已加载";
                Log(LogLevel.Success, "视觉作业文件加载完成");

                StartLiveCommand.NotifyCanExecuteChanged();
                CaptureCommand.NotifyCanExecuteChanged();
                OpenCameraConfigCommand.NotifyCanExecuteChanged();
                OpenJobConfigCommand.NotifyCanExecuteChanged();
                OpenFindRotateCenterCommand.NotifyCanExecuteChanged();
                OpenNPointCalibrationCommand.NotifyCanExecuteChanged();
            }
            catch (Exception ex)
            {
                IsVppLoaded = false;
                VppStateText = "VPP 加载失败";
                Log(LogLevel.Error, "VPP 加载失败：" + ex.Message);
            }
        }

        #endregion

        #region PLC

        private bool CanConnectPlc()
        {
            return !IsPlcConnected && !IsPlcConnecting;
        }

        private bool CanDisconnectPlc()
        {
            return IsPlcConnected || IsPlcConnecting;
        }

        [RelayCommand(CanExecute = nameof(CanConnectPlc))]
        private async Task ConnectPlcAsync()
        {
            IsPlcConnecting = true;
            Log("正在连接 PLC（" + _config.PlcIp + "）");
            try
            {
                await _plc.ConnectAsync(_config.PlcIp, 0, 1);
                Log(LogLevel.Success, "PLC 连接成功");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, "PLC 连接失败：" + ex.Message);
            }
            finally
            {
                IsPlcConnecting = false;
                RefreshConnectionState();
            }
        }

        [RelayCommand(CanExecute = nameof(CanDisconnectPlc))]
        private void DisconnectPlc()
        {
            _plc.Disconnect();
            RefreshConnectionState();
            Log("PLC 已断开连接");
        }

        private void RefreshConnectionState()
        {
            bool connected = _plc.IsConnected;

            if (IsPlcConnecting && !connected)
            {
                IsPlcConnected = false;
                PlcStateText = "PLC 连接中…";
                return;
            }

            IsPlcConnected = connected;
            PlcStateText = connected ? "PLC 已连接" : "PLC 未连接";
        }

        private void OnPlcCommunicationError(string message)
        {
            Log(LogLevel.Warning, message);
        }

        #endregion

        #region 实时预览

        private bool CanStartLive()
        {
            return IsVppLoaded && !IsLivePreviewRunning;
        }

        private bool CanStopLive()
        {
            return IsLivePreviewRunning;
        }

        [RelayCommand(CanExecute = nameof(CanStartLive))]
        private void StartLive()
        {
            ICogAcqFifo fifo = _vision.IdentificationFifo;
            if (fifo == null)
            {
                Log(LogLevel.Warning, "识别相机未就绪，无法开启实时预览");
                return;
            }

            LiveFifo = fifo;
            IsLivePreviewRunning = true;
            Log("已开启实时预览");
        }

        [RelayCommand(CanExecute = nameof(CanStopLive))]
        private void StopLive()
        {
            LiveFifo = null;
            IsLivePreviewRunning = false;
            Log("已停止实时预览");
        }

        #endregion

        #region 手动测试

        private bool CanCapture()
        {
            return IsVppLoaded;
        }

        /// <summary>相机 / 作业 / 标定窗口都依赖已加载的 VPP，未加载时按钮置灰</summary>
        private bool CanUseVision()
        {
            return IsVppLoaded;
        }

        /// <summary>手动拍照测试，参数为拍照序号（"1" / "2"）</summary>
        [RelayCommand(CanExecute = nameof(CanCapture))]
        private void Capture(string index)
        {
            if (!int.TryParse(index, out int no))
            {
                return;
            }
            Task.Run(() => RunDetection(no));
        }

        /// <summary>PLC 触发入口（轮询线程回调）</summary>
        private void OnMeasureNoChanged(int no)
        {
            Task.Run(() => RunDetection(no));
        }

        /// <summary>
        /// 一次完整检测：视觉识别 → 刚体旋转变换求偏移 → 写 PLC → 发确认编号
        /// </summary>
        private void RunDetection(int num)
        {
            if (Interlocked.CompareExchange(ref _isTesting, 1, 0) != 0)
            {
                Log(LogLevel.Warning, $"上次检测尚未完成，忽略本次({num})重复触发");
                return;
            }

            try
            {
                SetRunState(RunState.Running, $"{num} 次识别中");
                Log($"开始第 {num} 次检测");

                // 1. 视觉识别并校验 RunStatus
                bool runOk = _vision.Run(_vision.IdentificationToolBlock, out string runError);

                // 2. 无论 OK/NG 都刷新识别画面，便于现场排查
                ICogRecord record = _vision.CreateDisplayRecord(_vision.IdentificationToolBlock, CalibOutputRecordKey);
                if (record != null)
                {
                    Ui.Post(() => IdentificationRecord = record);
                }

                if (!runOk)
                {
                    SetRunState(RunState.Ng, "识别 NG");
                    Log(LogLevel.Error, $"{num}次检测NG：{runError}（未下发偏移与确认号）");
                    return;
                }

                // 3. 安全取输出参数，避免识别失败时拿到空引用或旧值
                object angleObj = _vision.IdentificationToolBlock.Outputs["Angle"]?.Value;
                object xObj = _vision.IdentificationToolBlock.Outputs["X"]?.Value;
                object yObj = _vision.IdentificationToolBlock.Outputs["Y"]?.Value;
                if (angleObj == null || xObj == null || yObj == null)
                {
                    SetRunState(RunState.Ng, "输出为空");
                    Log(LogLevel.Error, $"{num}次检测NG：视觉输出 X/Y/Angle 为空（未下发偏移与确认号）");
                    return;
                }

                float r = Convert.ToSingle(angleObj);
                float x = Convert.ToSingle(xObj);
                float y = Convert.ToSingle(yObj);

                // 弧度转角度（°）
                r = (float)(180.0 / Math.PI) * r;
                // 视觉角度与机械臂 R 轴正方向相反，取反
                float offsetR = -(float)(_config.BaseA - r);

                // 绕标定旋转中心做刚体旋转变换，预测旋转 offsetR 后的目标坐标
                double cosR = Math.Cos(Math.PI / 180.0 * -offsetR);
                double sinR = Math.Sin(Math.PI / 180.0 * -offsetR);
                double afterX = (x - _config.RotateCenterX) * cosR - (y - _config.RotateCenterY) * sinR + _config.RotateCenterX;
                double afterY = (y - _config.RotateCenterY) * cosR + (x - _config.RotateCenterX) * sinR + _config.RotateCenterY;
                float offsetX = (float)(_config.BaseX - afterX);
                float offsetY = (float)(_config.BaseY - afterY);

                if (float.IsNaN(offsetR) || float.IsInfinity(offsetR)
                    || float.IsNaN(offsetX) || float.IsInfinity(offsetX)
                    || float.IsNaN(offsetY) || float.IsInfinity(offsetY))
                {
                    SetRunState(RunState.Ng, "结果无效");
                    Log(LogLevel.Error, $"{num}次检测异常：偏移计算结果无效（NaN/Infinity），已拦截下发");
                    return;
                }

                Log($"第 {num} 次检测完成，识别角 {r:F3}°，偏移 R {offsetR:F3}° / X {offsetX:F3}mm / Y {offsetY:F3}mm");

                Ui.Post(() =>
                {
                    LastAngleText = r.ToString("F3");
                    LastOffsetRText = offsetR.ToString("F3");
                    LastOffsetXText = offsetX.ToString("F3");
                    LastOffsetYText = offsetY.ToString("F3");
                    LastRunTimeText = DateTime.Now.ToString("HH:mm:ss");
                });

                // 4. 严格握手时序：先原子批量写偏移量，再写确认编号通知 PLC 运动
                if (_plc.IsConnected)
                {
                    if (!_plc.WriteOffsets(offsetR, offsetX, offsetY))
                    {
                        SetRunState(RunState.Ng, "写入 PLC 失败");
                        Log(LogLevel.Error, $"{num}次偏移写入PLC失败，中止发送确认编号");
                        return;
                    }

                    _plc.MeasureCheckNo = num;
                    SetRunState(RunState.Ok, "已下发");
                    Log(LogLevel.Success, $"{num}次偏移发送完成");
                }
                else
                {
                    SetRunState(RunState.Ok, "离线测试");
                    Log(LogLevel.Warning, $"{num}次为离线测试模式（PLC未连接），未下发数据");
                }
            }
            catch (Exception ex)
            {
                SetRunState(RunState.Ng, "检测异常");
                Log(LogLevel.Error, $"{num}次检测异常：" + ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _isTesting, 0);
            }
        }

        private void SetRunState(RunState state, string text)
        {
            Ui.Post(() =>
            {
                RunPhase = state;
                RunStateText = text;
            });
        }

        #endregion

        #region 工具条命令

        [RelayCommand]
        private void OpenSetting()
        {
            _windows.ShowSetting();
        }

        /// <summary>打开相机配置，参数："Identification" / "Calibration"</summary>
        [RelayCommand(CanExecute = nameof(CanUseVision))]
        private void OpenCameraConfig(string target)
        {
            _windows.ShowCameraConfig(target);
        }

        /// <summary>打开作业配置，参数："Identification" / "Calibration"</summary>
        [RelayCommand(CanExecute = nameof(CanUseVision))]
        private void OpenJobConfig(string target)
        {
            _windows.ShowJobConfig(target);
        }

        [RelayCommand(CanExecute = nameof(CanUseVision))]
        private void OpenFindRotateCenter()
        {
            _windows.ShowFindRotateCenter();
        }

        [RelayCommand(CanExecute = nameof(CanUseVision))]
        private void OpenNPointCalibration()
        {
            _windows.ShowNPointCalibration();
        }

        #endregion
    }
}
