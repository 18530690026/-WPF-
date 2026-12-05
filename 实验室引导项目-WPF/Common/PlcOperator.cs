using S7.Net;
using System;
using System.Threading.Tasks;
using System.Timers;

namespace LabGuideWpf.Common
{
    /// <summary>
    /// PLC操作（西门子 S7 协议通信，支持批量读取、防定时器重入与断线自动重连）
    /// </summary>
    internal class PlcOperator
    {
        #region 单例类
        private static readonly Lazy<PlcOperator> _instance = new Lazy<PlcOperator>(() => new PlcOperator());
        public static PlcOperator Instance { get { return _instance.Value; } }
        #endregion

        private const int PollIntervalMs = 240;
        private const int ReconnectIntervalMs = 3000;

        // DB50 连续读取区：DBD4(4) ~ DBD32(32..35)，共 32 字节
        private const int ReadDbNumber = 50;
        private const int ReadStartByte = 4;
        private const int ReadByteCount = 32;

        // DB51 偏移量连续写入区：DBD0(OffsetR) ~ DBD8(OffsetY)，共 12 字节
        private const int WriteDbNumber = 51;
        private const int WriteOffsetsStartByte = 0;

        private readonly object _plcLock = new object();
        private Plc plc = null;
        private readonly Timer timer = null;
        private volatile bool _isRunning = false;
        private DateTime _lastReconnectAttempt = DateTime.MinValue;
        private DateTime _lastErrorLogTime = DateTime.MinValue;

        /// <summary>
        /// PLC 是否处于已连接状态
        /// </summary>
        public bool IsConnected
        {
            get
            {
                lock (_plcLock)
                {
                    return plc != null && plc.IsConnected;
                }
            }
        }

        /// <summary>
        /// 通信异常通知事件（供界面记录日志）
        /// </summary>
        public event Action<string> CommunicationError;

        /// <summary>
        /// 测量模式拍照编号变化时触发
        /// </summary>
        public event Action<int> MeasureNoChange;
        /// <summary>
        /// 9点矫正拍照编号变化时触发
        /// </summary>
        public event Action<int> NPointCalibrationNoChange;
        /// <summary>
        /// 中心矫正拍照编号变化时触发
        /// </summary>
        public event Action<int> CenterCalibrationNoChange;

        public const string PosXAddr = "DB50.DBD20";
        public const string PosYAddr = "DB50.DBD24";
        public const string PosZAddr = "DB50.DBD28";
        public const string PosRAddr = "DB50.DBD32";
        public const string MeasureNoAddr = "DB50.DBD4";
        public const string NPointCalibrationNoAddr = "DB50.DBD8";
        public const string CenterCalibrationNoAddr = "DB50.DBD12";

        public const string MeasureCheckNoAddr = "DB51.DBD12";
        public const string NPointCalibrationCheckNoAddr = "DB51.DBD24";
        public const string CenterCalibrationCheckNoAddr = "DB51.DBD16";
        public const string PlaceNoAddr = "DB51.DBD20";
        public const string OffsetXAddr = "DB51.DBD4";
        public const string OffsetYAddr = "DB51.DBD8";
        public const string OffsetRAddr = "DB51.DBD0";

        private PlcOperator()
        {
            timer = new Timer(PollIntervalMs);
            // 关闭自动重置，改为回调结束后手动重新启动，彻底杜绝定时器重入并发访问 PLC
            timer.AutoReset = false;
            timer.Elapsed += Timer_Elapsed;
        }

        /// <summary>
        /// 连接plc
        /// </summary>
        /// <param name="cpu">plc型号</param>
        /// <param name="ip">ip</param>
        /// <param name="rack">机架号</param>
        /// <param name="slot">插槽号</param>
        /// <returns></returns>
        public async Task Connect(CpuType cpu, string ip, short rack, short slot)
        {
            DisConnect();

            Plc newPlc = new Plc(cpu, ip, rack, slot);
            await newPlc.OpenAsync();

            lock (_plcLock)
            {
                plc = newPlc;
                _isRunning = true;
            }

            timer.Start();
        }

        /// <summary>
        /// 断开plc（先停止轮询，再安全关闭连接，避免轮询线程空引用异常）
        /// </summary>
        public void DisConnect()
        {
            _isRunning = false;
            timer.Stop();

            lock (_plcLock)
            {
                if (plc != null)
                {
                    try
                    {
                        plc.Close();
                    }
                    catch
                    {
                        // 忽略断开时的底层 socket 异常
                    }
                    plc = null;
                }
            }

            // 重置本地缓存编号，确保重新连接后可正常响应首次信号
            measureNo = 0;
            nPointCalibrationNo = 0;
            centerCalibrationNo = 0;
        }

        private void Timer_Elapsed(object sender, ElapsedEventArgs e)
        {
            if (!_isRunning)
            {
                return;
            }

            byte[] snapshot = null;
            try
            {
                lock (_plcLock)
                {
                    if (!_isRunning || plc == null)
                    {
                        return;
                    }

                    // 断线检测与节流自动重连
                    if (!plc.IsConnected)
                    {
                        if ((DateTime.Now - _lastReconnectAttempt).TotalMilliseconds >= ReconnectIntervalMs)
                        {
                            _lastReconnectAttempt = DateTime.Now;
                            plc.Open();
                        }
                        else
                        {
                            return;
                        }
                    }

                    // 一次 TCP 批量读取 DB50.DBD4 ~ DBD32（共 32 字节），保证坐标与触发号来自同一时间片
                    snapshot = plc.ReadBytes(DataType.DataBlock, ReadDbNumber, ReadStartByte, ReadByteCount);
                }

                if (snapshot != null && snapshot.Length >= ReadByteCount)
                {
                    // 先更新机械坐标（DB50.DBD20 ~ DBD32，相对 DBD4 偏移 16/20/24/28）
                    PosX = ReadBigEndianFloat(snapshot, 16);
                    PosY = ReadBigEndianFloat(snapshot, 20);
                    PosZ = ReadBigEndianFloat(snapshot, 24);
                    PosR = ReadBigEndianFloat(snapshot, 28);

                    // 在锁外更新触发号并派发事件，避免回调中写入 PLC 或处理视觉时长时间占用通信锁
                    MeasureNo = (int)ReadBigEndianUInt32(snapshot, 0);
                    NPointCalibrationNo = (int)ReadBigEndianUInt32(snapshot, 4);
                    CenterCalibrationNo = (int)ReadBigEndianUInt32(snapshot, 8);
                }
            }
            catch (Exception ex)
            {
                NotifyErrorThrottled("PLC 轮询通信异常：" + ex.Message);
            }
            finally
            {
                if (_isRunning)
                {
                    timer.Start();
                }
            }
        }

        private void NotifyErrorThrottled(string message)
        {
            if ((DateTime.Now - _lastErrorLogTime).TotalMilliseconds >= ReconnectIntervalMs)
            {
                _lastErrorLogTime = DateTime.Now;
                CommunicationError?.Invoke(message);
            }
        }

        #region 大端字节序转换（西门子 S7 协议采用 Big-Endian）
        private static uint ReadBigEndianUInt32(byte[] buffer, int offset)
        {
            return ((uint)buffer[offset] << 24)
                 | ((uint)buffer[offset + 1] << 16)
                 | ((uint)buffer[offset + 2] << 8)
                 | buffer[offset + 3];
        }

        private static float ReadBigEndianFloat(byte[] buffer, int offset)
        {
            byte[] tmp = new byte[4];
            if (BitConverter.IsLittleEndian)
            {
                tmp[0] = buffer[offset + 3];
                tmp[1] = buffer[offset + 2];
                tmp[2] = buffer[offset + 1];
                tmp[3] = buffer[offset];
            }
            else
            {
                Buffer.BlockCopy(buffer, offset, tmp, 0, 4);
            }
            return BitConverter.ToSingle(tmp, 0);
        }

        private static void WriteBigEndianFloat(byte[] buffer, int offset, float value)
        {
            byte[] raw = BitConverter.GetBytes(value);
            if (BitConverter.IsLittleEndian)
            {
                buffer[offset] = raw[3];
                buffer[offset + 1] = raw[2];
                buffer[offset + 2] = raw[1];
                buffer[offset + 3] = raw[0];
            }
            else
            {
                Buffer.BlockCopy(raw, 0, buffer, offset, 4);
            }
        }
        #endregion

        #region 读取的PLC变量
        /// <summary>
        /// plc当前的X坐标
        /// </summary>
        public float PosX { get; private set; }
        /// <summary>
        /// plc当前的Y坐标
        /// </summary>
        public float PosY { get; private set; }
        /// <summary>
        /// plc当前的Z坐标
        /// </summary>
        public float PosZ { get; private set; }
        /// <summary>
        /// plc当前的R坐标
        /// </summary>
        public float PosR { get; private set; }

        private int measureNo;
        /// <summary>
        /// 测量模式拍照编号
        /// 在测量运行时,通知上位机拍照。
        /// = 1：上位机第一次拍照，拍完照需要在“测量拍照确认编号”写入“1”作为确认编号
        /// = 2：上位机第二次拍照，拍完照需要在“测量拍照确认编号”写入“2”作为确认编号
        /// </summary>
        public int MeasureNo
        {
            get => measureNo;
            private set
            {
                if (value != 0 && value != measureNo)
                {
                    measureNo = value;
                    MeasureNoChange?.Invoke(value);
                }
                measureNo = value;
            }
        }

        private int nPointCalibrationNo;
        /// <summary>
        /// 9点矫正拍照编号
        /// 在九点矫正运行时,通知上位机拍照。
        /// = 1：上位机第一次拍照，拍完照需要在“9点矫正拍照确认编号”写入“1”作为确认编号
        /// ......
        /// = 9：上位机第九次拍照，拍完照需要在“9点矫正拍照确认编号”写入“9”作为确认编号
        /// </summary>
        public int NPointCalibrationNo
        {
            get => nPointCalibrationNo;
            private set
            {
                if (value != 0 && value != nPointCalibrationNo)
                {
                    nPointCalibrationNo = value;
                    NPointCalibrationNoChange?.Invoke(value);
                }
                nPointCalibrationNo = value;
            }
        }

        private int centerCalibrationNo;
        /// <summary>
        /// 中心矫正拍照编号
        /// 在中心点矫正运行时,通知上位机拍照。
        /// = 1：上位机第1次拍照，拍完照需要在“中心矫正拍照确认编号”写入“1”作为确认编号
        /// = 2：上位机第2次拍照，拍完照需要在“中心矫正拍照确认编号”写入“2”作为确认编号
        /// = 3：上位机第3次拍照，拍完照需要在“中心矫正拍照确认编号”写入“3”作为确认编号
        /// </summary>
        public int CenterCalibrationNo
        {
            get => centerCalibrationNo;
            private set
            {
                if (value != 0 && value != centerCalibrationNo)
                {
                    centerCalibrationNo = value;
                    CenterCalibrationNoChange?.Invoke(value);
                }
                centerCalibrationNo = value;
            }
        }
        #endregion

        #region 写入的PLC变量
        private bool WriteToPlc(string addr, object value)
        {
            try
            {
                lock (_plcLock)
                {
                    // 检查PLC连接状态，若未连接则返回
                    if (plc == null || !plc.IsConnected)
                    {
                        return false;
                    }
                    plc.Write(addr, value);
                    return true;
                }
            }
            catch (Exception ex)
            {
                NotifyErrorThrottled($"PLC 写入 {addr} 失败：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 原子批量写入偏移量（DB51.DBD0=OffsetR, DBD4=OffsetX, DBD8=OffsetY），确保数据一致性
        /// </summary>
        public bool WriteOffsets(float offsetR, float offsetX, float offsetY)
        {
            _offsetR = offsetR;
            _offsetX = offsetX;
            _offsetY = offsetY;

            byte[] buffer = new byte[12];
            WriteBigEndianFloat(buffer, 0, offsetR);
            WriteBigEndianFloat(buffer, 4, offsetX);
            WriteBigEndianFloat(buffer, 8, offsetY);

            try
            {
                lock (_plcLock)
                {
                    if (plc == null || !plc.IsConnected)
                    {
                        return false;
                    }
                    plc.WriteBytes(DataType.DataBlock, WriteDbNumber, WriteOffsetsStartByte, buffer);
                    return true;
                }
            }
            catch (Exception ex)
            {
                NotifyErrorThrottled("PLC 批量写入偏移量失败：" + ex.Message);
                return false;
            }
        }

        private int _measureCheckNo;
        /// <summary>
        /// 测量拍照确认编号。对应的拍照完成后，写入相应数字发送给PLC，作为完成信号，以便PLC执行下个动作
        /// </summary>
        public int MeasureCheckNo
        {
            get => _measureCheckNo;
            set
            {
                _measureCheckNo = value;
                WriteToPlc(MeasureCheckNoAddr, (uint)value);
            }
        }

        private int _nPointCalibrationCheckNo;
        /// <summary>
        /// 9点矫正拍照确认编号。对应的拍照完成后，写入相应数字发送给PLC，作为完成信号，以便PLC执行下个动作
        /// </summary>
        public int NPointCalibrationCheckNo
        {
            get => _nPointCalibrationCheckNo;
            set
            {
                _nPointCalibrationCheckNo = value;
                WriteToPlc(NPointCalibrationCheckNoAddr, (uint)value);
            }
        }

        private int _centerCalibrationCheckNo;
        /// <summary>
        /// 中心矫正拍照确认编号。对应的拍照完成后，写入相应数字发送给PLC，作为完成信号，以便PLC执行下个动作
        /// </summary>
        public int CenterCalibrationCheckNo
        {
            get => _centerCalibrationCheckNo;
            set
            {
                _centerCalibrationCheckNo = value;
                WriteToPlc(CenterCalibrationCheckNoAddr, (uint)value);
            }
        }

        private int _placeNo;
        /// <summary>
        /// 放料位选择。0：放料位一，1：放料位二
        /// </summary>
        public int PlaceNo
        {
            get => _placeNo;
            set
            {
                _placeNo = value;
                WriteToPlc(PlaceNoAddr, (uint)value);
            }
        }

        private float _offsetX;
        /// <summary>
        /// X轴偏移。要先发偏移量再发确认编号。
        /// </summary>
        public float OffsetX
        {
            get => _offsetX;
            set
            {
                _offsetX = value;
                WriteToPlc(OffsetXAddr, value);
            }
        }

        private float _offsetY;
        /// <summary>
        /// Y轴偏移。要先发偏移量再发确认编号。
        /// </summary>
        public float OffsetY
        {
            get => _offsetY;
            set
            {
                _offsetY = value;
                WriteToPlc(OffsetYAddr, value);
            }
        }

        private float _offsetR;
        /// <summary>
        /// R轴偏移。要先发偏移量再发确认编号。
        /// </summary>
        public float OffsetR
        {
            get => _offsetR;
            set
            {
                _offsetR = value;
                WriteToPlc(OffsetRAddr, value);
            }
        }
        #endregion
    }
}
