using System;
using System.Globalization;
using System.IO;

namespace LabGuideWpf.Common
{
    internal class GlobalConfig
    {
        #region 实现单例（双重检查锁定 + volatile 防止指令重排）
        private static volatile GlobalConfig instance;
        private static readonly object obj = new object();
        public static GlobalConfig Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (obj)
                    {
                        if (instance == null) { instance = new GlobalConfig(); }
                    }
                }
                return instance;
            }
        }
        #endregion

        // 配置文件路径
        const string INI_FILE_PATH = "Config.ini";
        // 配置文件操作对象
        private readonly Ini ini;
        private readonly object saveLock = new object();

        private GlobalConfig()
        {
            ini = new Ini(Path.GetFullPath(INI_FILE_PATH));
            BaseX = ParseFloat(ini.GetValue("BaseX", "PointConfig", "0"), 0f);
            BaseY = ParseFloat(ini.GetValue("BaseY", "PointConfig", "0"), 0f);
            BaseA = ParseFloat(ini.GetValue("BaseA", "PointConfig", "0"), 0f);
            RotateCenterX = ParseFloat(ini.GetValue("RotateCenterX", "PointConfig", "0"), 0f);
            RotateCenterY = ParseFloat(ini.GetValue("RotateCenterY", "PointConfig", "0"), 0f);
            PlcIp = ini.GetValue("PlcIp", "PlcConfig", "192.168.8.10");
        }

        private static float ParseFloat(string raw, float defaultValue)
        {
            return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                ? value
                : defaultValue;
        }

        /// <summary>
        /// 显式保存配置到 Config.ini（替代不可靠的析构函数落盘）
        /// </summary>
        public void Save()
        {
            lock (saveLock)
            {
                ini.WriteValue("BaseX", "PointConfig", BaseX.ToString(CultureInfo.InvariantCulture));
                ini.WriteValue("BaseY", "PointConfig", BaseY.ToString(CultureInfo.InvariantCulture));
                ini.WriteValue("BaseA", "PointConfig", BaseA.ToString(CultureInfo.InvariantCulture));
                ini.WriteValue("RotateCenterX", "PointConfig", RotateCenterX.ToString(CultureInfo.InvariantCulture));
                ini.WriteValue("RotateCenterY", "PointConfig", RotateCenterY.ToString(CultureInfo.InvariantCulture));
                ini.WriteValue("PlcIp", "PlcConfig", PlcIp ?? string.Empty);
                ini.Save();
            }
        }

        /// <summary>
        /// 基准点X（单位：mm）
        /// </summary>
        public float BaseX { get; set; }
        /// <summary>
        /// 基准点Y（单位：mm）
        /// </summary>
        public float BaseY { get; set; }
        /// <summary>
        /// 旋转基准角度（单位：度°）
        /// </summary>
        public float BaseA { get; set; }
        /// <summary>
        /// 旋转中心X（单位：mm）
        /// </summary>
        public float RotateCenterX { get; set; }
        /// <summary>
        /// 旋转中心Y（单位：mm）
        /// </summary>
        public float RotateCenterY { get; set; }
        /// <summary>
        /// PLC地址
        /// </summary>
        public string PlcIp { get; set; }
    }
}
