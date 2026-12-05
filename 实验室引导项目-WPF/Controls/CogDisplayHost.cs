using Cognex.VisionPro;
using Cognex.VisionPro.Display;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Threading;
using Drawing = System.Drawing;
using WF = System.Windows.Forms;

namespace LabGuideWpf.Controls
{
    /// <summary>
    /// CogRecordDisplay 的 WPF 宿主（MVVM 友好）。
    /// Cognex 的显示控件是 WinForms / ActiveX 控件，不能直接在 XAML 里声明，
    /// 这里用 WindowsFormsHost 承载，并暴露两个依赖属性给绑定用：
    ///   Record    —— 要显示的 ICogRecord（识别画面）
    ///   LiveFifo  —— 非空则开始实时预览，置空则停止
    /// </summary>
    public class CogDisplayHost : UserControl
    {
        private readonly CogRecordDisplay _display;

        public CogDisplayHost()
        {
            _display = new CogRecordDisplay
            {
                Dock = WF.DockStyle.Fill,
                MouseWheelMode = CogDisplayMouseWheelModeConstants.Zoom1,
                MouseWheelSensitivity = 1D,
                DoubleTapZoomCycleLength = 2,
                DoubleTapZoomSensitivity = 2.5D,
                ColorMapPredefined = CogDisplayColorMapPredefinedConstants.None,
                ColorMapLowerClipColor = Drawing.Color.Black,
                ColorMapUpperClipColor = Drawing.Color.Black,
                ColorMapLowerRoiLimit = 0D,
                ColorMapUpperRoiLimit = 1D
            };

            Content = new WindowsFormsHost { Child = _display };
        }

        /// <summary>内部的 WinForms 显示控件（需要设置特殊属性时可直接访问）</summary>
        public CogRecordDisplay Display
        {
            get { return _display; }
        }

        #region Record 依赖属性

        public static readonly DependencyProperty RecordProperty = DependencyProperty.Register(
            "Record",
            typeof(ICogRecord),
            typeof(CogDisplayHost),
            new PropertyMetadata(null, OnRecordChanged));

        /// <summary>当前显示的画面记录（绑定后在 UI 线程赋值即可）</summary>
        public ICogRecord Record
        {
            get { return (ICogRecord)GetValue(RecordProperty); }
            set { SetValue(RecordProperty, value); }
        }

        private static void OnRecordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var host = d as CogDisplayHost;
            if (host == null || host._display == null)
            {
                return;
            }

            if (!host.Dispatcher.CheckAccess())
            {
                host.Dispatcher.BeginInvoke(
                    new Action<ICogRecord>(host.ApplyRecord),
                    DispatcherPriority.Normal,
                    e.NewValue as ICogRecord);
                return;
            }

            host.ApplyRecord(e.NewValue as ICogRecord);
        }

        private void ApplyRecord(ICogRecord record)
        {
            if (_display == null)
            {
                return;
            }
            _display.Record = record;
        }

        #endregion

        #region LiveFifo 依赖属性

        public static readonly DependencyProperty LiveFifoProperty = DependencyProperty.Register(
            "LiveFifo",
            typeof(ICogAcqFifo),
            typeof(CogDisplayHost),
            new PropertyMetadata(null, OnLiveFifoChanged));

        /// <summary>实时预览用的采集 FIFO，非空即开始预览，置空即停止</summary>
        public ICogAcqFifo LiveFifo
        {
            get { return (ICogAcqFifo)GetValue(LiveFifoProperty); }
            set { SetValue(LiveFifoProperty, value); }
        }

        private static void OnLiveFifoChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var host = d as CogDisplayHost;
            if (host == null || host._display == null)
            {
                return;
            }

            var fifo = e.NewValue as ICogAcqFifo;
            Action apply = () =>
            {
                if (host._display == null)
                {
                    return;
                }

                if (fifo == null)
                {
                    host._display.StopLiveDisplay();
                }
                else
                {
                    host._display.StartLiveDisplay(fifo);
                }
            };

            if (host.Dispatcher.CheckAccess())
            {
                apply();
            }
            else
            {
                host.Dispatcher.BeginInvoke(apply, DispatcherPriority.Normal);
            }
        }

        #endregion

        /// <summary>手动开始实时预览（保留旧接口，便于非绑定的场景使用）</summary>
        public void StartLiveDisplay(ICogAcqFifo fifo)
        {
            if (fifo == null)
            {
                return;
            }
            LiveFifo = fifo;
        }

        /// <summary>手动停止实时预览</summary>
        public void StopLiveDisplay()
        {
            LiveFifo = null;
        }
    }
}
