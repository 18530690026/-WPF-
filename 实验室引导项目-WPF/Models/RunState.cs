namespace LabGuideWpf.Models
{
    /// <summary>
    /// 单次识别流程的运行状态（用于界面配色与提示）
    /// </summary>
    public enum RunState
    {
        /// <summary>待机</summary>
        Idle,
        /// <summary>识别中</summary>
        Running,
        /// <summary>识别成功并已下发</summary>
        Ok,
        /// <summary>识别失败 / 异常</summary>
        Ng
    }
}
