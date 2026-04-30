namespace UsbScreenInspector.Models;

internal sealed class DisplaySnapshot
{
    public required DateTime CollectedAt { get; init; }
    public required IReadOnlyList<DisplayMonitor> Monitors { get; init; }
}

internal sealed class DisplayMonitor
{
    public required string DisplayName { get; init; }
    public required string AdapterName { get; init; }
    public required string AdapterDescription { get; init; }
    public required string MonitorName { get; init; }
    public required string MonitorDeviceId { get; init; }
    public required string MonitorKey { get; init; }
    public required string Bounds { get; init; }
    public required string WorkArea { get; init; }
    public required string Resolution { get; init; }
    public required string DisplayFlags { get; init; }
    public required string AdapterFlags { get; init; }
    public required string MonitorFlags { get; init; }
    public required IReadOnlyList<string> Details { get; init; }
    public required IReadOnlyList<MonitorControl> Controls { get; init; }
}

internal sealed class MonitorControl
{
    public required byte Code { get; init; }
    public required string Name { get; init; }
    public required uint Minimum { get; init; }
    public required uint Current { get; set; }
    public required uint Maximum { get; init; }
    public required uint Step { get; init; }
    public required bool Writable { get; init; }
    public required string CurrentText { get; set; }
}
