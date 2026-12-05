namespace LabGuideWpf.Models
{
    /// <summary>
    /// 日志级别（用于界面着色与落盘标记）
    /// </summary>
    public enum LogLevel
    {
        /// <summary>普通信息</summary>
        Info,
        /// <summary>成功 / 完成</summary>
        Success,
        /// <summary>警告 / 未生效</summary>
        Warning,
        /// <summary>错误 / 异常</summary>
        Error
    }
}
