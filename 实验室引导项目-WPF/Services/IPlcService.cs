using LabGuideWpf.Common;
using S7.Net;
using System;
using System.Threading.Tasks;

namespace LabGuideWpf.Services
{
    /// <summary>
    /// PLC 通信抽象（封装 Common.PlcOperator 单例）
    /// </summary>
    public interface IPlcService
    {
        bool IsConnected { get; }

        float PosX { get; }
        float PosY { get; }
        float PosZ { get; }
        float PosR { get; }

        /// <summary>测量拍照确认编号（写 PLC）</summary>
        int MeasureCheckNo { get; set; }

        /// <summary>9 点标定拍照确认编号（写 PLC）</summary>
        int NPointCalibrationCheckNo { get; set; }

        /// <summary>中心标定拍照确认编号（写 PLC）</summary>
        int CenterCalibrationCheckNo { get; set; }

        event Action<string> CommunicationError;
        event Action<int> MeasureNoChanged;
        event Action<int> NPointCalibrationNoChanged;
        event Action<int> CenterCalibrationNoChanged;

        Task ConnectAsync(string ip, short rack, short slot);

        void Disconnect();

        /// <summary>原子批量写入：R / X / Y 偏移量</summary>
        bool WriteOffsets(float offsetR, float offsetX, float offsetY);
    }

    public sealed class PlcService : IPlcService
    {
        private readonly PlcOperator _plc = PlcOperator.Instance;

        public bool IsConnected
        {
            get { return _plc.IsConnected; }
        }

        public float PosX { get { return _plc.PosX; } }
        public float PosY { get { return _plc.PosY; } }
        public float PosZ { get { return _plc.PosZ; } }
        public float PosR { get { return _plc.PosR; } }

        public int MeasureCheckNo
        {
            get { return _plc.MeasureCheckNo; }
            set { _plc.MeasureCheckNo = value; }
        }

        public int NPointCalibrationCheckNo
        {
            get { return _plc.NPointCalibrationCheckNo; }
            set { _plc.NPointCalibrationCheckNo = value; }
        }

        public int CenterCalibrationCheckNo
        {
            get { return _plc.CenterCalibrationCheckNo; }
            set { _plc.CenterCalibrationCheckNo = value; }
        }

        public event Action<string> CommunicationError
        {
            add { _plc.CommunicationError += value; }
            remove { _plc.CommunicationError -= value; }
        }

        public event Action<int> MeasureNoChanged
        {
            add { _plc.MeasureNoChange += value; }
            remove { _plc.MeasureNoChange -= value; }
        }

        public event Action<int> NPointCalibrationNoChanged
        {
            add { _plc.NPointCalibrationNoChange += value; }
            remove { _plc.NPointCalibrationNoChange -= value; }
        }

        public event Action<int> CenterCalibrationNoChanged
        {
            add { _plc.CenterCalibrationNoChange += value; }
            remove { _plc.CenterCalibrationNoChange -= value; }
        }

        public Task ConnectAsync(string ip, short rack, short slot)
        {
            return _plc.Connect(CpuType.S71200, ip, rack, slot);
        }

        public void Disconnect()
        {
            _plc.DisConnect();
        }

        public bool WriteOffsets(float offsetR, float offsetX, float offsetY)
        {
            return _plc.WriteOffsets(offsetR, offsetX, offsetY);
        }
    }
}
