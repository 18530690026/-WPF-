using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;
using LabGuideWpf.Common;
using System.Threading.Tasks;

namespace LabGuideWpf.Services
{
    /// <summary>
    /// 视觉业务抽象（封装 Common.Vision 单例），ViewModel 只依赖本接口
    /// </summary>
    public interface IVisionService
    {
        bool IsLoaded { get; }

        CogToolBlock IdentificationToolBlock { get; }

        CogToolBlock CalibrationToolBlock { get; }

        ICogAcqFifo IdentificationFifo { get; }

        ICogAcqFifo CalibrationFifo { get; }

        Task LoadAsync();

        bool Run(CogToolBlock toolBlock, out string errorMessage);

        /// <summary>
        /// 取最近一次运行的可显示记录（优先取指定子记录，否则取第一个子记录）
        /// </summary>
        ICogRecord CreateDisplayRecord(CogToolBlock toolBlock, string subRecordKey);

        void SaveIdentification();

        void SaveCalibration();

        void DisconnectCameras();
    }

    public sealed class VisionService : IVisionService
    {
        private readonly Vision _vision = Vision.Instance;

        public bool IsLoaded
        {
            get { return _vision.IdentificationTb != null && _vision.NPointCalibrationTb != null; }
        }

        public CogToolBlock IdentificationToolBlock
        {
            get { return _vision.IdentificationTb; }
        }

        public CogToolBlock CalibrationToolBlock
        {
            get { return _vision.NPointCalibrationTb; }
        }

        public ICogAcqFifo IdentificationFifo
        {
            get { return _vision.IdentificationFifo; }
        }

        public ICogAcqFifo CalibrationFifo
        {
            get { return _vision.NPointCalibrationFifo; }
        }

        public Task LoadAsync()
        {
            return _vision.LoadVpp();
        }

        public bool Run(CogToolBlock toolBlock, out string errorMessage)
        {
            return _vision.RunToolBlock(toolBlock, out errorMessage);
        }

        public ICogRecord CreateDisplayRecord(CogToolBlock toolBlock, string subRecordKey)
        {
            ICogRecord lastRunRecord = toolBlock?.CreateLastRunRecord();
            if (lastRunRecord == null)
            {
                return null;
            }

            if (!string.IsNullOrEmpty(subRecordKey)
                && lastRunRecord.SubRecords != null
                && lastRunRecord.SubRecords.ContainsKey(subRecordKey))
            {
                return lastRunRecord.SubRecords[subRecordKey];
            }

            if (lastRunRecord.SubRecords != null && lastRunRecord.SubRecords.Count > 0)
            {
                return lastRunRecord.SubRecords[0];
            }

            return lastRunRecord;
        }

        public void SaveIdentification()
        {
            _vision.Save(_vision.IdentificationTb, Vision.IdentificationTbPath);
        }

        public void SaveCalibration()
        {
            _vision.Save(_vision.NPointCalibrationTb, Vision.NPointCalibrationTbPath);
        }

        public void DisconnectCameras()
        {
            _vision.DisconnectCameras();
        }
    }
}
