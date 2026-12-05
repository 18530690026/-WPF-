using LabGuideWpf.Common;

namespace LabGuideWpf.Services
{
    /// <summary>
    /// 全局标定参数抽象（封装 Common.GlobalConfig / Config.ini）
    /// </summary>
    public interface IConfigService
    {
        /// <summary>基准点 X（mm）</summary>
        float BaseX { get; set; }

        /// <summary>基准点 Y（mm）</summary>
        float BaseY { get; set; }

        /// <summary>基准角度（°）</summary>
        float BaseA { get; set; }

        /// <summary>旋转中心 X（mm）</summary>
        float RotateCenterX { get; set; }

        /// <summary>旋转中心 Y（mm）</summary>
        float RotateCenterY { get; set; }

        /// <summary>PLC 地址</summary>
        string PlcIp { get; set; }

        /// <summary>显式落盘到 Config.ini</summary>
        void Save();
    }

    public sealed class ConfigService : IConfigService
    {
        private readonly GlobalConfig _config = GlobalConfig.Instance;

        public float BaseX
        {
            get { return _config.BaseX; }
            set { _config.BaseX = value; }
        }

        public float BaseY
        {
            get { return _config.BaseY; }
            set { _config.BaseY = value; }
        }

        public float BaseA
        {
            get { return _config.BaseA; }
            set { _config.BaseA = value; }
        }

        public float RotateCenterX
        {
            get { return _config.RotateCenterX; }
            set { _config.RotateCenterX = value; }
        }

        public float RotateCenterY
        {
            get { return _config.RotateCenterY; }
            set { _config.RotateCenterY = value; }
        }

        public string PlcIp
        {
            get { return _config.PlcIp; }
            set { _config.PlcIp = value; }
        }

        public void Save()
        {
            _config.Save();
        }
    }
}
