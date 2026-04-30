using Microsoft.Win32;

namespace UsbScreenInspector.Services;

internal static class EdidParser
{
    public static IReadOnlyList<string> ReadDetails(string monitorDeviceId)
    {
        if (string.IsNullOrWhiteSpace(monitorDeviceId))
        {
            return [];
        }

        var registryPath = $@"SYSTEM\CurrentControlSet\Enum\{monitorDeviceId}\Device Parameters";
        using var key = Registry.LocalMachine.OpenSubKey(registryPath);
        if (key?.GetValue("EDID") is not byte[] edid || edid.Length < 128)
        {
            return [];
        }

        var details = new List<string>
        {
            $"EDID bytes: {edid.Length}",
            $"EDID manufacturer: {DecodeManufacturer(edid)}",
            $"EDID product code: 0x{BitConverter.ToUInt16(edid, 10):X4}",
            $"EDID serial: 0x{BitConverter.ToUInt32(edid, 12):X8}",
            $"EDID manufacture week/year: {edid[16]}/{1990 + edid[17]}",
            $"EDID physical size: {edid[21]}cm x {edid[22]}cm"
        };

        var monitorName = TryReadDescriptor(edid, 0xFC);
        if (!string.IsNullOrWhiteSpace(monitorName))
        {
            details.Add($"EDID monitor name: {monitorName}");
        }

        var serialText = TryReadDescriptor(edid, 0xFF);
        if (!string.IsNullOrWhiteSpace(serialText))
        {
            details.Add($"EDID serial text: {serialText}");
        }

        details.Add($"EDID header: {BitConverter.ToString(edid, 0, 8)}");
        return details;
    }

    private static string DecodeManufacturer(byte[] edid)
    {
        var value = (edid[8] << 8) | edid[9];
        Span<char> letters = stackalloc char[3];
        letters[0] = (char)('A' + ((value >> 10) & 0x1F) - 1);
        letters[1] = (char)('A' + ((value >> 5) & 0x1F) - 1);
        letters[2] = (char)('A' + (value & 0x1F) - 1);
        return new string(letters);
    }

    private static string? TryReadDescriptor(byte[] edid, byte descriptorType)
    {
        for (var offset = 54; offset <= 108; offset += 18)
        {
            if (edid[offset] == 0x00 && edid[offset + 1] == 0x00 && edid[offset + 3] == descriptorType)
            {
                return System.Text.Encoding.ASCII.GetString(edid, offset + 5, 13).Trim('\0', '\n', '\r', ' ');
            }
        }

        return null;
    }
}
