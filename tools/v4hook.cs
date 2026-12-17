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
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class V4HookTool
{
    const int REPORT_BYTES = 91;
    const int ARG_BYTES = 80;
    const byte MOUSE_TX = 0x1F;
    const byte RECEIVER_TX = 0xFF;

    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVICE_INTERFACE_DATA
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct HIDD_ATTRIBUTES
    {
        public uint Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct HIDP_CAPS
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid hidGuid);
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(IntPtr h, ref HIDD_ATTRIBUTES attr);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr pp);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr pp);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, out HIDP_CAPS caps);
    [DllImport("hid.dll")] static extern bool HidD_SetFeature(IntPtr h, byte[] buf, uint len);
    [DllImport("hid.dll")] static extern bool HidD_GetFeature(IntPtr h, byte[] buf, uint len);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevsW(ref Guid classGuid, string enumerator, IntPtr hwndParent, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr devInfo, IntPtr devInfoData, ref Guid guid, uint idx, ref SP_DEVICE_INTERFACE_DATA data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr devInfo, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint detailSize, out uint reqSize, IntPtr devInfoData);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr devInfo);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr h);

    static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);

    class DevInfo
    {
        public ushort Pid;
        public string Path;
        public string Name;
    }

    static List<DevInfo> Discover()
    {
        var list = new List<DevInfo>();
        Guid g;
        HidD_GetHidGuid(out g);
        IntPtr info = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x12);
        if (info == INVALID_HANDLE) return list;
        try
        {
            for (uint i = 0; ; i++)
            {
                var iface = new SP_DEVICE_INTERFACE_DATA();
                iface.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                if (!SetupDiEnumDeviceInterfaces(info, IntPtr.Zero, ref g, i, ref iface)) break;
                uint req = 0;
                SetupDiGetDeviceInterfaceDetailW(info, ref iface, IntPtr.Zero, 0, out req, IntPtr.Zero);
                if (req < 6 || req > 65536) continue;
                IntPtr mem = Marshal.AllocHGlobal((int)req);
                try
                {
                    Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                    uint dummy;
                    if (SetupDiGetDeviceInterfaceDetailW(info, ref iface, mem, req, out dummy, IntPtr.Zero))
                    {
                        string path = Marshal.PtrToStringUni(new IntPtr(mem.ToInt64() + 4));
                        string up = path.ToUpperInvariant();
                        if (!up.Contains("VID_1532")) continue;
                        if (!up.Contains("PID_00E5") && !up.Contains("PID_00E6") &&
                            !up.Contains("PID_00C0") && !up.Contains("PID_00C1")) continue;
                        IntPtr h = OpenFeature(path);
                        if (h == INVALID_HANDLE) continue;
                        try
                        {
                            var attr = new HIDD_ATTRIBUTES();
                            attr.Size = (uint)Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
                            if (!HidD_GetAttributes(h, ref attr) || attr.VendorID != 0x1532) continue;
                            IntPtr pp;
                            if (!HidD_GetPreparsedData(h, out pp)) continue;
                            try
                            {
                                HIDP_CAPS caps;
                                if (HidP_GetCaps(pp, out caps) == 0x00110000 && caps.FeatureReportByteLength == REPORT_BYTES)
                                {
                                    string label = attr.ProductID == 0x00E5 ? "Viper V4 Pro USB" :
                                                   attr.ProductID == 0x00E6 ? "Viper V4 Pro Wireless" :
                                                   attr.ProductID == 0x00C0 ? "Viper V3 Pro USB" : "Viper V3 Pro Wireless";
                                    list.Add(new DevInfo { Pid = attr.ProductID, Path = path, Name = label });
                                }
                            }
                            finally { HidD_FreePreparsedData(pp); }
                        }
                        finally { CloseHandle(h); }
                    }
                }
                finally { Marshal.FreeHGlobal(mem); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(info); }
        return list;
    }

    static IntPtr OpenFeature(string path)
    {
        return CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
    }

    static byte PacketXor(byte[] p)
    {
        byte v = 0;
        for (int j = 3; j <= 88; j++) v ^= p[j];
        return v;
    }

    static bool Matches(byte[] r, byte[] t)
    {
        return r[0] == 0 && r[2] == t[2] && r[7] == t[7] && r[8] == t[8] && r[89] == PacketXor(r);
    }

    static bool Exchange(IntPtr h, byte txid, byte cls, byte cmd, byte[] args, int len, out byte[] outBuf, out int status)
    {
        outBuf = new byte[ARG_BYTES];
        status = -1;
        byte[] t = new byte[REPORT_BYTES];
        byte[] r = new byte[REPORT_BYTES];
        if (args != null && len > 0) Array.Copy(args, 0, t, 9, len);
        t[2] = txid; t[6] = (byte)len; t[7] = cls; t[8] = cmd;
        t[89] = PacketXor(t);

        bool readOnly = (cmd & 0x80) != 0;
        if (cls == 11 && cmd == 0x86 && len >= 1) readOnly = (t[9] == 2);

        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (!HidD_SetFeature(h, t, REPORT_BYTES)) return false;
            Thread.Sleep(attempt == 0 ? 25 : 60);
            bool matched = false;
            for (int poll = 0; poll < 8; poll++)
            {
                Array.Clear(r, 0, r.Length);
                if (!HidD_GetFeature(h, r, REPORT_BYTES)) return false;
                matched = Matches(r, t);
                if (matched)
                {
                    status = r[1];
                    if (r[1] == 2)
                    {
                        if (cls == 11 && cmd == 0x86)
                        {
                            bool validAck = (t[9] == 3 || t[9] == 4)
                                ? (r[9] == 0xAA)
                                : (r[9] == 0xAA && r[10] == t[10] && r[11] == t[11]);
                            if (!validAck)
                            {
                                status = 5;
                                return false;
                            }
                        }
                        Array.Copy(r, 9, outBuf, 0, ARG_BYTES);
                        return true;
                    }
                    if (r[1] != 1 && r[1] != 0) break;
                }
                Thread.Sleep(15);
            }
            if (!readOnly) break;
            if (matched && status != 1 && status != 0 && status != 4) break;
        }
        return false;
    }

    static bool SpiRead(IntPtr h, byte bank, byte reg, out byte val, out int st)
    {
        val = 0;
        byte[] outBuf;
        bool ok = Exchange(h, MOUSE_TX, 11, 0x86, new byte[] { 2, bank, reg, 0 }, 4, out outBuf, out st);
        if (ok) val = outBuf[3];
        return ok;
    }

    static bool SpiWrite(IntPtr h, byte bank, byte reg, byte val, out int st)
    {
        byte[] outBuf;
        return Exchange(h, MOUSE_TX, 11, 0x86, new byte[] { 1, bank, reg, val }, 4, out outBuf, out st);
    }

    static int CodeToHz(byte code)
    {
        switch (code)
        {
            case 1: return 8000;
            case 2: return 4000;
            case 4: return 2000;
            case 8: return 1000;
            case 16: return 500;
            case 32: return 250;
            case 64: return 125;
            default: return -code;
        }
    }

    static byte HzToCode(int hz)
    {
        switch (hz)
        {
            case 8000: return 1;
            case 4000: return 2;
            case 2000: return 4;
            case 1000: return 8;
            case 500: return 16;
            case 250: return 32;
            case 125: return 64;
            default: return 0;
        }
    }

    static readonly int[][] KeyRegs = new int[][] {
        // Bank 0: ID / Control / DPI / Rest
        new[]{0, 0x00}, new[]{0, 0x01}, new[]{0, 0x02}, new[]{0, 0x40},
        new[]{0, 0x48}, new[]{0, 0x49}, new[]{0, 0x4A}, new[]{0, 0x4B},
        new[]{0, 0x54}, new[]{0, 0x77}, new[]{0, 0x78}, new[]{0, 0x79},
        new[]{0, 0x7A}, new[]{0, 0x7B}, new[]{0, 0x7C}, new[]{0, 0x7E},
        // Bank 5
        new[]{5, 0x43}, new[]{5, 0x44}, new[]{5, 0x46}, new[]{5, 0x51}, new[]{5, 0x53},
        // Bank 6
        new[]{6, 0x53}, new[]{6, 0x54}, new[]{6, 0x57}, new[]{6, 0x62}, new[]{6, 0x6B},
        // Bank 7
        new[]{7, 0x40}, new[]{7, 0x42}, new[]{7, 0x51}, new[]{7, 0x53}, new[]{7, 0x7C}, new[]{7, 0x7D},
        // Bank 10
        new[]{10, 0x48},
        // Bank 12
        new[]{12, 0x4D}, new[]{12, 0x6B},
        // Bank 13
        new[]{13, 0x48}, new[]{13, 0x4F}, new[]{13, 0x6E}, new[]{13, 0x6F}, new[]{13, 0x70}, new[]{13, 0x71},
        // Bank 24
        new[]{24, 0x41}, new[]{24, 0x42}, new[]{24, 0x43}, new[]{24, 0x44}, new[]{24, 0x45}, new[]{24, 0x46},
        new[]{24, 0x54}, new[]{24, 0x72}, new[]{24, 0x79},
        // Bank 31
        new[]{31, 0x4C}, new[]{31, 0x4D}, new[]{31, 0x54}, new[]{31, 0x55}
    };

    static void PrintSnapshot(IntPtr h)
    {
        Console.WriteLine("  --- Sensor Register Snapshot ---");
        foreach (var pair in KeyRegs)
        {
            byte val; int st;
            bool ok = SpiRead(h, (byte)pair[0], (byte)pair[1], out val, out st);
            Console.WriteLine("    bank {0,2} reg 0x{1:X2} = {2}",
                pair[0], pair[1], ok ? string.Format("0x{0:X2} ({0})", val) : string.Format("FAIL(st={0})", st));
        }
    }

    static int Main(string[] args)
    {
        var devs = Discover();
        Console.WriteLine("Discovered {0} Razer HID feature interface(s):", devs.Count);
        for (int i = 0; i < devs.Count; i++)
            Console.WriteLine("  [{0}] PID=0x{1:X4} ({2}) | {3}", i, devs[i].Pid, devs[i].Name, devs[i].Path);

        if (devs.Count == 0) return 1;

        ushort filterPid = 0;
        int idxFilter = -1;
        bool writeTest = false;
        bool doSnap = false;
        bool rateSweep = false;
        int setRate = 0;
        bool restoreRate = false;
        int readBank = -1, readReg = -1;
        int writeBank = -1, writeReg = -1, writeVal = -1;
        int dumpBank = -1, dumpStart = 0x00, dumpEnd = 0x7E;
        bool rawMode = false;
        byte rawTx = 0x1F, rawCls = 0, rawCmd = 0;
        int rawLen = 0;
        byte[] rawArgs = new byte[80];

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--pid" && i + 1 < args.Length) filterPid = Convert.ToUInt16(args[++i], 16);
            else if (args[i] == "--idx" && i + 1 < args.Length) idxFilter = int.Parse(args[++i]);
            else if (args[i] == "--write-test") writeTest = true;
            else if (args[i] == "--snap") doSnap = true;
            else if (args[i] == "--rate-sweep") rateSweep = true;
            else if (args[i] == "--rate" && i + 1 < args.Length) setRate = int.Parse(args[++i]);
            else if (args[i] == "--restore") restoreRate = true;
            else if (args[i] == "--read" && i + 2 < args.Length)
            {
                readBank = int.Parse(args[++i]);
                readReg = Convert.ToInt32(args[++i], 16);
            }
            else if (args[i] == "--write" && i + 3 < args.Length)
            {
                writeBank = int.Parse(args[++i]);
                writeReg = Convert.ToInt32(args[++i], 16);
                writeVal = Convert.ToInt32(args[++i], 16);
            }
            else if (args[i] == "--dump-bank" && i + 1 < args.Length)
            {
                dumpBank = int.Parse(args[++i]);
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--")) dumpStart = Convert.ToInt32(args[++i], 16);
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--")) dumpEnd = Convert.ToInt32(args[++i], 16);
            }
            else if (args[i] == "--raw" && i + 4 < args.Length)
            {
                rawMode = true;
                rawTx = Convert.ToByte(args[++i], 16);
                rawCls = byte.Parse(args[++i]);
                rawCmd = Convert.ToByte(args[++i], 16);
                rawLen = int.Parse(args[++i]);
                for (int k = 0; k < rawLen && i + 1 < args.Length && !args[i + 1].StartsWith("--"); k++)
                    rawArgs[k] = Convert.ToByte(args[++i], 16);
            }
        }

        // 如果未指定操作模式，则遍历探测所有接口并选出活跃鼠标接口
        bool actionRequested = writeTest || doSnap || rateSweep || setRate > 0 || readBank >= 0 || writeBank >= 0 || dumpBank >= 0 || rawMode;

        DevInfo selected = null;
        for (int i = 0; i < devs.Count; i++)
        {
            if (idxFilter >= 0 && i != idxFilter) continue;
            if (filterPid != 0 && devs[i].Pid != filterPid) continue;
            var d = devs[i];
            IntPtr h = OpenFeature(d.Path);
            if (h == INVALID_HANDLE) { Console.WriteLine("  [{0}] OpenFeature failed", i); continue; }
            try
            {
                byte[] o; int st;
                bool m87 = Exchange(h, MOUSE_TX, 0, 0x87, new byte[4], 4, out o, out st);
                string mVer = m87 ? string.Format("{0:X2}.{1:X2}.{2:X2}.{3:X2}", o[0], o[1], o[2], o[3]) : string.Format("ERR(st={0})", st);

                bool r87 = false; string rVer = "-";
                if (d.Pid == 0x00E6 || d.Pid == 0x00C1)
                {
                    byte[] ro; int rst;
                    r87 = Exchange(h, RECEIVER_TX, 0, 0x87, new byte[4], 4, out ro, out rst);
                    rVer = r87 ? string.Format("{0:X2}.{1:X2}.{2:X2}.{3:X2}", ro[0], ro[1], ro[2], ro[3]) : string.Format("ERR(st={0})", rst);
                }

                // 查轮询率 (0/0xC0)
                byte[] po; int pst;
                string rateStr = "-";
                if (m87 && Exchange(h, MOUSE_TX, 0, 0xC0, new byte[] { 1, 0 }, 2, out po, out pst))
                    rateStr = string.Format("{0}Hz (code={1})", CodeToHz(po[1]), po[1]);

                // 查电池/充电 (7/0x80, 7/0x84)
                string batStr = "-";
                if (m87)
                {
                    byte[] bo, co; int bst, cst;
                    bool bok = Exchange(h, MOUSE_TX, 7, 0x80, new byte[2], 2, out bo, out bst);
                    bool cok = Exchange(h, MOUSE_TX, 7, 0x84, new byte[2], 2, out co, out cst);
                    if (bok || cok)
                        batStr = string.Format("bat={0}%({1}) chg={2}", bok ? (bo[1] * 100 / 255) : -1, bok ? bo[1] : -1, cok ? co[1] : -1);
                }

                // 查 DPI 档位 (4/0x86)
                string dpiStr = "-";
                if (m87)
                {
                    byte[] dpiOut; int dst;
                    byte[] dpiReq = new byte[80]; dpiReq[0] = 1;
                    if (Exchange(h, MOUSE_TX, 4, 0x86, dpiReq, 80, out dpiOut, out dst))
                    {
                        int activeStg = dpiOut[1], cnt = dpiOut[2];
                        var sb = new StringBuilder();
                        sb.AppendFormat("active={0}/{1} [", activeStg, cnt);
                        for (int k = 0; k < cnt && k < 5; k++)
                        {
                            int off = 3 + 7 * k;
                            int x = (dpiOut[off + 1] << 8) | dpiOut[off + 2];
                            int y = (dpiOut[off + 3] << 8) | dpiOut[off + 4];
                            if (k > 0) sb.Append(", ");
                            sb.AppendFormat("{0}:{1}x{2}", dpiOut[off], x, y);
                        }
                        sb.Append("]");
                        dpiStr = sb.ToString();
                    }
                }

                // 查 livehook (11/0x86 read bank 0 reg 0x00)
                byte b0r0 = 0; int hst = -1;
                bool hookOk = m87 && SpiRead(h, 0, 0x00, out b0r0, out hst);

                Console.WriteLine("==> [{0}] PID=0x{1:X4} mouseFW={2} dongleFW={3} rate={4} {5} hook={6}(st={7},b0r0=0x{8:X2})",
                    i, d.Pid, mVer, rVer, rateStr, batStr, hookOk ? 1 : 0, hst, b0r0);
                if (m87) Console.WriteLine("    DPI: {0}", dpiStr);

                if (m87 && selected == null) selected = d;
                if (!actionRequested && hookOk) PrintSnapshot(h);
            }
            finally { CloseHandle(h); }
        }

        if (!actionRequested) return 0;
        if (selected == null)
        {
            if (idxFilter >= 0 && idxFilter < devs.Count) selected = devs[idxFilter];
            else { Console.WriteLine("No responding mouse interface found for requested action."); return 2; }
        }

        IntPtr sh = OpenFeature(selected.Path);
        if (sh == INVALID_HANDLE) { Console.WriteLine("Failed to open selected device"); return 2; }
        try
        {
            Console.WriteLine("Selected PID=0x{0:X4} ({1})", selected.Pid, selected.Name);
            if (rawMode)
            {
                byte[] o; int st;
                bool ok = Exchange(sh, rawTx, rawCls, rawCmd, rawArgs, rawLen, out o, out st);
                Console.WriteLine("RAW ok={0} st={1} out[0..15]={2}", ok, st, BitConverter.ToString(o, 0, 16));
            }
            if (readBank >= 0)
            {
                byte v; int st;
                bool ok = SpiRead(sh, (byte)readBank, (byte)readReg, out v, out st);
                Console.WriteLine("READ bank={0} reg=0x{1:X2} => ok={2} st={3} val=0x{4:X2} ({4})", readBank, readReg, ok, st, v);
            }
            if (writeBank >= 0)
            {
                byte before = 0, after = 0; int st1, st2, st3;
                SpiRead(sh, (byte)writeBank, (byte)writeReg, out before, out st1);
                bool wok = SpiWrite(sh, (byte)writeBank, (byte)writeReg, (byte)writeVal, out st2);
                bool rok = SpiRead(sh, (byte)writeBank, (byte)writeReg, out after, out st3);
                Console.WriteLine("WRITE bank={0} reg=0x{1:X2}: before=0x{2:X2}(st={3}) write(0x{4:X2})={5}(st={6}) after=0x{7:X2}(st={8})",
                    writeBank, writeReg, before, st1, writeVal, wok, st2, after, st3);
            }
            if (writeTest)
            {
                byte b = 6, r = 0x57, orig, verify; int st1, st2, st3;
                bool ok1 = SpiRead(sh, b, r, out orig, out st1);
                Console.WriteLine("WRITE-TEST read bank {0} reg 0x{1:X2}: ok={2} st={3} orig=0x{4:X2}", b, r, ok1, st1, orig);
                if (ok1)
                {
                    bool ok2 = SpiWrite(sh, b, r, orig, out st2);
                    bool ok3 = SpiRead(sh, b, r, out verify, out st3);
                    Console.WriteLine("WRITE-TEST write-same ok={0}(st={1}), readback ok={2}(st={3}) val=0x{4:X2} => {5}",
                        ok2, st2, ok3, st3, verify, (ok2 && ok3 && verify == orig) ? "PASS" : "FAIL");
                }
            }
            if (rateSweep)
            {
                int[] rates = new[] { 8000, 4000, 2000, 1000, 500 };
                byte[] po0; int pst0;
                byte origCode = 0;
                if (Exchange(sh, MOUSE_TX, 0, 0xC0, new byte[] { 1, 0 }, 2, out po0, out pst0)) origCode = po0[1];
                Console.WriteLine("=== Rate Sweep (orig={0}Hz code={1}) ===", CodeToHz(origCode), origCode);
                var table = new int[rates.Length][];
                for (int ri = 0; ri < rates.Length; ri++)
                {
                    byte code = HzToCode(rates[ri]);
                    byte[] wo, ro; int wst, rst;
                    bool ok = Exchange(sh, MOUSE_TX, 0, 0x40, new byte[] { 1, code }, 2, out wo, out wst);
                    Thread.Sleep(1200);
                    Exchange(sh, MOUSE_TX, 0, 0xC0, new byte[] { 1, 0 }, 2, out ro, out rst);
                    Console.WriteLine("  Switched -> {0}Hz (setOk={1}, actual={2}Hz)", rates[ri], ok, CodeToHz(ro[1]));
                    table[ri] = new int[KeyRegs.Length];
                    for (int k = 0; k < KeyRegs.Length; k++)
                    {
                        byte v; int st;
                        table[ri][k] = SpiRead(sh, (byte)KeyRegs[k][0], (byte)KeyRegs[k][1], out v, out st) ? v : -1;
                    }
                }
                if (origCode != 0)
                {
                    byte[] wo, ro; int wst, rst;
                    Exchange(sh, MOUSE_TX, 0, 0x40, new byte[] { 1, origCode }, 2, out wo, out wst);
                    Thread.Sleep(1000);
                    Exchange(sh, MOUSE_TX, 0, 0xC0, new byte[] { 1, 0 }, 2, out ro, out rst);
                    Console.WriteLine("  Restored rate -> {0}Hz (actual={1}Hz)", CodeToHz(origCode), CodeToHz(ro[1]));
                }
                Console.WriteLine();
                Console.WriteLine("Bank  Reg  |  8000Hz  |  4000Hz  |  2000Hz  |  1000Hz  |   500Hz  | Diff?");
                Console.WriteLine("-----------+----------+----------+----------+----------+----------+------");
                for (int k = 0; k < KeyRegs.Length; k++)
                {
                    bool diff = false;
                    for (int ri = 1; ri < rates.Length; ri++)
                        if (table[ri][k] != table[0][k]) diff = true;
                    Console.Write(" {0,2}  0x{1:X2}  |", KeyRegs[k][0], KeyRegs[k][1]);
                    for (int ri = 0; ri < rates.Length; ri++)
                        Console.Write(table[ri][k] >= 0 ? string.Format("  0x{0:X2}    |", table[ri][k]) : "   ERR    |");
                    Console.WriteLine(diff ? " <-- DIFF" : "");
                }
            }
            if (setRate > 0)
            {
                byte code = HzToCode(setRate);
                if (code == 0) { Console.WriteLine("Invalid rate: " + setRate); return 3; }
                byte[] po; int pst;
                byte origCode = 0;
                if (Exchange(sh, MOUSE_TX, 0, 0xC0, new byte[] { 1, 0 }, 2, out po, out pst)) origCode = po[1];
                Console.WriteLine("Current rate: {0}Hz (code={1}), switching to {2}Hz (code={3})...", CodeToHz(origCode), origCode, setRate, code);
                byte[] wo; int wst;
                bool ok = Exchange(sh, MOUSE_TX, 0, 0x40, new byte[] { 1, code }, 2, out wo, out wst);
                Thread.Sleep(1200);
                byte[] po2; int pst2;
                Exchange(sh, MOUSE_TX, 0, 0xC0, new byte[] { 1, 0 }, 2, out po2, out pst2);
                Console.WriteLine("Set rate ok={0}(st={1}), now={2}Hz(code={3})", ok, wst, CodeToHz(po2[1]), po2[1]);
                if (doSnap) PrintSnapshot(sh);
                if (restoreRate && origCode != 0 && origCode != code)
                {
                    Exchange(sh, MOUSE_TX, 0, 0x40, new byte[] { 1, origCode }, 2, out wo, out wst);
                    Thread.Sleep(500);
                    Console.WriteLine("Restored rate to {0}Hz (code={1})", CodeToHz(origCode), origCode);
                }
            }
            else if (doSnap)
            {
                PrintSnapshot(sh);
            }
            if (dumpBank >= 0)
            {
                Console.WriteLine("=== Dump Bank {0} (0x{1:X2}..0x{2:X2}) ===", dumpBank, dumpStart, dumpEnd);
                for (int r = dumpStart; r <= dumpEnd; r++)
                {
                    byte v; int st;
                    bool ok = SpiRead(sh, (byte)dumpBank, (byte)r, out v, out st);
                    if (ok) Console.Write("  {0:X2}:{1:X2}", r, v);
                    else Console.Write("  {0:X2}:--", r);
                    if (((r - dumpStart + 1) % 8) == 0) Console.WriteLine();
                }
                Console.WriteLine();
            }
        }
        finally { CloseHandle(sh); }
        return 0;
    }
}
