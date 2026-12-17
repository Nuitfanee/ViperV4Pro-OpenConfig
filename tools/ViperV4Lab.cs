// ============================================================================
// ViperV4Pro-OpenConfig — 非盈利开源研究项目 / Non-Profit Research Project
// Original Author: Qiye-Theideamaker
// Original Repo:   https://github.com/Qiye-Theideamaker/ViperV4Pro-OpenConfig
// Copyright (c) 2026 Qiye-Theideamaker. All Rights Reserved.
//
// 【严禁商用 · 严禁转载 · 允许署名二次开发】
// 1. 本项目为纯非盈利项目，严禁任何形式的商用、售卖、付费代刷或盈利活动；
// 2. 未经作者书面授权，严禁原样转载、搬运或二次分发本源码及文档；
// 3. 允许二次开发，但必须显著注释来源于原作者 Qiye-Theideamaker 及原仓库，
//    且二次开发产物同样严禁商用盈利。详见仓库根目录 LICENSE。
//
// [STRICTLY NON-COMMERCIAL · NO REPOSTING · ATTRIBUTION REQUIRED]
// Commercial use and unauthorized reposting are prohibited. Derivative works
// are permitted ONLY with clear attribution to Qiye-Theideamaker & the repo
// above, and derivative outputs MUST remain non-commercial. See LICENSE.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ViperV4Lab
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string shotPath = null;
            bool selftest = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--screenshot" && i + 1 < args.Length) shotPath = args[++i];
                if (args[i] == "--selftest") selftest = true;
            }

            if (selftest)
            {
                Environment.Exit(SelfTest.Run());
                return;
            }

            Application.Run(new LabForm(shotPath));
        }
    }

    static class SelfTest
    {
        public static int Run()
        {
            Console.WriteLine("ViperV4Lab v4 selftest start...");
            if (ModeCatalog.Modes.Length != 7) { Console.WriteLine("FAIL: expected 7 modes"); return 1; }
            using (var f = new LabForm(null))
            {
                f.CreateControl();
                if (f.Width < 900 || f.Height < 640) { Console.WriteLine("FAIL: form too small"); return 2; }
            }
            using (var dev = new V4Hid())
            {
                if (dev.Connect())
                {
                    Console.WriteLine("Device found: PID=0x" + dev.Pid.ToString("X4") + " FW=" + dev.FwVersion + " Hook=" + dev.HookReady);
                }
                else
                {
                    Console.WriteLine("No device connected (offline UI selftest OK).");
                }
            }
            Console.WriteLine("SELFTEST PASS");
            return 0;
        }
    }

    struct RegOp
    {
        public byte Bank, Reg, Val;
        public RegOp(byte b, byte r, byte v) { Bank = b; Reg = r; Val = v; }
    }

    class LabMode
    {
        public int Index;
        public string Tag;
        public string Title;
        public string Subtitle;
        public string RegSummary;
        public Color Accent;
        public bool NeedsCleanSync; // true=①~④B(需锁相完好，若刚从⑤切出则自动4K->8K软重训); false=⑤A/⑤B(主动关锁相)
        public bool IsAsync;
        public RegOp[] Ops;
    }

    static class ModeCatalog
    {
        public static readonly LabMode[] Modes = new LabMode[]
        {
            // 0: ① 原厂基线（通栏）
            new LabMode
            {
                Index = 0,
                Tag = "官方基线",
                Title = "① 原厂 8K Frame Sync（默认对照 · 平滑 02/20）",
                Subtitle = "官方默认阻尼与 8K 锁相（切离 ⑤ 时自动软重训 40 拍锁相，绝不写 b24:40=00）。",
                RegSummary = "b24:41=11 | 平滑 02/20 | 死区 28 | CPI 降档 开(44)",
                Accent = Color.FromArgb(148, 163, 184),
                NeedsCleanSync = true,
                IsAsync = false,
                Ops = new[]
                {
                    new RegOp(24, 0x41, 0x11),
                    new RegOp(0, 0x40, 0x83),
                    new RegOp(0, 0x56, 0x00),
                    new RegOp(5, 0x44, 0x44),
                    new RegOp(6, 0x6B, 0x28),
                    new RegOp(12, 0x4D, 0x02),
                    new RegOp(24, 0x54, 0x20),
                }
            },
            // 1: ② 8K 02/02
            new LabMode
            {
                Index = 1,
                Tag = "8K · 02/02",
                Title = "② 8K Frame Sync · 极脆版",
                Subtitle = "保留 8K 锁相，落地平滑 02/02 + 死区 00 + 关 CPI 降档。",
                RegSummary = "b24:41=11 | 平滑 02/02 | 死区 00 | CPI 关",
                Accent = Color.FromArgb(34, 211, 136),
                NeedsCleanSync = true,
                IsAsync = false,
                Ops = new[]
                {
                    new RegOp(24, 0x41, 0x11),
                    new RegOp(0, 0x40, 0x83),
                    new RegOp(0, 0x56, 0x00),
                    new RegOp(5, 0x44, 0x04),
                    new RegOp(6, 0x6B, 0x00),
                    new RegOp(12, 0x4D, 0x02),
                    new RegOp(24, 0x54, 0x02),
                }
            },
            // 2: ③ 8K 00/00
            new LabMode
            {
                Index = 2,
                Tag = "8K · 00/00",
                Title = "③ 8K Frame Sync · 零平滑版",
                Subtitle = "保留 8K 锁相，落地平滑彻底清零 00/00 + 死区 00 + 关 CPI。",
                RegSummary = "b24:41=11 | 平滑 00/00 | 死区 00 | CPI 关",
                Accent = Color.FromArgb(16, 185, 129),
                NeedsCleanSync = true,
                IsAsync = false,
                Ops = new[]
                {
                    new RegOp(24, 0x41, 0x11),
                    new RegOp(0, 0x40, 0x83),
                    new RegOp(0, 0x56, 0x00),
                    new RegOp(5, 0x44, 0x04),
                    new RegOp(6, 0x6B, 0x00),
                    new RegOp(12, 0x4D, 0x00),
                    new RegOp(24, 0x54, 0x00),
                }
            },
            // 3: ④A 16K 02/02
            new LabMode
            {
                Index = 3,
                Tag = "16K · 02/02",
                Title = "④A 16K 无损锁相 · 极脆版",
                Subtitle = "无损单改 b24:41=10（0F/10 变 00/01）+ 落地平滑 02/02。",
                RegSummary = "b24:41=10 | 平滑 02/02 | 死区 00 | CPI 关",
                Accent = Color.FromArgb(56, 189, 248),
                NeedsCleanSync = true,
                IsAsync = false,
                Ops = new[]
                {
                    new RegOp(0, 0x40, 0x83),
                    new RegOp(0, 0x56, 0x00),
                    new RegOp(5, 0x44, 0x04),
                    new RegOp(6, 0x6B, 0x00),
                    new RegOp(12, 0x4D, 0x02),
                    new RegOp(24, 0x54, 0x02),
                    new RegOp(24, 0x41, 0x10),
                }
            },
            // 4: ④B 16K 00/00
            new LabMode
            {
                Index = 4,
                Tag = "16K · 00/00",
                Title = "④B 16K 无损锁相 · 零平滑版",
                Subtitle = "无损单改 b24:41=10（0F/10 变 00/01）+ 落地平滑 00/00。",
                RegSummary = "b24:41=10 | 平滑 00/00 | 死区 00 | CPI 关",
                Accent = Color.FromArgb(168, 85, 247),
                NeedsCleanSync = true,
                IsAsync = false,
                Ops = new[]
                {
                    new RegOp(0, 0x40, 0x83),
                    new RegOp(0, 0x56, 0x00),
                    new RegOp(5, 0x44, 0x04),
                    new RegOp(6, 0x6B, 0x00),
                    new RegOp(12, 0x4D, 0x00),
                    new RegOp(24, 0x54, 0x00),
                    new RegOp(24, 0x41, 0x10),
                }
            },
            // 5: ⑤A 异步 02/02
            new LabMode
            {
                Index = 5,
                Tag = "异步 · 02/02",
                Title = "⑤A 自由异步 · 极脆版",
                Subtitle = "关锁相 (40=00,46=00,b6:53=01) + 平滑 02/02，点回 ①~④ 自动重训。",
                RegSummary = "b24:40=00 46=00 | b6:53=01 | 平滑 02/02",
                Accent = Color.FromArgb(251, 146, 60),
                NeedsCleanSync = false,
                IsAsync = true,
                Ops = new[]
                {
                    new RegOp(0, 0x40, 0x83),
                    new RegOp(0, 0x56, 0x00),
                    new RegOp(5, 0x44, 0x04),
                    new RegOp(6, 0x6B, 0x00),
                    new RegOp(12, 0x4D, 0x02),
                    new RegOp(24, 0x54, 0x02),
                    new RegOp(24, 0x40, 0x00),
                    new RegOp(24, 0x41, 0x11),
                    new RegOp(24, 0x46, 0x00),
                    new RegOp(7, 0x40, 0x41),
                    new RegOp(6, 0x53, 0x01),
                    new RegOp(7, 0x40, 0x40),
                }
            },
            // 6: ⑤B 异步 00/00
            new LabMode
            {
                Index = 6,
                Tag = "异步 · 00/00",
                Title = "⑤B 自由异步 · 零平滑版",
                Subtitle = "关锁相 (40=00,46=00,b6:53=01) + 平滑 00/00，点回 ①~④ 自动重训。",
                RegSummary = "b24:40=00 46=00 | b6:53=01 | 平滑 00/00",
                Accent = Color.FromArgb(244, 63, 94),
                NeedsCleanSync = false,
                IsAsync = true,
                Ops = new[]
                {
                    new RegOp(0, 0x40, 0x83),
                    new RegOp(0, 0x56, 0x00),
                    new RegOp(5, 0x44, 0x04),
                    new RegOp(6, 0x6B, 0x00),
                    new RegOp(12, 0x4D, 0x00),
                    new RegOp(24, 0x54, 0x00),
                    new RegOp(24, 0x40, 0x00),
                    new RegOp(24, 0x41, 0x11),
                    new RegOp(24, 0x46, 0x00),
                    new RegOp(7, 0x40, 0x41),
                    new RegOp(6, 0x53, 0x01),
                    new RegOp(7, 0x40, 0x40),
                }
            }
        };
    }

    struct Telemetry
    {
        public byte SensorPid;
        public byte Squal;
        public byte Shutter;
        public byte Reg0F;
        public byte Reg10;
        public byte B0_40;
        public byte B5_44;
        public byte B6_53;
        public byte B6_6B;
        public byte B12_4D;
        public byte B24_40;
        public byte B24_41;
        public byte B24_46;
        public byte B24_54;
    }

    class V4Hid : IDisposable
    {
        const ushort VID = 0x1532;
        const ushort PID_WIRED = 0x00E5;
        const ushort PID_WIRELESS = 0x00E6;

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(IntPtr h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out HIDP_CAPS c);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(IntPtr h, byte[] b, int len);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(IntPtr h, byte[] b, int len);
        [DllImport("setupapi.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr hw, uint f);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, uint i, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr det, uint sz, out uint req, IntPtr inf);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern IntPtr CreateFile(string fn, uint acc, uint share, IntPtr sec, uint disp, uint fl, IntPtr tpl);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        [StructLayout(LayoutKind.Sequential)] struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID, ProductID, VersionNumber; }
        [StructLayout(LayoutKind.Sequential)] struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices;
            public ushort NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }
        [StructLayout(LayoutKind.Sequential)] struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public uint Flags; public IntPtr Reserved; }

        static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);
        IntPtr _h = IntPtr.Zero;
        readonly object _lock = new object();

        public ushort Pid { get; private set; }
        public string FwVersion { get; private set; }
        public bool HookReady { get; private set; }
        public bool IsConnected { get { return _h != IntPtr.Zero; } }

        public bool Connect()
        {
            lock (_lock)
            {
                Disconnect();
                Guid g; HidD_GetHidGuid(out g);
                IntPtr list = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
                if (list == INVALID_HANDLE) return false;
                try
                {
                    var ifd = new SP_DEVICE_INTERFACE_DATA();
                    ifd.cbSize = Marshal.SizeOf(ifd);
                    for (uint i = 0; SetupDiEnumDeviceInterfaces(list, IntPtr.Zero, ref g, i, ref ifd); i++)
                    {
                        uint req = 0;
                        SetupDiGetDeviceInterfaceDetail(list, ref ifd, IntPtr.Zero, 0, out req, IntPtr.Zero);
                        if (req == 0) continue;
                        IntPtr mem = Marshal.AllocHGlobal((int)req);
                        try
                        {
                            Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                            if (!SetupDiGetDeviceInterfaceDetail(list, ref ifd, mem, req, out req, IntPtr.Zero)) continue;
                            string path = Marshal.PtrToStringAuto(IntPtr.Add(mem, 4));
                            IntPtr h = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                            if (h == INVALID_HANDLE) continue;
                            var attr = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                            IntPtr ppd;
                            if (HidD_GetAttributes(h, ref attr) && attr.VendorID == VID &&
                                (attr.ProductID == PID_WIRED || attr.ProductID == PID_WIRELESS) &&
                                HidD_GetPreparsedData(h, out ppd))
                            {
                                HIDP_CAPS caps;
                                int st = HidP_GetCaps(ppd, out caps);
                                HidD_FreePreparsedData(ppd);
                                if (st >= 0 && caps.FeatureReportByteLength == 91)
                                {
                                    byte[] resp;
                                    if (SendRaw(h, 0x1F, 0x00, 0x81, new byte[2], out resp))
                                    {
                                        _h = h;
                                        Pid = attr.ProductID;
                                        FwVersion = string.Format("{0}.{1:D2}.{2:D2}", resp[9], resp[10], resp[11]);
                                        byte spid;
                                        HookReady = RegReadInternal(0, 0x00, out spid) && spid == 0x5A;
                                        return true;
                                    }
                                }
                            }
                            CloseHandle(h);
                        }
                        finally { Marshal.FreeHGlobal(mem); }
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(list); }
                return false;
            }
        }

        public void Disconnect()
        {
            if (_h != IntPtr.Zero) { CloseHandle(_h); _h = IntPtr.Zero; }
            Pid = 0; FwVersion = "--"; HookReady = false;
        }

        public void Dispose() { Disconnect(); }

        bool SendRaw(IntPtr h, byte tx, byte cls, byte cmd, byte[] args, out byte[] resp)
        {
            resp = new byte[91];
            byte[] req = new byte[91];
            req[2] = tx;
            req[6] = (byte)args.Length;
            req[7] = cls;
            req[8] = cmd;
            Array.Copy(args, 0, req, 9, args.Length);
            byte crc = 0;
            for (int i = 3; i < 89; i++) crc ^= req[i];
            req[89] = crc;

            for (int attempt = 0; attempt < 5; attempt++)
            {
                if (!HidD_SetFeature(h, req, 91)) { Thread.Sleep(15); continue; }
                for (int w = 0; w < 22; w++)
                {
                    Thread.Sleep(w == 0 ? 10 : 16);
                    Array.Clear(resp, 0, 91);
                    if (!HidD_GetFeature(h, resp, 91)) continue;
                    byte st = resp[1];
                    if (st == 0x01) continue;
                    if (st == 0x02 && resp[7] == cls && resp[8] == cmd) return true;
                    break;
                }
                Thread.Sleep(22);
            }
            return false;
        }

        bool RegReadInternal(byte bank, byte reg, out byte val)
        {
            val = 0;
            if (_h == IntPtr.Zero) return false;
            byte[] r;
            if (!SendRaw(_h, 0x1F, 0x0B, 0x86, new byte[] { 0x02, bank, reg, 0x00 }, out r)) return false;
            if (r[9] != 0xAA) return false;
            val = r[12];
            return true;
        }

        bool RegWriteInternal(byte bank, byte reg, byte val)
        {
            if (_h == IntPtr.Zero) return false;
            byte[] r;
            if (!SendRaw(_h, 0x1F, 0x0B, 0x86, new byte[] { 0x01, bank, reg, val }, out r)) return false;
            return r[9] == 0xAA;
        }

        // 智能按需重训 40 拍锁相：只有当前处于 ⑤ 异步态（b24:40!=41 或 b24:46!=80）时才触发 4K->8K 软重训
        bool EnsureClean8KLockInternal(out bool retrained, out string err)
        {
            retrained = false;
            err = null;
            byte b40, b46;
            if (!RegReadInternal(24, 0x40, out b40) || !RegReadInternal(24, 0x46, out b46))
            {
                err = "读取锁相状态失败";
                return false;
            }
            if (b40 == 0x41 && b46 == 0x80) return true; // 锁相完好，零损跳过

            for (int attempt = 0; attempt < 2; attempt++)
            {
                byte[] r;
                SendRaw(_h, 0x1F, 0x00, 0x40, new byte[] { 0x00, 0x02 }, out r);
                SendRaw(_h, 0x1F, 0x00, 0x40, new byte[] { 0x01, 0x02 }, out r);
                Thread.Sleep(180);
                SendRaw(_h, 0x1F, 0x00, 0x40, new byte[] { 0x00, 0x01 }, out r);
                SendRaw(_h, 0x1F, 0x00, 0x40, new byte[] { 0x01, 0x01 }, out r);
                Thread.Sleep(240);

                if (RegReadInternal(24, 0x40, out b40) && RegReadInternal(24, 0x46, out b46) && b40 == 0x41 && b46 == 0x80)
                {
                    retrained = true;
                    return true;
                }
            }

            err = (Pid == PID_WIRED)
                ? "有线模式下固件跳过 4K 重训，脱离 ⑤ 请拔插一次 USB 线（无线自动免重启）"
                : "自动重训超时，请开关一次鼠标底部电源恢复 40 拍锁相";
            return false;
        }

        public bool ApplyMode(LabMode m, out bool retrained, out string err)
        {
            lock (_lock)
            {
                retrained = false;
                err = null;
                if (_h == IntPtr.Zero) { err = "未连接 V4 设备"; return false; }
                if (!HookReady) { err = "固件未启用 Livehook（需 v1.05.00/v1.06.00）"; return false; }

                if (m.NeedsCleanSync)
                {
                    if (!EnsureClean8KLockInternal(out retrained, out err)) return false;
                }

                foreach (var op in m.Ops)
                {
                    if (!RegWriteInternal(op.Bank, op.Reg, op.Val))
                    {
                        err = string.Format("写入 b{0}:0x{1:X2}=0x{2:X2} 失败", op.Bank, op.Reg, op.Val);
                        return false;
                    }
                }
                Thread.Sleep(45);
                return true;
            }
        }

        public bool RestorePersistSafe(out bool retrained, out string err)
        {
            lock (_lock)
            {
                retrained = false;
                err = null;
                if (_h == IntPtr.Zero) { err = "未连接 V4 设备"; return false; }
                if (!EnsureClean8KLockInternal(out retrained, out err)) return false;

                byte[] r;
                bool hasPersist = SendRaw(_h, 0x1F, 0x0B, 0x86, new byte[] { 0x04, 0, 0, 0, 0, 0 }, out r) && r[9] == 0xAA && r[10] == 0xA5;
                byte flags = hasPersist ? r[11] : (byte)0x05;
                byte dz = hasPersist ? (byte)(r[12] & 0x3F) : (byte)0x28;
                byte landA = hasPersist ? r[13] : (byte)0x02;
                byte landB = hasPersist ? r[14] : (byte)0x20;

                bool ok = true;
                ok &= RegWriteInternal(24, 0x41, 0x11);
                ok &= RegWriteInternal(0, 0x40, (byte)(((flags & 1) != 0 ? 0x80 : 0x00) | 0x03));
                ok &= RegWriteInternal(0, 0x56, (byte)((flags & 2) != 0 ? 0x0D : 0x00));
                ok &= RegWriteInternal(5, 0x44, (byte)((flags & 4) != 0 ? 0x44 : 0x04));
                ok &= RegWriteInternal(6, 0x6B, dz);
                ok &= RegWriteInternal(12, 0x4D, landA);
                ok &= RegWriteInternal(24, 0x54, landB);
                if (!ok) { err = "恢复板载槽寄存器失败"; return false; }
                return true;
            }
        }

        public bool ReadTelemetry(out Telemetry t)
        {
            lock (_lock)
            {
                t = new Telemetry();
                if (_h == IntPtr.Zero || !HookReady) return false;
                bool ok = true;
                ok &= RegReadInternal(0, 0x00, out t.SensorPid);
                ok &= RegReadInternal(0, 0x07, out t.Squal);
                ok &= RegReadInternal(0, 0x0B, out t.Shutter);
                ok &= RegReadInternal(0, 0x0F, out t.Reg0F);
                ok &= RegReadInternal(0, 0x10, out t.Reg10);
                ok &= RegReadInternal(0, 0x40, out t.B0_40);
                ok &= RegReadInternal(5, 0x44, out t.B5_44);
                ok &= RegReadInternal(6, 0x53, out t.B6_53);
                ok &= RegReadInternal(6, 0x6B, out t.B6_6B);
                ok &= RegReadInternal(12, 0x4D, out t.B12_4D);
                ok &= RegReadInternal(24, 0x40, out t.B24_40);
                ok &= RegReadInternal(24, 0x41, out t.B24_41);
                ok &= RegReadInternal(24, 0x46, out t.B24_46);
                ok &= RegReadInternal(24, 0x54, out t.B24_54);
                return ok;
            }
        }
    }

    class RawInputMonitor
    {
        const int WM_INPUT = 0x00FF;
        const uint RID_INPUT = 0x10000003;
        const uint RIM_TYPEMOUSE = 0;

        [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort usUsagePage, usUsage; public uint dwFlags; public IntPtr hwndTarget; }
        [StructLayout(LayoutKind.Sequential)] struct RAWINPUTHEADER { public uint dwType, dwSize; public IntPtr hDevice, wParam; }
        [StructLayout(LayoutKind.Sequential)] struct RAWMOUSE { public ushort usFlags; public uint ulButtons, ulRawButtons; public int lLastX, lLastY; public uint ulExtraInformation; }
        [StructLayout(LayoutKind.Sequential)] struct RAWINPUT { public RAWINPUTHEADER header; public RAWMOUSE mouse; }

        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] p, uint n, uint cb);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint cbHdr);

        readonly double[] _ring = new double[2000];
        int _idx = 0, _count = 0, _spikes = 0;
        long _lastTick = 0, _lastMoveMs = 0, _totalPackets = 0;
        double _peakHz = 0;
        readonly double _usPerTick = 1000000.0 / Stopwatch.Frequency;

        public void Register(IntPtr hwnd)
        {
            RegisterRawInputDevices(new[] { new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x02, dwFlags = 0x100, hwndTarget = hwnd } }, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        }

        public void Reset() { _idx = 0; _count = 0; _lastTick = 0; _spikes = 0; _totalPackets = 0; _peakHz = 0; }

        public bool ProcessMessage(ref Message m)
        {
            if (m.Msg != WM_INPUT) return false;
            uint size = 0;
            GetRawInputData(m.LParam, RID_INPUT, IntPtr.Zero, ref size, (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER)));
            if (size == 0 || size > 256) return false;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (GetRawInputData(m.LParam, RID_INPUT, buf, ref size, (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER))) != size) return false;
                var raw = (RAWINPUT)Marshal.PtrToStructure(buf, typeof(RAWINPUT));
                if (raw.header.dwType != RIM_TYPEMOUSE || (raw.mouse.lLastX == 0 && raw.mouse.lLastY == 0)) return false;

                long now = Stopwatch.GetTimestamp();
                _lastMoveMs = Environment.TickCount;
                if (_lastTick != 0)
                {
                    double dtUs = (now - _lastTick) * _usPerTick;
                    if (dtUs >= 20.0 && dtUs <= 2500.0)
                    {
                        _ring[_idx] = dtUs;
                        _idx = (_idx + 1) % _ring.Length;
                        if (_count < _ring.Length) _count++;
                        _totalPackets++;
                        if (dtUs > 300.0) _spikes++;
                    }
                }
                _lastTick = now;
            }
            finally { Marshal.FreeHGlobal(buf); }
            return false;
        }

        public void GetStats(out double hz, out double peakHz, out double avgUs, out double stdUs, out int spikes, out long total, out bool active)
        {
            active = (Environment.TickCount - _lastMoveMs) < 500 && _count > 20;
            spikes = _spikes; total = _totalPackets; peakHz = _peakHz;
            if (_count < 16) { hz = 0; avgUs = 0; stdUs = 0; return; }
            int n = Math.Min(_count, 300);
            double sum = 0;
            for (int i = 0; i < n; i++) sum += _ring[(_idx - 1 - i + _ring.Length) % _ring.Length];
            avgUs = sum / n;
            double varSum = 0;
            for (int i = 0; i < n; i++) { double d = _ring[(_idx - 1 - i + _ring.Length) % _ring.Length] - avgUs; varSum += d * d; }
            stdUs = Math.Sqrt(varSum / n);
            hz = avgUs > 1.0 ? 1000000.0 / avgUs : 0;
            if (active && n >= 100 && hz > _peakHz && hz <= 9000.0) _peakHz = hz;
            peakHz = _peakHz;
        }
    }

    class ModeCard : Control
    {
        public LabMode Mode { get; private set; }
        public bool IsActive { get; set; }
        public bool Compact { get; set; }
        bool _hover;

        public ModeCard(LabMode m, bool compact)
        {
            Mode = m; Compact = compact;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.0f);
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent.BackColor);

            var r = new Rectangle(1, 1, Width - 3, Height - 3);
            Color bg = IsActive ? Color.FromArgb(24, 38, 48) : (_hover ? Color.FromArgb(24, 30, 39) : Color.FromArgb(18, 23, 30));
            Color border = IsActive ? Mode.Accent : (_hover ? Color.FromArgb(72, 86, 106) : Color.FromArgb(40, 49, 62));

            using (var path = RoundRect(r, 8))
            using (var br = new SolidBrush(bg))
            using (var pen = new Pen(border, IsActive ? 1.8f : 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            using (var br = new SolidBrush(IsActive ? Mode.Accent : Color.FromArgb(75, Mode.Accent)))
                g.FillRectangle(br, 2, 10, 4, Height - 20);

            string badge = IsActive ? "当前生效" : Mode.Tag;
            using (var fTag = new Font("Microsoft YaHei UI", 8.0f, FontStyle.Bold))
            {
                Size sz = TextRenderer.MeasureText(badge, fTag);
                var pill = new Rectangle(Width - sz.Width - 22, 9, sz.Width + 12, 21);
                using (var pPath = RoundRect(pill, 10))
                using (var br = new SolidBrush(IsActive ? Mode.Accent : Color.FromArgb(36, Mode.Accent)))
                    g.FillPath(br, pPath);
                TextRenderer.DrawText(g, badge, fTag, pill,
                    IsActive ? Color.FromArgb(10, 14, 18) : Mode.Accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            using (var fTitle = new Font("Microsoft YaHei UI", Compact ? 9.8f : 10.0f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, Mode.Title, fTitle, new Rectangle(14, 7, Width - 125, 24),
                    Color.FromArgb(241, 245, 249), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            using (var fSub = new Font("Microsoft YaHei UI", 8.3f))
            {
                TextRenderer.DrawText(g, Mode.Subtitle, fSub, new Rectangle(14, 33, Width - 24, 20),
                    Color.FromArgb(156, 169, 188), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            using (var fMono = new Font("Consolas", 8.4f))
            {
                TextRenderer.DrawText(g, Mode.RegSummary, fMono, new Rectangle(14, 54, Width - 24, 20),
                    IsActive ? Mode.Accent : Color.FromArgb(125, 211, 252),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            var p = new GraphicsPath(); int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
    }

    class LabForm : Form
    {
        readonly V4Hid _dev = new V4Hid();
        readonly RawInputMonitor _raw = new RawInputMonitor();
        readonly List<ModeCard> _cards = new List<ModeCard>();
        readonly string _shotPath;

        Label _lblDevBadge, _lblStatus, _lblTeleMain, _lblTeleDetail, _lblHz, _lblJitter, _lblSpikes;
        System.Windows.Forms.Timer _uiTimer;
        bool _busy = false;

        static readonly Color BgMain = Color.FromArgb(11, 15, 20);
        static readonly Color BgPanel = Color.FromArgb(18, 23, 30);
        static readonly Color BorderDim = Color.FromArgb(40, 49, 62);
        static readonly Color TextHi = Color.FromArgb(241, 245, 249);
        static readonly Color TextMid = Color.FromArgb(156, 169, 188);
        static readonly Color AccentGreen = Color.FromArgb(34, 211, 136);

        public LabForm(string shotPath)
        {
            _shotPath = shotPath;
            Text = "Viper V4 Pro · 帧同步与零平滑对照测试台 v4（无线自动软重训）";
            ClientSize = new Size(960, 710);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgMain;
            ForeColor = TextHi;
            Font = new Font("Microsoft YaHei UI", 9.0f);
            DoubleBuffered = true;

            BuildUi();

            Load += (s, e) =>
            {
                _raw.Register(Handle);
                ConnectAndRefresh();
                _uiTimer = new System.Windows.Forms.Timer { Interval = 180 };
                _uiTimer.Tick += (ts, te) => UpdateRawPanel();
                _uiTimer.Start();

                if (!string.IsNullOrEmpty(_shotPath))
                {
                    var shotTimer = new System.Windows.Forms.Timer { Interval = 450 };
                    shotTimer.Tick += (ss, se) => { shotTimer.Stop(); SaveScreenshot(_shotPath); Close(); };
                    shotTimer.Start();
                }
            };
            FormClosed += (s, e) => { if (_uiTimer != null) _uiTimer.Stop(); _dev.Dispose(); };
        }

        protected override void WndProc(ref Message m) { _raw.ProcessMessage(ref m); base.WndProc(ref m); }

        void BuildUi()
        {
            // Top bar
            var top = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Color.FromArgb(15, 20, 27) };
            top.Paint += (s, e) => { using (var p = new Pen(BorderDim)) e.Graphics.DrawLine(p, 0, top.Height - 1, top.Width, top.Height - 1); };

            top.Controls.Add(new Label { Text = "Viper V4 Pro · 帧同步与 00/00 零平滑对照测试台 v4", Font = new Font("Microsoft YaHei UI", 12.2f, FontStyle.Bold), ForeColor = TextHi, AutoSize = true, Location = new Point(16, 8) });
            top.Controls.Add(new Label { Text = "纯临时 RAM 写入 · 切离 ⑤ 无线自动软重训 40 拍锁相（免重启）", Font = new Font("Microsoft YaHei UI", 8.5f), ForeColor = TextMid, AutoSize = true, Location = new Point(17, 32) });

            var btnReconnect = MakeBtn("刷新设备", Color.FromArgb(30, 41, 59), TextHi, 88, 30);
            btnReconnect.Location = new Point(ClientSize.Width - 104, 13);
            btnReconnect.Click += (s, e) => ConnectAndRefresh();

            _lblDevBadge = new Label { Text = "正在检测设备...", Font = new Font("Consolas", 9.0f, FontStyle.Bold), ForeColor = AccentGreen, TextAlign = ContentAlignment.MiddleRight, Size = new Size(310, 30), Location = new Point(ClientSize.Width - 424, 13) };
            top.Controls.Add(_lblDevBadge);
            top.Controls.Add(btnReconnect);

            // Bottom bar
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.FromArgb(15, 20, 27), Padding = new Padding(16, 10, 16, 10) };
            bottom.Paint += (s, e) => { using (var p = new Pen(BorderDim)) e.Graphics.DrawLine(p, 0, 0, bottom.Width, 0); };

            var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 350, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Color.Transparent };
            var btnRestoreStock = MakeBtn("↺ 一键还原原厂 8K", Color.FromArgb(217, 119, 6), Color.White, 162, 34);
            btnRestoreStock.Margin = new Padding(8, 0, 0, 0);
            btnRestoreStock.Click += (s, e) => ApplyCardMode(_cards[0]);
            var btnRestorePersist = MakeBtn("恢复板载持久设置", Color.FromArgb(30, 64, 105), Color.White, 152, 34);
            btnRestorePersist.Click += (s, e) => DoRestorePersist();
            btnPanel.Controls.Add(btnRestoreStock);
            btnPanel.Controls.Add(btnRestorePersist);

            _lblStatus = new Label { Dock = DockStyle.Fill, Text = "就绪：左列平滑 02/02，右列零平滑 00/00，直接点击即生效。", ForeColor = TextMid, Font = new Font("Microsoft YaHei UI", 8.9f), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            bottom.Controls.Add(_lblStatus);
            bottom.Controls.Add(btnPanel);

            // Body
            var body = new Panel { Dock = DockStyle.Fill, BackColor = BgMain };

            // Row 0: ① 原厂基线通栏 (y=12, h=78)
            var c0 = new ModeCard(ModeCatalog.Modes[0], false) { Location = new Point(16, 12), Size = new Size(ClientSize.Width - 32, 78) };
            c0.Click += (s, e) => ApplyCardMode(c0);
            _cards.Add(c0);
            body.Controls.Add(c0);

            // Column headers (y=98, h=20)
            int colW = (ClientSize.Width - 32 - 12) / 2; // 458px
            int col2X = 16 + colW + 12;
            body.Controls.Add(new Label { Text = "▼  左列：落地平滑 02/02（极脆低阻尼）", Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(148, 163, 184), Location = new Point(18, 97), AutoSize = true });
            body.Controls.Add(new Label { Text = "▼  右列：落地平滑 00/00（零平滑极限）", Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold), ForeColor = AccentGreen, Location = new Point(col2X + 2, 97), AutoSize = true });

            // 2x3 Matrix (y=120 .. 378)
            int[] rowY = { 120, 206, 292 };
            for (int row = 0; row < 3; row++)
            {
                int idxL = 1 + row * 2;
                int idxR = 2 + row * 2;
                var cL = new ModeCard(ModeCatalog.Modes[idxL], true) { Location = new Point(16, rowY[row]), Size = new Size(colW, 78) };
                var cR = new ModeCard(ModeCatalog.Modes[idxR], true) { Location = new Point(col2X, rowY[row]), Size = new Size(colW, 78) };
                cL.Click += (s, e) => ApplyCardMode(cL);
                cR.Click += (s, e) => ApplyCardMode(cR);
                _cards.Add(cL); _cards.Add(cR);
                body.Controls.Add(cL); body.Controls.Add(cR);
            }

            // Telemetry & Raw Input row (y=382, h=144 -> bottom at 526, window body height=598 -> plenty of breathing room!)
            // Wait: 710 - 56 - 56 = 598! Put telemetry at y=388, h=148 -> ends at 536! Or shrink ClientSize height to 660 so there's zero wasted space!
            ClientSize = new Size(960, 650); // body height = 538; y=384, h=142 -> ends at 526 (12px bottom margin!)
            btnReconnect.Location = new Point(ClientSize.Width - 104, 13);
            _lblDevBadge.Location = new Point(ClientSize.Width - 424, 13);

            int boxY = 382, boxH = 142;
            var teleBox = MakeCardPanel("实时传感器硬件遥测（确认写入生效）", 16, boxY, 514, boxH);
            var btnReadNow = MakeBtn("回读", Color.FromArgb(30, 41, 59), TextHi, 58, 24);
            btnReadNow.Font = new Font("Microsoft YaHei UI", 8.2f);
            btnReadNow.Location = new Point(444, 7);
            btnReadNow.Click += (s, e) => RefreshTelemetry();
            teleBox.Controls.Add(btnReadNow);

            _lblTeleMain = new Label { Text = "等待连接设备读取硬件寄存器...", Font = new Font("Consolas", 10.0f, FontStyle.Bold), ForeColor = AccentGreen, Location = new Point(14, 42), Size = new Size(486, 26) };
            _lblTeleDetail = new Label { Text = "b24:40/41/46=-- | 0F/10=-- | SQUAL=--\r\n落地平滑=-- | 死区=-- | CPI降档=-- | b6:53=--", Font = new Font("Consolas", 8.8f), ForeColor = TextMid, Location = new Point(14, 72), Size = new Size(486, 56) };
            teleBox.Controls.Add(_lblTeleMain);
            teleBox.Controls.Add(_lblTeleDetail);

            var rawBox = MakeCardPanel("实时晃动 8K 回报率与抖动仪", 542, boxY, 402, boxH);
            var btnResetRaw = MakeBtn("清零", Color.FromArgb(30, 41, 59), TextHi, 58, 24);
            btnResetRaw.Font = new Font("Microsoft YaHei UI", 8.2f);
            btnResetRaw.Location = new Point(332, 7);
            btnResetRaw.Click += (s, e) => { _raw.Reset(); UpdateRawPanel(); };
            rawBox.Controls.Add(btnResetRaw);

            _lblHz = new Label { Text = "-- Hz（快速画圈测 8K）", Font = new Font("Consolas", 11.5f, FontStyle.Bold), ForeColor = Color.FromArgb(56, 189, 248), Location = new Point(14, 42), Size = new Size(374, 28) };
            _lblJitter = new Label { Text = "均隔: -- µs  |  抖动 StdDev: -- µs", Font = new Font("Consolas", 9.0f), ForeColor = TextHi, Location = new Point(14, 76), Size = new Size(374, 24) };
            _lblSpikes = new Label { Text = "尖峰(>300µs): 0  |  样本: 0", Font = new Font("Consolas", 8.6f), ForeColor = TextMid, Location = new Point(14, 104), Size = new Size(374, 24) };
            rawBox.Controls.Add(_lblHz);
            rawBox.Controls.Add(_lblJitter);
            rawBox.Controls.Add(_lblSpikes);

            body.Controls.Add(teleBox);
            body.Controls.Add(rawBox);

            Controls.Add(body);
            Controls.Add(bottom);
            Controls.Add(top);
        }

        Panel MakeCardPanel(string title, int x, int y, int w, int h)
        {
            var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = BgPanel };
            p.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderDim)) e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                using (var pen = new Pen(Color.FromArgb(30, 38, 48))) e.Graphics.DrawLine(pen, 12, 34, p.Width - 12, 34);
            };
            p.Controls.Add(new Label { Text = title, Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold), ForeColor = TextHi, Location = new Point(14, 9), AutoSize = true });
            return p;
        }

        Button MakeBtn(string text, Color bg, Color fg, int w, int h)
        {
            var b = new Button { Text = text, Size = new Size(w, h), FlatStyle = FlatStyle.Flat, BackColor = bg, ForeColor = fg, Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Color.FromArgb(60, 74, 94);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        void SetStatus(string text, Color? color = null)
        {
            _lblStatus.Text = string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, text);
            _lblStatus.ForeColor = color ?? TextMid;
        }

        void ConnectAndRefresh()
        {
            if (_dev.Connect())
            {
                string conn = _dev.Pid == 0x00E6 ? "无线 00E6" : "有线 00E5";
                _lblDevBadge.Text = string.Format("{0} · FW {1} · {2}", conn, _dev.FwVersion, _dev.HookReady ? "Livehook 就绪" : "无 Hook");
                _lblDevBadge.ForeColor = _dev.HookReady ? AccentGreen : Color.FromArgb(248, 113, 113);
                RefreshTelemetry();
                SetStatus(_dev.HookReady ? "已连接 Viper V4 Pro：左列 02/02、右列 00/00，切离 ⑤ 无线自动软重训。" : "未检测到 Livehook，请确认固件为 v1.05.00/v1.06.00。",
                    _dev.HookReady ? AccentGreen : Color.FromArgb(248, 113, 113));
            }
            else
            {
                _lblDevBadge.Text = "未检测到 Viper V4 Pro";
                _lblDevBadge.ForeColor = Color.FromArgb(248, 113, 113);
                _lblTeleMain.Text = "请插入 Viper V4 Pro 后点「刷新设备」";
                _lblTeleMain.ForeColor = Color.FromArgb(248, 113, 113);
                SetStatus("未找到 Viper V4 Pro 设备。", Color.FromArgb(248, 113, 113));
            }
        }

        void RefreshTelemetry()
        {
            Telemetry t;
            if (!_dev.ReadTelemetry(out t))
            {
                _lblTeleMain.Text = "无法读取传感器寄存器（请检查连接与 Livehook）";
                _lblTeleMain.ForeColor = Color.FromArgb(248, 113, 113);
                return;
            }

            string syncDesc;
            Color mainCol;
            if (t.B24_40 == 0x00 && t.B24_46 == 0x00)
            {
                syncDesc = string.Format("自由异步模式 (Frame Sync 关) | 0F/10={0:X2}/{1:X2} | SQUAL={2:X2}", t.Reg0F, t.Reg10, t.Squal);
                mainCol = Color.FromArgb(251, 146, 60);
            }
            else if (t.B24_41 == 0x10 && t.Reg0F == 0x00 && t.Reg10 == 0x01)
            {
                syncDesc = string.Format("16K 无损锁相 (41=10) | 0F/10=00/01 | SQUAL=0x{0:X2}", t.Squal);
                mainCol = Color.FromArgb(56, 189, 248);
            }
            else
            {
                syncDesc = string.Format("8K Frame Sync 锁相 | 0F/10={0:X2}/{1:X2} | SQUAL=0x{2:X2}", t.Reg0F, t.Reg10, t.Squal);
                mainCol = AccentGreen;
            }

            _lblTeleMain.Text = syncDesc;
            _lblTeleMain.ForeColor = mainCol;
            _lblTeleDetail.Text = string.Format(
                "PID=0x{0:X2} | b24:40={1:X2} 41={2:X2} 46={3:X2} | b6:53={4:X2} | 曝光={5:X2}\r\n落地平滑={6:X2}/{7:X2} | 死区=0x{8:X2} | CPI降档={9}(0x{10:X2}) | 禁休眠={11}",
                t.SensorPid, t.B24_40, t.B24_41, t.B24_46, t.B6_53, t.Shutter,
                t.B12_4D, t.B24_54, t.B6_6B & 0x3F, ((t.B5_44 & 0x40) != 0 ? "开" : "关"), t.B5_44,
                ((t.B0_40 & 0x80) != 0 ? "开" : "关"));

            bool isZero = (t.B12_4D == 0x00 && t.B24_54 == 0x00);
            bool isCrisp = (t.B12_4D == 0x02 && t.B24_54 == 0x02);
            bool noDzCpi = ((t.B6_6B & 0x3F) == 0 && (t.B5_44 & 0x40) == 0);
            int match = -1;
            if (t.B24_40 == 0x00 && t.B24_46 == 0x00)
                match = isZero ? 6 : (isCrisp ? 5 : -1);
            else if (t.B24_41 == 0x10 && t.B24_40 == 0x41 && t.B24_46 == 0x80)
                match = isZero ? 4 : (isCrisp ? 3 : -1);
            else if (t.B24_41 == 0x11 && t.B24_40 == 0x41 && t.B24_46 == 0x80)
            {
                if (isZero && noDzCpi) match = 2;
                else if (isCrisp && noDzCpi) match = 1;
                else if (t.B12_4D == 0x02 && t.B24_54 == 0x20 && (t.B6_6B & 0x3F) == 0x28 && (t.B5_44 & 0x40) != 0) match = 0;
            }
            SetActiveCard(match);
        }

        void SetActiveCard(int idx)
        {
            foreach (var c in _cards) { bool a = (c.Mode.Index == idx); if (c.IsActive != a) { c.IsActive = a; c.Invalidate(); } }
        }

        void ApplyCardMode(ModeCard card)
        {
            if (_busy) return;
            if (!_dev.IsConnected) { ConnectAndRefresh(); if (!_dev.IsConnected) return; }
            _busy = true;
            SetStatus("正在切换至：" + card.Mode.Title + " ...", Color.FromArgb(250, 204, 21));
            Cursor = Cursors.WaitCursor;
            Application.DoEvents();
            try
            {
                bool retrained; string err;
                if (_dev.ApplyMode(card.Mode, out retrained, out err))
                {
                    _raw.Reset();
                    RefreshTelemetry();
                    SetActiveCard(card.Mode.Index);
                    string prefix = retrained ? "已自动软重训 40 拍锁相（免重启）→ " : "已生效：";
                    SetStatus(prefix + card.Mode.Title, card.Mode.Accent);
                }
                else
                {
                    SetStatus("切换失败：" + err, Color.FromArgb(248, 113, 113));
                }
            }
            finally { Cursor = Cursors.Default; _busy = false; }
        }

        void DoRestorePersist()
        {
            if (_busy) return;
            if (!_dev.IsConnected) { ConnectAndRefresh(); if (!_dev.IsConnected) return; }
            _busy = true; Cursor = Cursors.WaitCursor;
            SetStatus("正在恢复板载持久设置...", Color.FromArgb(250, 204, 21));
            Application.DoEvents();
            try
            {
                bool retrained; string err;
                if (_dev.RestorePersistSafe(out retrained, out err))
                {
                    _raw.Reset();
                    RefreshTelemetry();
                    SetStatus((retrained ? "已自动软重训 40 拍锁相 → " : "") + "已恢复鼠标板载持久设置。", AccentGreen);
                }
                else SetStatus("恢复失败：" + err, Color.FromArgb(248, 113, 113));
            }
            finally { Cursor = Cursors.Default; _busy = false; }
        }

        void UpdateRawPanel()
        {
            double hz, peakHz, avg, std; int spikes; long total; bool active;
            _raw.GetStats(out hz, out peakHz, out avg, out std, out spikes, out total, out active);
            if (hz > 10)
            {
                _lblHz.Text = peakHz > 100
                    ? string.Format("{0:F0} Hz · 峰值 {1:F0} Hz", hz, peakHz)
                    : string.Format("{0:F0} Hz {1}", hz, active ? "● 采样中" : "（已暂停）");
                _lblHz.ForeColor = (peakHz >= 7000 || hz >= 7000) ? AccentGreen : (hz >= 3500 ? Color.FromArgb(56, 189, 248) : Color.FromArgb(251, 146, 60));
                _lblJitter.Text = string.Format("均隔: {0:F1} µs  |  抖动 StdDev: {1:F1} µs", avg, std);
                _lblSpikes.Text = string.Format("尖峰(>300µs): {0}  |  样本: {1}", spikes, total);
            }
            else
            {
                _lblHz.Text = "-- Hz（快速画圈测 8K）";
                _lblHz.ForeColor = Color.FromArgb(56, 189, 248);
                _lblJitter.Text = "均隔: -- µs  |  抖动 StdDev: -- µs";
                _lblSpikes.Text = "尖峰(>300µs): 0  |  样本: 0";
            }
        }

        void SaveScreenshot(string path)
        {
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
