using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using UsbScreenInspector.Models;
using UsbScreenInspector.Native;

namespace UsbScreenInspector.Services;

internal sealed class MonitorInventoryService
{
    private static readonly VcpDefinition[] VcpDefinitions =
    [
        new(0x10, "Brightness", 5, true, value => value.ToString()),
        new(0x12, "Contrast", 5, true, value => value.ToString()),
        new(0x16, "Red Gain", 1, true, value => value.ToString()),
        new(0x18, "Green Gain", 1, true, value => value.ToString()),
        new(0x1A, "Blue Gain", 1, true, value => value.ToString()),
        new(0x52, "Active Control", 1, false, value => value.ToString()),
        new(0x60, "Input Source", 1, true, DescribeInputSource),
        new(0x62, "Audio Volume", 5, true, value => value.ToString()),
        new(0xD6, "Power Mode", 1, true, DescribePowerMode)
    ];

    public DisplaySnapshot Collect()
    {
        var handles = EnumerateMonitorHandles();
        var adapterEntries = EnumerateDisplayDevices();
        var monitors = new List<DisplayMonitor>();

        foreach (var handle in handles)
        {
            if (!adapterEntries.TryGetValue(handle.DeviceName, out var entry))
            {
                continue;
            }

            var controls = new List<MonitorControl>();
            var details = new List<string>
            {
                $"Display handle: 0x{handle.Handle.ToInt64():X}",
                $"Adapter device: {entry.Adapter.DeviceName}",
                $"Adapter description: {entry.Adapter.DeviceString}",
                $"Monitor device: {entry.Monitor.DeviceName}",
                $"Monitor description: {entry.Monitor.DeviceString}",
                $"Monitor device id: {ValueOrUnknown(entry.Monitor.DeviceId)}",
                $"Monitor registry key: {ValueOrUnknown(entry.Monitor.DeviceKey)}",
                $"Monitor bounds: {handle.Bounds}",
                $"Work area: {handle.WorkArea}",
            };

            foreach (var edidDetail in EdidParser.ReadDetails(entry.Monitor.DeviceId))
            {
                details.Add(edidDetail);
            }

            using var physicalMonitors = TryOpenPhysicalMonitors(handle.Handle, details);
            if (physicalMonitors is not null)
            {
                foreach (var physicalMonitor in physicalMonitors.Monitors)
                {
                    details.Add($"Physical monitor: {physicalMonitor.szPhysicalMonitorDescription}");
                    AppendCapabilities(physicalMonitor.hPhysicalMonitor, details);
                    AppendControls(physicalMonitor.hPhysicalMonitor, controls);
                }
            }

            monitors.Add(new DisplayMonitor
            {
                DisplayName = handle.DeviceName,
                AdapterName = entry.Adapter.DeviceName,
                AdapterDescription = ValueOrUnknown(entry.Adapter.DeviceString),
                MonitorName = ValueOrUnknown(entry.Monitor.DeviceString),
                MonitorDeviceId = ValueOrUnknown(entry.Monitor.DeviceId),
                MonitorKey = ValueOrUnknown(entry.Monitor.DeviceKey),
                Bounds = handle.Bounds,
                WorkArea = handle.WorkArea,
                Resolution = entry.Resolution,
                DisplayFlags = entry.DisplayFlags,
                AdapterFlags = DescribeDisplayFlags(entry.Adapter.StateFlags),
                MonitorFlags = DescribeDisplayFlags(entry.Monitor.StateFlags),
                Details = details,
                Controls = controls.OrderBy(x => x.Code).ToList(),
            });
        }

        return new DisplaySnapshot
        {
            CollectedAt = DateTime.Now,
            Monitors = monitors.OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    public bool TryAdjust(MonitorControl control, DisplayMonitor monitor, int direction)
    {
        using var physicalMonitors = TryOpenPhysicalMonitorsByDeviceName(monitor.DisplayName);
        if (physicalMonitors is null)
        {
            return false;
        }

        foreach (var physicalMonitor in physicalMonitors.Monitors)
        {
            var delta = (int)control.Step * direction;
            var nextValue = Clamp(control.Current, control.Minimum, control.Maximum, delta);

            var updated = control.Code switch
            {
                0x10 => NativeMethods.SetMonitorBrightness(physicalMonitor.hPhysicalMonitor, nextValue),
                0x12 => NativeMethods.SetMonitorContrast(physicalMonitor.hPhysicalMonitor, nextValue),
                _ => NativeMethods.SetVCPFeature(physicalMonitor.hPhysicalMonitor, control.Code, nextValue)
            };

            if (updated)
            {
                control.Current = nextValue;
                control.CurrentText = FormatControlValue(control.Code, nextValue);
                return true;
            }
        }

        return false;
    }

    public bool TrySet(MonitorControl control, DisplayMonitor monitor, uint value)
    {
        using var physicalMonitors = TryOpenPhysicalMonitorsByDeviceName(monitor.DisplayName);
        if (physicalMonitors is null)
        {
            return false;
        }

        var nextValue = Math.Min(control.Maximum, Math.Max(control.Minimum, value));

        foreach (var physicalMonitor in physicalMonitors.Monitors)
        {
            var updated = control.Code switch
            {
                0x10 => NativeMethods.SetMonitorBrightness(physicalMonitor.hPhysicalMonitor, nextValue),
                0x12 => NativeMethods.SetMonitorContrast(physicalMonitor.hPhysicalMonitor, nextValue),
                _ => NativeMethods.SetVCPFeature(physicalMonitor.hPhysicalMonitor, control.Code, nextValue)
            };

            if (updated)
            {
                control.Current = nextValue;
                control.CurrentText = FormatControlValue(control.Code, nextValue);
                return true;
            }
        }

        return false;
    }

    private static uint Clamp(uint current, uint minimum, uint maximum, int delta)
    {
        var next = (long)current + delta;
        if (next < minimum)
        {
            return minimum;
        }

        if (next > maximum)
        {
            return maximum;
        }

        return (uint)next;
    }

    private static Dictionary<string, DisplayDeviceEntry> EnumerateDisplayDevices()
    {
        var entries = new Dictionary<string, DisplayDeviceEntry>(StringComparer.OrdinalIgnoreCase);
        uint adapterIndex = 0;

        while (true)
        {
            var adapter = CreateDisplayDevice();
            if (!NativeMethods.EnumDisplayDevices(null, adapterIndex, ref adapter, 0))
            {
                break;
            }

            uint monitorIndex = 0;
            var foundChild = false;

            while (true)
            {
                var monitor = CreateDisplayDevice();
                if (!NativeMethods.EnumDisplayDevices(adapter.DeviceName, monitorIndex, ref monitor, 0))
                {
                    break;
                }

                foundChild = true;
                entries[adapter.DeviceName] = new DisplayDeviceEntry(adapter, monitor, GetResolution(adapter.DeviceName), GetDisplayFlags(adapter.DeviceName));
                monitorIndex++;
            }

            if (!foundChild)
            {
                var syntheticMonitor = CreateDisplayDevice();
                syntheticMonitor.DeviceName = adapter.DeviceName;
                syntheticMonitor.DeviceString = "No child monitor entry reported";
                entries[adapter.DeviceName] = new DisplayDeviceEntry(adapter, syntheticMonitor, GetResolution(adapter.DeviceName), GetDisplayFlags(adapter.DeviceName));
            }

            adapterIndex++;
        }

        return entries;
    }

    private static List<MonitorHandleEntry> EnumerateMonitorHandles()
    {
        var handles = new List<MonitorHandleEntry>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hMonitor, _, _, _) =>
        {
            var info = new NativeMethods.MonitorInfoEx
            {
                cbSize = Marshal.SizeOf<NativeMethods.MonitorInfoEx>(),
                szDevice = string.Empty
            };

            if (NativeMethods.GetMonitorInfo(hMonitor, ref info))
            {
                handles.Add(new MonitorHandleEntry(
                    hMonitor,
                    info.szDevice,
                    $"{info.rcMonitor.Right - info.rcMonitor.Left}x{info.rcMonitor.Bottom - info.rcMonitor.Top} @ {info.rcMonitor.Left},{info.rcMonitor.Top}",
                    $"{info.rcWork.Right - info.rcWork.Left}x{info.rcWork.Bottom - info.rcWork.Top} @ {info.rcWork.Left},{info.rcWork.Top}"));
            }

            return true;
        }, IntPtr.Zero);

        return handles;
    }

    private static string GetResolution(string deviceName)
    {
        var mode = new NativeMethods.DevMode
        {
            dmDeviceName = string.Empty,
            dmFormName = string.Empty,
            dmSize = (ushort)Marshal.SizeOf<NativeMethods.DevMode>()
        };

        return NativeMethods.EnumDisplaySettings(deviceName, NativeMethods.EnumCurrentSettings, ref mode)
            ? $"{mode.dmPelsWidth}x{mode.dmPelsHeight} @ {mode.dmDisplayFrequency}Hz"
            : "Unknown";
    }

    private static string GetDisplayFlags(string deviceName)
    {
        var mode = new NativeMethods.DevMode
        {
            dmDeviceName = string.Empty,
            dmFormName = string.Empty,
            dmSize = (ushort)Marshal.SizeOf<NativeMethods.DevMode>()
        };

        if (!NativeMethods.EnumDisplaySettings(deviceName, NativeMethods.EnumCurrentSettings, ref mode))
        {
            return "Unknown";
        }

        return mode.dmDisplayFlags == 0 ? "None" : $"0x{mode.dmDisplayFlags:X}";
    }

    private static PhysicalMonitorCollection? TryOpenPhysicalMonitors(IntPtr hMonitor, List<string>? details = null)
    {
        if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
        {
            details?.Add("Physical monitor API: unavailable");
            return null;
        }

        var monitors = new NativeMethods.PhysicalMonitor[count];
        if (!NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors))
        {
            details?.Add($"Physical monitor API failed: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");
            return null;
        }

        return new PhysicalMonitorCollection(monitors);
    }

    private static PhysicalMonitorCollection? TryOpenPhysicalMonitorsByDeviceName(string deviceName)
    {
        foreach (var handle in EnumerateMonitorHandles())
        {
            if (string.Equals(handle.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            {
                return TryOpenPhysicalMonitors(handle.Handle);
            }
        }

        return null;
    }

    private static void AppendCapabilities(IntPtr hPhysicalMonitor, List<string> details)
    {
        if (NativeMethods.GetMonitorCapabilities(hPhysicalMonitor, out var capabilities, out var colorTemperatures))
        {
            details.Add($"Monitor capabilities bitmask: 0x{capabilities:X}");
            details.Add($"Supported color temperatures bitmask: 0x{colorTemperatures:X}");
        }
        else
        {
            details.Add("Monitor capabilities bitmask: unavailable");
        }

        if (NativeMethods.GetCapabilitiesStringLength(hPhysicalMonitor, out var length) && length > 0)
        {
            var buffer = new StringBuilder((int)length);
            if (NativeMethods.CapabilitiesRequestAndCapabilitiesReply(hPhysicalMonitor, buffer, length))
            {
                details.Add($"DDC/CI capabilities: {buffer}");
                return;
            }
        }

        details.Add("DDC/CI capabilities string: unavailable");
    }

    private static void AppendControls(IntPtr hPhysicalMonitor, List<MonitorControl> controls)
    {
        foreach (var definition in VcpDefinitions)
        {
            if (!NativeMethods.GetVCPFeatureAndVCPFeatureReply(hPhysicalMonitor, definition.Code, out _, out var currentValue, out var maximumValue))
            {
                continue;
            }

            controls.Add(new MonitorControl
            {
                Code = definition.Code,
                Name = definition.Name,
                Minimum = 0,
                Current = currentValue,
                Maximum = maximumValue,
                Step = definition.Step,
                Writable = definition.Writable,
                CurrentText = definition.Formatter(currentValue)
            });
        }
    }

    private static NativeMethods.DisplayDevice CreateDisplayDevice() =>
        new()
        {
            cb = Marshal.SizeOf<NativeMethods.DisplayDevice>(),
            DeviceName = string.Empty,
            DeviceString = string.Empty,
            DeviceId = string.Empty,
            DeviceKey = string.Empty
        };

    private static string DescribeDisplayFlags(uint flags)
    {
        var values = new List<string>();

        if ((flags & NativeMethods.DisplayDeviceActive) != 0) values.Add("Active");
        if ((flags & NativeMethods.DisplayDevicePrimaryDevice) != 0) values.Add("Primary");
        if ((flags & NativeMethods.DisplayDeviceMirroringDriver) != 0) values.Add("Mirroring");
        if ((flags & NativeMethods.DisplayDeviceVgaCompatible) != 0) values.Add("VGA");
        if ((flags & NativeMethods.DisplayDeviceRemovable) != 0) values.Add("Removable");
        if ((flags & NativeMethods.DisplayDeviceModesPruned) != 0) values.Add("ModesPruned");
        if ((flags & NativeMethods.DisplayDeviceRemote) != 0) values.Add("Remote");
        if ((flags & NativeMethods.DisplayDeviceDisconnect) != 0) values.Add("Disconnected");

        return values.Count == 0 ? "None" : string.Join(", ", values);
    }

    private static string FormatControlValue(byte code, uint value) =>
        VcpDefinitions.FirstOrDefault(x => x.Code == code)?.Formatter(value) ?? value.ToString();

    private static string DescribeInputSource(uint value) => value switch
    {
        0x01 => "VGA-1",
        0x03 => "DVI-1",
        0x04 => "DVI-2",
        0x0F => "DisplayPort-1",
        0x10 => "DisplayPort-2",
        0x11 => "HDMI-1",
        0x12 => "HDMI-2",
        0x1B => "USB-C",
        _ => $"0x{value:X2}"
    };

    private static string DescribePowerMode(uint value) => value switch
    {
        0x01 => "On",
        0x04 => "Off",
        0x05 => "Write-only Off",
        _ => $"0x{value:X2}"
    };

    private static string ValueOrUnknown(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Unknown" : value.Trim();

    private sealed record DisplayDeviceEntry(
        NativeMethods.DisplayDevice Adapter,
        NativeMethods.DisplayDevice Monitor,
        string Resolution,
        string DisplayFlags);

    private sealed record MonitorHandleEntry(
        IntPtr Handle,
        string DeviceName,
        string Bounds,
        string WorkArea);

    private sealed record VcpDefinition(
        byte Code,
        string Name,
        uint Step,
        bool Writable,
        Func<uint, string> Formatter);

    private sealed class PhysicalMonitorCollection : IDisposable
    {
        public PhysicalMonitorCollection(NativeMethods.PhysicalMonitor[] monitors)
        {
            Monitors = monitors;
        }

        public NativeMethods.PhysicalMonitor[] Monitors { get; }

        public void Dispose()
        {
            NativeMethods.DestroyPhysicalMonitors((uint)Monitors.Length, Monitors);
        }
    }
}
