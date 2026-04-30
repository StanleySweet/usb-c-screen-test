using UsbScreenInspector.Services;
using UsbScreenInspector.Tui;

var inventoryService = new MonitorInventoryService();

if (args.Length > 0 && string.Equals(args[0], "--json", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine(SnapshotExportService.ToJson(inventoryService.Collect()));
    return;
}

if (args.Length > 1 && string.Equals(args[0], "--json-file", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine(SnapshotExportService.WriteToFile(inventoryService.Collect(), args[1]));
    return;
}

if (args.Length > 3 && string.Equals(args[0], "--set", StringComparison.OrdinalIgnoreCase))
{
    var snapshot = inventoryService.Collect();
    var monitor = FindMonitor(snapshot, args[1]);
    if (monitor is null)
    {
        Console.Error.WriteLine($"Monitor '{args[1]}' was not found.");
        Environment.ExitCode = 1;
        return;
    }

    var control = monitor.Controls.FirstOrDefault(x =>
        string.Equals(x.Name, args[2], StringComparison.OrdinalIgnoreCase));

    if (control is null)
    {
        Console.Error.WriteLine($"Control '{args[2]}' was not found on {monitor.DisplayName}.");
        Environment.ExitCode = 1;
        return;
    }

    if (!uint.TryParse(args[3], out var value))
    {
        Console.Error.WriteLine($"Value '{args[3]}' is not a valid unsigned integer.");
        Environment.ExitCode = 1;
        return;
    }

    if (!inventoryService.TrySet(control, monitor, value))
    {
        Console.Error.WriteLine($"Failed to set {control.Name} on {monitor.DisplayName}.");
        Environment.ExitCode = 1;
        return;
    }

    Console.WriteLine($"{monitor.DisplayName} {control.Name}={control.CurrentText} ({control.Current})");
    return;
}

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.CursorVisible = false;

try
{
    var app = new InspectorApp(inventoryService);
    app.Run();
}
finally
{
    Console.CursorVisible = true;
}

static UsbScreenInspector.Models.DisplayMonitor? FindMonitor(UsbScreenInspector.Models.DisplaySnapshot snapshot, string input)
{
    return snapshot.Monitors.FirstOrDefault(m =>
        string.Equals(m.DisplayName, input, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(m.DisplayName.Replace(@"\\.\", "", StringComparison.OrdinalIgnoreCase), input, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(m.DisplayName.Replace("DISPLAY", "", StringComparison.OrdinalIgnoreCase), input, StringComparison.OrdinalIgnoreCase));
}
