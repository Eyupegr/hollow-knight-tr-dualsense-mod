using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using InControl;
using UnityEngine;

public struct DualSenseRawState
{
    public byte LX;
    public byte LY;
    public byte RX;
    public byte RY;
    public byte L2;
    public byte R2;
    public byte B0;
    public byte B1;
    public byte B2;
    public bool Valid;
}

public struct TriggerEffect
{
    public byte Mode;
    public byte P0;
    public byte P1;
    public byte P2;
    public byte P3;
    public byte P4;
    public byte P5;
    public byte P6;
    public byte P7;
    public byte P8;
    public byte P9;

    public static TriggerEffect Off()
    {
        TriggerEffect e = new TriggerEffect();
        e.Mode = 0x05;
        return e;
    }

    public static TriggerEffect Continuous(byte start, byte force)
    {
        TriggerEffect e = new TriggerEffect();
        e.Mode = 0x01;
        e.P0 = start;
        e.P1 = force;
        return e;
    }

    public static TriggerEffect Section(byte start, byte end, byte force)
    {
        TriggerEffect e = new TriggerEffect();
        e.Mode = 0x02;
        e.P0 = start;
        e.P1 = end;
        e.P2 = force;
        return e;
    }

    public static TriggerEffect Vibration(byte freq, byte amp, byte start)
    {
        TriggerEffect e = new TriggerEffect();
        e.Mode = 0x06;
        e.P0 = freq;
        e.P1 = amp;
        e.P2 = start;
        return e;
    }

    public bool EqualsEffect(TriggerEffect other)
    {
        return Mode == other.Mode &&
               P0 == other.P0 && P1 == other.P1 && P2 == other.P2 &&
               P3 == other.P3 && P4 == other.P4 && P5 == other.P5 &&
               P6 == other.P6 && P7 == other.P7 && P8 == other.P8 &&
               P9 == other.P9;
    }

    public void CopyTo(byte[] buffer, int offset)
    {
        buffer[offset + 0] = Mode;
        buffer[offset + 1] = P0;
        buffer[offset + 2] = P1;
        buffer[offset + 3] = P2;
        buffer[offset + 4] = P3;
        buffer[offset + 5] = P4;
        buffer[offset + 6] = P5;
        buffer[offset + 7] = P6;
        buffer[offset + 8] = P7;
        buffer[offset + 9] = P8;
        buffer[offset + 10] = P9;
    }
}

public class DualSenseHidTransport
{
    private const uint DIGCF_PRESENT = 0x02;
    private const uint DIGCF_DEVICEINTERFACE = 0x10;
    private const uint GENERIC_READ = 0x80000000;
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ = 0x01;
    private const uint FILE_SHARE_WRITE = 0x02;
    private const uint OPEN_EXISTING = 3;
    private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

    private const ushort SONY_VID = 0x054C;
    private const ushort DUALSENSE_PID = 0x0CE6;
    private const ushort DUALSENSE_EDGE_PID = 0x0DF2;

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDD_ATTRIBUTES
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDP_CAPS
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

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid hidGuid);

    [DllImport("hid.dll")]
    private static extern bool HidD_GetAttributes(IntPtr hidDeviceObject, ref HIDD_ATTRIBUTES attributes);

    [DllImport("hid.dll")]
    private static extern bool HidD_GetPreparsedData(IntPtr hidDeviceObject, out IntPtr preparsedData);

    [DllImport("hid.dll")]
    private static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS capabilities);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetFeature(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize, out uint requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(IntPtr file, byte[] buffer, uint numberOfBytesToRead, out uint numberOfBytesRead, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(IntPtr file, byte[] buffer, uint numberOfBytesToWrite, out uint numberOfBytesWritten, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CancelIoEx(IntPtr file, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint crc = i;
            for (int j = 0; j < 8; j++)
            {
                if ((crc & 1) != 0)
                {
                    crc = (crc >> 1) ^ 0xEDB88320u;
                }
                else
                {
                    crc >>= 1;
                }
            }
            table[i] = crc;
        }
        return table;
    }

    private static uint ComputeBtCrc32(byte[] buf, int lengthWithoutCrc)
    {
        uint crc = 0xFFFFFFFFu;
        crc = (crc >> 8) ^ CrcTable[(crc ^ 0xA2u) & 0xFFu];
        for (int i = 0; i < lengthWithoutCrc; i++)
        {
            crc = (crc >> 8) ^ CrcTable[(crc ^ buf[i]) & 0xFFu];
        }
        return ~crc;
    }

    private readonly object stateLock = new object();
    private readonly object writeLock = new object();

    private IntPtr readHandle = INVALID_HANDLE_VALUE;
    private IntPtr writeHandle = INVALID_HANDLE_VALUE;
    private ushort inReportLen;
    private ushort outReportLen;
    private byte btSeq;
    private Thread readThread;
    private volatile bool running;
    private volatile bool isConnected;
    private DualSenseRawState latestState;

    public bool IsConnected
    {
        get { return isConnected; }
    }

    public bool IsBluetooth { get; private set; }
    public string DevicePath { get; private set; }

    public bool TryConnect()
    {
        if (isConnected) return true;

        Guid hidGuid;
        HidD_GetHidGuid(out hidGuid);

        IntPtr devInfo = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (devInfo == INVALID_HANDLE_VALUE)
        {
            return false;
        }

        try
        {
            SP_DEVICE_INTERFACE_DATA ifData = new SP_DEVICE_INTERFACE_DATA();
            ifData.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));

            for (uint idx = 0; SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref hidGuid, idx, ref ifData); idx++)
            {
                uint reqSize = 0;
                SetupDiGetDeviceInterfaceDetail(devInfo, ref ifData, IntPtr.Zero, 0, out reqSize, IntPtr.Zero);
                if (reqSize == 0) continue;

                IntPtr detailBuf = Marshal.AllocHGlobal((int)reqSize);
                try
                {
                    Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(devInfo, ref ifData, detailBuf, reqSize, out reqSize, IntPtr.Zero))
                    {
                        continue;
                    }

                    string path = Marshal.PtrToStringUni(new IntPtr(detailBuf.ToInt64() + 4));
                    if (string.IsNullOrEmpty(path) || path.IndexOf("054c", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    IntPtr query = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (query == INVALID_HANDLE_VALUE) continue;

                    HIDD_ATTRIBUTES attr = new HIDD_ATTRIBUTES();
                    attr.Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
                    bool attrOk = HidD_GetAttributes(query, ref attr);

                    HIDP_CAPS caps = new HIDP_CAPS();
                    bool capsOk = false;
                    IntPtr preparsed;
                    if (HidD_GetPreparsedData(query, out preparsed))
                    {
                        capsOk = HidP_GetCaps(preparsed, out caps) != 0;
                        HidD_FreePreparsedData(preparsed);
                    }
                    CloseHandle(query);

                    if (!attrOk || !capsOk) continue;
                    if (attr.VendorID != SONY_VID) continue;
                    if (attr.ProductID != DUALSENSE_PID && attr.ProductID != DUALSENSE_EDGE_PID) continue;
                    if (caps.UsagePage != 0x0001 || caps.Usage != 0x0005) continue;

                    IntPtr rHandle = CreateFile(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    IntPtr wHandle = CreateFile(path, GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);

                    if (rHandle == INVALID_HANDLE_VALUE || wHandle == INVALID_HANDLE_VALUE)
                    {
                        if (rHandle != INVALID_HANDLE_VALUE) CloseHandle(rHandle);
                        if (wHandle != INVALID_HANDLE_VALUE) CloseHandle(wHandle);
                        continue;
                    }

                    readHandle = rHandle;
                    writeHandle = wHandle;
                    inReportLen = caps.InputReportByteLength;
                    outReportLen = caps.OutputReportByteLength;
                    IsBluetooth = (inReportLen == 78 || outReportLen == 78);
                    DevicePath = path;

                    if (IsBluetooth)
                    {
                        // Request feature report 0x05 to switch DualSense BT into full 0x31 report mode
                        byte[] feat = new byte[41];
                        feat[0] = 0x05;
                        HidD_GetFeature(readHandle, feat, feat.Length);
                    }

                    running = true;
                    isConnected = true;
                    readThread = new Thread(ReadLoop);
                    readThread.IsBackground = true;
                    readThread.Name = "DualSenseHidReadThread";
                    readThread.Start();

                    Debug.Log("[DualSenseNative] Connected via " + (IsBluetooth ? "Bluetooth" : "USB") +
                        " (In=" + inReportLen + ", Out=" + outReportLen + ")");
                    return true;
                }
                finally
                {
                    Marshal.FreeHGlobal(detailBuf);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(devInfo);
        }

        return false;
    }

    private void ReadLoop()
    {
        int bufLen = Math.Max(64, (int)inReportLen);
        byte[] buf = new byte[bufLen];

        while (running)
        {
            uint bytesRead = 0;
            bool ok = ReadFile(readHandle, buf, (uint)buf.Length, out bytesRead, IntPtr.Zero);
            if (!ok || bytesRead == 0)
            {
                break;
            }

            DualSenseRawState parsed = new DualSenseRawState();
            if (!IsBluetooth)
            {
                if (buf[0] == 0x01 && bytesRead >= 11)
                {
                    parsed.LX = buf[1];
                    parsed.LY = buf[2];
                    parsed.RX = buf[3];
                    parsed.RY = buf[4];
                    parsed.L2 = buf[5];
                    parsed.R2 = buf[6];
                    parsed.B0 = buf[8];
                    parsed.B1 = buf[9];
                    parsed.B2 = buf[10];
                    parsed.Valid = true;
                }
            }
            else
            {
                if (buf[0] == 0x31 && bytesRead >= 12)
                {
                    parsed.LX = buf[2];
                    parsed.LY = buf[3];
                    parsed.RX = buf[4];
                    parsed.RY = buf[5];
                    parsed.L2 = buf[6];
                    parsed.R2 = buf[7];
                    parsed.B0 = buf[9];
                    parsed.B1 = buf[10];
                    parsed.B2 = buf[11];
                    parsed.Valid = true;
                }
                else if (buf[0] == 0x01 && bytesRead >= 10)
                {
                    parsed.LX = buf[1];
                    parsed.LY = buf[2];
                    parsed.RX = buf[3];
                    parsed.RY = buf[4];
                    parsed.B0 = buf[5];
                    parsed.B1 = buf[6];
                    parsed.B2 = buf[7];
                    parsed.L2 = buf[8];
                    parsed.R2 = buf[9];
                    parsed.Valid = true;
                }
            }

            if (parsed.Valid)
            {
                lock (stateLock)
                {
                    latestState = parsed;
                }
            }
        }

        isConnected = false;
    }

    public DualSenseRawState GetLatestState()
    {
        lock (stateLock)
        {
            return latestState;
        }
    }

    public bool SendOutput(byte motorRightSmall, byte motorLeftLarge, TriggerEffect leftTrigger, TriggerEffect rightTrigger, byte r, byte g, byte b)
    {
        if (!isConnected || writeHandle == INVALID_HANDLE_VALUE) return false;

        byte[] common = new byte[47];
        // valid_flag0: 0x01 compatible vibration | 0x02 haptics select | 0x04 right trigger | 0x08 left trigger
        common[0] = 0x0F;
        // valid_flag1: 0x04 lightbar control | 0x10 player indicator control
        common[1] = 0x14;
        common[2] = motorRightSmall;
        common[3] = motorLeftLarge;
        rightTrigger.CopyTo(common, 10);
        leftTrigger.CopyTo(common, 21);
        // Player 1 center LED
        common[43] = 0x04;
        // Lightbar RGB
        common[44] = r;
        common[45] = g;
        common[46] = b;

        byte[] outBuf;
        if (!IsBluetooth)
        {
            int len = Math.Max(48, (int)outReportLen);
            outBuf = new byte[len];
            outBuf[0] = 0x02;
            Buffer.BlockCopy(common, 0, outBuf, 1, common.Length);
        }
        else
        {
            outBuf = new byte[78];
            outBuf[0] = 0x31;
            outBuf[1] = (byte)((btSeq & 0x0F) << 4);
            btSeq = (byte)((btSeq + 1) & 0x0F);
            outBuf[2] = 0x10; // DS_OUTPUT_TAG
            Buffer.BlockCopy(common, 0, outBuf, 3, common.Length);

            uint crc = ComputeBtCrc32(outBuf, 74);
            outBuf[74] = (byte)(crc & 0xFF);
            outBuf[75] = (byte)((crc >> 8) & 0xFF);
            outBuf[76] = (byte)((crc >> 16) & 0xFF);
            outBuf[77] = (byte)((crc >> 24) & 0xFF);
        }

        lock (writeLock)
        {
            if (writeHandle == INVALID_HANDLE_VALUE) return false;
            uint written = 0;
            return WriteFile(writeHandle, outBuf, (uint)outBuf.Length, out written, IntPtr.Zero);
        }
    }

    public void Disconnect()
    {
        if (isConnected)
        {
            try
            {
                SendOutput(0, 0, TriggerEffect.Off(), TriggerEffect.Off(), 0, 0, 0);
            }
            catch
            {
            }
        }

        running = false;
        isConnected = false;

        if (readHandle != INVALID_HANDLE_VALUE)
        {
            CancelIoEx(readHandle, IntPtr.Zero);
            CloseHandle(readHandle);
            readHandle = INVALID_HANDLE_VALUE;
        }

        lock (writeLock)
        {
            if (writeHandle != INVALID_HANDLE_VALUE)
            {
                CloseHandle(writeHandle);
                writeHandle = INVALID_HANDLE_VALUE;
            }
        }

        if (readThread != null && readThread.IsAlive)
        {
            readThread.Join(150);
            readThread = null;
        }
    }
}

public class DualSenseInControlDevice : InputDevice
{
    private readonly DualSenseHidTransport transport;
    private readonly DualSenseManager manager;

    public DualSenseInControlDevice(DualSenseHidTransport transport, DualSenseManager manager)
        : base("DualSense Wireless Controller")
    {
        this.transport = transport;
        this.manager = manager;

        Meta = "Native DualSense HID";
        DeviceClass = InputDeviceClass.Controller;
        DeviceStyle = InputDeviceStyle.PlayStation5;

        AddControl(InputControlType.LeftStickLeft, "Left Stick Left", 0.15f, 0.95f);
        AddControl(InputControlType.LeftStickRight, "Left Stick Right", 0.15f, 0.95f);
        AddControl(InputControlType.LeftStickUp, "Left Stick Up", 0.15f, 0.95f);
        AddControl(InputControlType.LeftStickDown, "Left Stick Down", 0.15f, 0.95f);
        AddControl(InputControlType.LeftStickButton, "L3");

        AddControl(InputControlType.RightStickLeft, "Right Stick Left", 0.15f, 0.95f);
        AddControl(InputControlType.RightStickRight, "Right Stick Right", 0.15f, 0.95f);
        AddControl(InputControlType.RightStickUp, "Right Stick Up", 0.15f, 0.95f);
        AddControl(InputControlType.RightStickDown, "Right Stick Down", 0.15f, 0.95f);
        AddControl(InputControlType.RightStickButton, "R3");

        AddControl(InputControlType.DPadUp, "DPad Up");
        AddControl(InputControlType.DPadDown, "DPad Down");
        AddControl(InputControlType.DPadLeft, "DPad Left");
        AddControl(InputControlType.DPadRight, "DPad Right");

        AddControl(InputControlType.LeftTrigger, "L2", 0.08f, 0.95f);
        AddControl(InputControlType.RightTrigger, "R2", 0.08f, 0.95f);
        AddControl(InputControlType.LeftBumper, "L1");
        AddControl(InputControlType.RightBumper, "R1");

        AddControl(InputControlType.Action1, "Cross");
        AddControl(InputControlType.Action2, "Circle");
        AddControl(InputControlType.Action3, "Square");
        AddControl(InputControlType.Action4, "Triangle");

        AddControl(InputControlType.Options, "Options");
        AddControl(InputControlType.Start, "Start");
        AddControl(InputControlType.Share, "Share");
        AddControl(InputControlType.Create, "Create");
        AddControl(InputControlType.TouchPadButton, "Touchpad");
        AddControl(InputControlType.System, "PS Button");
    }

    public override void Update(ulong updateTick, float deltaTime)
    {
        if (transport == null || !transport.IsConnected) return;

        DualSenseRawState raw = transport.GetLatestState();
        if (!raw.Valid) return;

        float lx = (raw.LX - 128f) / 127.5f;
        float ly = -(raw.LY - 128f) / 127.5f;
        UpdateLeftStickWithValue(new Vector2(lx, ly), updateTick, deltaTime);

        float rx = (raw.RX - 128f) / 127.5f;
        float ry = -(raw.RY - 128f) / 127.5f;
        UpdateRightStickWithValue(new Vector2(rx, ry), updateTick, deltaTime);

        float l2 = raw.L2 / 255f;
        if ((raw.B1 & 0x04) != 0 && l2 < 0.5f) l2 = 1f;
        float r2 = raw.R2 / 255f;
        if ((raw.B1 & 0x08) != 0 && r2 < 0.5f) r2 = 1f;

        UpdateWithValue(InputControlType.LeftTrigger, l2, updateTick, deltaTime);
        UpdateWithValue(InputControlType.RightTrigger, r2, updateTick, deltaTime);

        int hat = raw.B0 & 0x0F;
        UpdateWithState(InputControlType.DPadUp, hat == 0 || hat == 1 || hat == 7, updateTick, deltaTime);
        UpdateWithState(InputControlType.DPadRight, hat == 1 || hat == 2 || hat == 3, updateTick, deltaTime);
        UpdateWithState(InputControlType.DPadDown, hat == 3 || hat == 4 || hat == 5, updateTick, deltaTime);
        UpdateWithState(InputControlType.DPadLeft, hat == 5 || hat == 6 || hat == 7, updateTick, deltaTime);

        UpdateWithState(InputControlType.Action3, (raw.B0 & 0x10) != 0, updateTick, deltaTime);
        UpdateWithState(InputControlType.Action1, (raw.B0 & 0x20) != 0, updateTick, deltaTime);
        UpdateWithState(InputControlType.Action2, (raw.B0 & 0x40) != 0, updateTick, deltaTime);
        UpdateWithState(InputControlType.Action4, (raw.B0 & 0x80) != 0, updateTick, deltaTime);

        UpdateWithState(InputControlType.LeftBumper, (raw.B1 & 0x01) != 0, updateTick, deltaTime);
        UpdateWithState(InputControlType.RightBumper, (raw.B1 & 0x02) != 0, updateTick, deltaTime);
        bool share = (raw.B1 & 0x10) != 0;
        bool options = (raw.B1 & 0x20) != 0;
        UpdateWithState(InputControlType.Share, share, updateTick, deltaTime);
        UpdateWithState(InputControlType.Create, share, updateTick, deltaTime);
        UpdateWithState(InputControlType.Options, options, updateTick, deltaTime);
        UpdateWithState(InputControlType.Start, options, updateTick, deltaTime);
        UpdateWithState(InputControlType.LeftStickButton, (raw.B1 & 0x40) != 0, updateTick, deltaTime);
        UpdateWithState(InputControlType.RightStickButton, (raw.B1 & 0x80) != 0, updateTick, deltaTime);

        UpdateWithState(InputControlType.System, (raw.B2 & 0x01) != 0, updateTick, deltaTime);
        UpdateWithState(InputControlType.TouchPadButton, (raw.B2 & 0x02) != 0, updateTick, deltaTime);

        Commit(updateTick, deltaTime);
    }

    public override void Vibrate(float leftMotor, float rightMotor)
    {
        if (manager == null) return;
        if (VibrationManager.IsMuted)
        {
            manager.SetTargetRumble(0f, 0f);
            return;
        }
        // PlatformVibrationHelper passes (Values.Small, Values.Large)
        manager.SetTargetRumble(Mathf.Clamp01(leftMotor), Mathf.Clamp01(rightMotor));
    }
}

public class DualSenseManager : MonoBehaviour
{
    private static DualSenseManager instance;

    private DualSenseHidTransport transport;
    private DualSenseInControlDevice device;
    private float nextReconnectTime;
    private float welcomePulseUntil;

    private float targetSmall;
    private float targetLarge;
    private byte lastSmall;
    private byte lastLarge;
    private byte lastR;
    private byte lastG;
    private byte lastB;
    private TriggerEffect lastL2;
    private TriggerEffect lastR2;
    private float nextOutputTime;
    private bool firstOutputPending;

    private System.Reflection.FieldInfo fiShadowDashTimer;
    private System.Reflection.MethodInfo miCanDash;

    public static void EnsureInstalled()
    {
        if (instance != null) return;
        GameObject existing = GameObject.Find("DualSenseNativeManager");
        if (existing != null)
        {
            instance = existing.GetComponent<DualSenseManager>();
            if (instance != null) return;
        }

        GameObject go = new GameObject("DualSenseNativeManager");
        UnityEngine.Object.DontDestroyOnLoad(go);
        instance = go.AddComponent<DualSenseManager>();
    }

    public void SetTargetRumble(float small, float large)
    {
        targetSmall = small;
        targetLarge = large;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        transport = new DualSenseHidTransport();

        System.Type hcType = typeof(HeroController);
        fiShadowDashTimer = hcType.GetField("shadowDashTimer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        miCanDash = hcType.GetMethod("CanDash", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        InputManager.OnDeviceAttached += OnOtherDeviceAttached;
    }

    private void OnOtherDeviceAttached(InputDevice attached)
    {
        if (attached == null || attached is DualSenseInControlDevice) return;
        if (transport != null && transport.IsConnected && IsDuplicateDualSense(attached))
        {
            InputManager.DetachDevice(attached);
            Debug.Log("[DualSenseNative] Suppressed duplicate controller: " + attached.Name + " (" + attached.Meta + ")");
        }
    }

    private static bool IsDuplicateDualSense(InputDevice dev)
    {
        if (dev == null || dev is DualSenseInControlDevice) return false;
        string name = dev.Name ?? "";
        string meta = dev.Meta ?? "";
        if (name.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (meta.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (name.IndexOf("PlayStation 5", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (name.IndexOf("Wireless Controller", StringComparison.OrdinalIgnoreCase) >= 0 &&
            dev.DeviceStyle == InputDeviceStyle.PlayStation5) return true;
        return false;
    }

    private void SuppressExistingDuplicates()
    {
        List<InputDevice> toDetach = new List<InputDevice>();
        for (int i = 0; i < InputManager.Devices.Count; i++)
        {
            InputDevice d = InputManager.Devices[i];
            if (IsDuplicateDualSense(d))
            {
                toDetach.Add(d);
            }
        }
        for (int i = 0; i < toDetach.Count; i++)
        {
            InputManager.DetachDevice(toDetach[i]);
            Debug.Log("[DualSenseNative] Detached existing duplicate controller: " + toDetach[i].Name);
        }
    }

    private void Update()
    {
        if (!transport.IsConnected)
        {
            if (device != null)
            {
                InputManager.DetachDevice(device);
                device = null;
                Debug.Log("[DualSenseNative] Controller disconnected.");
            }

            if (Time.unscaledTime >= nextReconnectTime)
            {
                nextReconnectTime = Time.unscaledTime + 1.5f;
                if (transport.TryConnect())
                {
                    SuppressExistingDuplicates();
                    device = new DualSenseInControlDevice(transport, this);
                    InputManager.AttachDevice(device);
                    welcomePulseUntil = Time.unscaledTime + 0.12f;
                    firstOutputPending = true;
                }
            }
            return;
        }

        TriggerEffect l2 = TriggerEffect.Off();
        TriggerEffect r2 = TriggerEffect.Off();
        byte r = 180;
        byte g = 200;
        byte b = 225;

        GameManager gm = GameManager.instance;
        HeroController hc = HeroController.instance;
        PlayerData pd = PlayerData.instance;

        bool inGameplay = gm != null && gm.IsGameplayScene() && !gm.IsGamePaused() && hc != null && pd != null && hc.cState != null;

        if (inGameplay)
        {
            // Right Trigger (R2): Dash / Shade Cloak
            if (pd.hasDash)
            {
                bool canDash = true;
                if (miCanDash != null)
                {
                    try { canDash = (bool)miCanDash.Invoke(hc, null); } catch { }
                }

                float sdTimer = 0f;
                if (fiShadowDashTimer != null)
                {
                    try { sdTimer = (float)fiShadowDashTimer.GetValue(hc); } catch { }
                }

                bool shadeReady = pd.hasShadowDash && sdTimer <= 0f;
                if (!canDash || hc.cState.dashing)
                {
                    r2 = TriggerEffect.Off();
                }
                else if (shadeReady)
                {
                    r2 = TriggerEffect.Section(0x28, 0x70, 0xFF);
                }
                else
                {
                    r2 = TriggerEffect.Section(0x30, 0x78, 0xB8);
                }
            }
            else
            {
                r2 = TriggerEffect.Section(0x40, 0x80, 0x60);
            }

            // Left Trigger (L2): Super Dash / Crystal Heart
            if (pd.hasSuperDash)
            {
                if (hc.cState.superDashing)
                {
                    l2 = TriggerEffect.Vibration(0x18, 0x38, 0x20);
                }
                else if (hc.cState.focusing)
                {
                    l2 = TriggerEffect.Vibration(0x0E, 0x20, 0x28);
                }
                else
                {
                    l2 = TriggerEffect.Continuous(0x28, 0x88);
                }
            }
            else if (hc.cState.focusing)
            {
                l2 = TriggerEffect.Vibration(0x0E, 0x20, 0x28);
            }
            else
            {
                l2 = TriggerEffect.Continuous(0x45, 0x45);
            }

            // Dynamic Lightbar
            if (hc.cState.shadowDashing)
            {
                r = 120; g = 40; b = 220;
            }
            else if (hc.cState.superDashing)
            {
                r = 255; g = 80; b = 190;
            }
            else if (pd.health <= 1)
            {
                r = 230; g = 25; b = 25;
            }
            else
            {
                float soul = Mathf.Clamp01(pd.MPCharge / 99f);
                r = (byte)(90 + (int)(130 * soul));
                g = (byte)(120 + (int)(120 * soul));
                b = (byte)(160 + (int)(95 * soul));
            }
        }

        byte smallByte;
        byte largeByte;
        if (Time.unscaledTime < welcomePulseUntil)
        {
            smallByte = 64;
            largeByte = 38;
        }
        else if (VibrationManager.IsMuted)
        {
            smallByte = 0;
            largeByte = 0;
        }
        else
        {
            smallByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(targetSmall) * 255f);
            largeByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(targetLarge) * 255f);
        }

        bool stateChanged = firstOutputPending ||
                            smallByte != lastSmall ||
                            largeByte != lastLarge ||
                            r != lastR || g != lastG || b != lastB ||
                            !l2.EqualsEffect(lastL2) ||
                            !r2.EqualsEffect(lastR2);

        bool vibrating = (smallByte > 0 || largeByte > 0);
        if (stateChanged || (vibrating && Time.unscaledTime >= nextOutputTime))
        {
            transport.SendOutput(smallByte, largeByte, l2, r2, r, g, b);
            lastSmall = smallByte;
            lastLarge = largeByte;
            lastR = r;
            lastG = g;
            lastB = b;
            lastL2 = l2;
            lastR2 = r2;
            firstOutputPending = false;
            nextOutputTime = Time.unscaledTime + 0.033f;
        }
    }

    private void OnApplicationQuit()
    {
        Cleanup();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            Cleanup();
            instance = null;
        }
    }

    private void Cleanup()
    {
        InputManager.OnDeviceAttached -= OnOtherDeviceAttached;
        if (device != null)
        {
            InputManager.DetachDevice(device);
            device = null;
        }
        if (transport != null)
        {
            transport.Disconnect();
        }
    }
}

public static class DualSenseMod
{
    public static void Init()
    {
        try
        {
            DualSenseManager.EnsureInstalled();
            Debug.Log("[DualSenseNative] Initialized.");
        }
        catch (Exception ex)
        {
            Debug.LogError("[DualSenseNative] Init failed: " + ex);
        }
    }
}
