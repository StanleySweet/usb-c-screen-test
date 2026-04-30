using System.Text.Json;
using UsbScreenInspector.Models;

namespace UsbScreenInspector.Services;

internal static class SnapshotExportService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true
    };

    public static string ToJson(DisplaySnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, Options);

    public static string WriteToFile(DisplaySnapshot snapshot, string? path = null)
    {
        var outputPath = string.IsNullOrWhiteSpace(path)
            ? Path.Combine(Environment.CurrentDirectory, $"monitor-snapshot-{DateTime.Now:yyyyMMdd-HHmmss}.json")
            : Path.GetFullPath(path);

        File.WriteAllText(outputPath, ToJson(snapshot));
        return outputPath;
    }
}
