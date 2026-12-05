using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace LabGuideWpf.Common
{
    internal class Vision
    {
        private static readonly Lazy<Vision> _instance = new Lazy<Vision>(() => new Vision());
        private Vision() { }
        public static Vision Instance { get { return _instance.Value; } }

        private readonly object _visionLock = new object();

        /// <summary>
        /// 识别tb路径
        /// </summary>
        public const string IdentificationTbPath = "VPP/Identification_tb.vpp";
        /// <summary>
        /// N点标定tb路径
        /// </summary>
        public const string NPointCalibrationTbPath = "VPP/NPointCalibration_tb.vpp";

        public Task LoadVpp()
        {
            return Task.Run(() =>
            {
                lock (_visionLock)
                {
                    // 加载tb
                    IdentificationTb = CogSerializer.LoadObjectFromFile(IdentificationTbPath) as CogToolBlock;
                    NPointCalibrationTb = CogSerializer.LoadObjectFromFile(NPointCalibrationTbPath) as CogToolBlock;
                }
            });
        }

        /// <summary>
        /// 识别ToolBlock
        /// </summary>
        public CogToolBlock IdentificationTb { get; private set; }

        /// <summary>
        /// 识别TB相机（空安全）
        /// </summary>
        public ICogAcqFifo IdentificationFifo
        {
            get { return IdentificationTb?.Tools.OfType<CogAcqFifoTool>().FirstOrDefault()?.Operator; }
        }

        /// <summary>
        /// N点标定ToolBlock
        /// </summary>
        public CogToolBlock NPointCalibrationTb { get; private set; }

        /// <summary>
        /// N点标定TB相机（空安全）
        /// </summary>
        public ICogAcqFifo NPointCalibrationFifo
        {
            get { return NPointCalibrationTb?.Tools.OfType<CogAcqFifoTool>().FirstOrDefault()?.Operator; }
        }

        /// <summary>
        /// 线程安全地运行指定 ToolBlock，并校验运行结果是否为 Accept
        /// </summary>
        public bool RunToolBlock(CogToolBlock tb, out string errorMessage)
        {
            errorMessage = null;
            if (tb == null)
            {
                errorMessage = "ToolBlock 尚未加载";
                return false;
            }

            lock (_visionLock)
            {
                tb.Run();
                if (tb.RunStatus == null || tb.RunStatus.Result != CogToolResultConstants.Accept)
                {
                    errorMessage = tb.RunStatus?.Message ?? "视觉工具运行未通过（非 Accept 状态）";
                    return false;
                }
                return true;
            }
        }

        /// <summary>
        /// 保存ToolBlock到vpp文件
        /// </summary>
        public void Save(CogToolBlock tb, string path)
        {
            if (tb == null || string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            lock (_visionLock)
            {
                CogSerializer.SaveObjectToFile(tb, path);
            }
        }

        /// <summary>
        /// 安全释放相机采集卡非托管资源
        /// </summary>
        public void DisconnectCameras()
        {
            lock (_visionLock)
            {
                try
                {
                    IdentificationFifo?.FrameGrabber?.Disconnect(false);
                }
                catch
                {
                    // 忽略退出释放时的单侧异常，确保后续资源继续释放
                }

                try
                {
                    NPointCalibrationFifo?.FrameGrabber?.Disconnect(false);
                }
                catch
                {
                    // 忽略退出释放时的异常
                }
            }
        }
    }
}
