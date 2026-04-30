using UsbScreenInspector.Models;
using UsbScreenInspector.Services;

namespace UsbScreenInspector.Tui;

internal sealed class InspectorApp
{
    private readonly MonitorInventoryService _inventoryService;
    private DisplaySnapshot _snapshot = new() { CollectedAt = DateTime.Now, Monitors = [] };
    private int _selectedMonitorIndex;
    private int _selectedControlIndex;
    private ViewMode _viewMode = ViewMode.Monitors;
    private string _status = "Loading monitor inventory...";

    public InspectorApp(MonitorInventoryService inventoryService)
    {
        _inventoryService = inventoryService;
        Refresh();
    }

    public void Run()
    {
        while (true)
        {
            Draw();
            var key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Q)
            {
                break;
            }

            if (key.Key == ConsoleKey.R)
            {
                Refresh();
                continue;
            }

            if (key.Key == ConsoleKey.E)
            {
                ExportSnapshot();
                continue;
            }

            switch (_viewMode)
            {
                case ViewMode.Monitors:
                    HandleMonitorListInput(key);
                    break;
                case ViewMode.Details:
                    HandleDetailInput(key);
                    break;
            }
        }
    }

    private void HandleMonitorListInput(ConsoleKeyInfo key)
    {
        if (_snapshot.Monitors.Count == 0)
        {
            return;
        }

        switch (key.Key)
        {
            case ConsoleKey.UpArrow:
                _selectedMonitorIndex = Math.Max(0, _selectedMonitorIndex - 1);
                break;
            case ConsoleKey.DownArrow:
                _selectedMonitorIndex = Math.Min(_snapshot.Monitors.Count - 1, _selectedMonitorIndex + 1);
                break;
            case ConsoleKey.Enter:
                _viewMode = ViewMode.Details;
                _selectedControlIndex = 0;
                break;
        }
    }

    private void HandleDetailInput(ConsoleKeyInfo key)
    {
        var monitor = _snapshot.Monitors[_selectedMonitorIndex];
        if (key.Key == ConsoleKey.Escape || key.Key == ConsoleKey.Backspace)
        {
            _viewMode = ViewMode.Monitors;
            return;
        }

        if (monitor.Controls.Count == 0)
        {
            return;
        }

        switch (key.Key)
        {
            case ConsoleKey.UpArrow:
                _selectedControlIndex = Math.Max(0, _selectedControlIndex - 1);
                break;
            case ConsoleKey.DownArrow:
                _selectedControlIndex = Math.Min(monitor.Controls.Count - 1, _selectedControlIndex + 1);
                break;
            case ConsoleKey.LeftArrow:
                AdjustSelectedControl(monitor, -1);
                break;
            case ConsoleKey.RightArrow:
                AdjustSelectedControl(monitor, 1);
                break;
        }
    }

    private void AdjustSelectedControl(DisplayMonitor monitor, int direction)
    {
        var control = monitor.Controls[_selectedControlIndex];
        if (!control.Writable)
        {
            _status = $"{control.Name} is read-only on this monitor.";
            return;
        }

        if (_inventoryService.TryAdjust(control, monitor, direction))
        {
            _status = $"{control.Name} set to {control.CurrentText} ({control.Current}).";
            return;
        }

        _status = $"Failed to set {control.Name}. The monitor may reject DDC/CI writes.";
    }

    private void Refresh()
    {
        _snapshot = _inventoryService.Collect();
        _selectedMonitorIndex = Math.Clamp(_selectedMonitorIndex, 0, Math.Max(0, _snapshot.Monitors.Count - 1));
        _selectedControlIndex = 0;
        _status = _snapshot.Monitors.Count == 0
            ? "No physical monitors were discovered. USB adapters may hide DDC/CI support."
            : $"Found {_snapshot.Monitors.Count} monitor(s). Press Enter to inspect one.";
    }

    private void ExportSnapshot()
    {
        try
        {
            var path = SnapshotExportService.WriteToFile(_snapshot);
            _status = $"Snapshot exported to {path}";
        }
        catch (Exception ex)
        {
            _status = $"Export failed: {ex.Message}";
        }
    }

    private void Draw()
    {
        Console.Clear();
        WriteLine("USB Screen Inspector");
        WriteLine($"Collected: {_snapshot.CollectedAt:yyyy-MM-dd HH:mm:ss}");
        WriteLine("Keys: Up/Down navigate | Enter inspect | Left/Right adjust | R refresh | E export | Esc back | Q quit");
        WriteLine(string.Empty);

        if (_viewMode == ViewMode.Monitors)
        {
            DrawMonitorList();
        }
        else
        {
            DrawMonitorDetails();
        }

        WriteLine(string.Empty);
        WriteLine($"Status: {_status}");
    }

    private void DrawMonitorList()
    {
        if (_snapshot.Monitors.Count == 0)
        {
            WriteLine("No monitors found.");
            return;
        }

        for (var i = 0; i < _snapshot.Monitors.Count; i++)
        {
            var monitor = _snapshot.Monitors[i];
            var prefix = i == _selectedMonitorIndex ? "> " : "  ";
            WriteLine($"{prefix}{monitor.DisplayName} | {monitor.MonitorName} | {monitor.Resolution} | {monitor.Controls.Count} control(s)");
        }
    }

    private void DrawMonitorDetails()
    {
        var monitor = _snapshot.Monitors[_selectedMonitorIndex];

        WriteLine($"Monitor: {monitor.MonitorName}");
        WriteLine($"Display: {monitor.DisplayName}");
        WriteLine($"Resolution: {monitor.Resolution}");
        WriteLine($"Bounds: {monitor.Bounds}");
        WriteLine($"Adapter: {monitor.AdapterDescription}");
        WriteLine($"Device ID: {monitor.MonitorDeviceId}");
        WriteLine($"Adapter flags: {monitor.AdapterFlags}");
        WriteLine($"Monitor flags: {monitor.MonitorFlags}");
        WriteLine($"Display flags: {monitor.DisplayFlags}");
        WriteLine(string.Empty);
        WriteLine("Controls:");

        if (monitor.Controls.Count == 0)
        {
            WriteLine("  No VCP controls exposed.");
        }
        else
        {
            for (var i = 0; i < monitor.Controls.Count; i++)
            {
                var control = monitor.Controls[i];
                var prefix = i == _selectedControlIndex ? "> " : "  ";
                var writeState = control.Writable ? "rw" : "ro";
                WriteLine($"{prefix}{control.Name} [{control.Code:X2}] {control.CurrentText} ({control.Current}/{control.Maximum}, {writeState})");
            }
        }

        WriteLine(string.Empty);
        WriteLine("Details:");
        foreach (var detail in monitor.Details.Take(Math.Max(8, Console.WindowHeight - 18)))
        {
            WriteLine($"- {detail}");
        }
    }

    private static void WriteLine(string value)
    {
        var width = Math.Max(20, Console.WindowWidth - 1);
        if (value.Length <= width)
        {
            Console.WriteLine(value);
            return;
        }

        var remaining = value;
        while (remaining.Length > width)
        {
            Console.WriteLine(remaining[..width]);
            remaining = remaining[width..];
        }

        Console.WriteLine(remaining);
    }

    private enum ViewMode
    {
        Monitors,
        Details
    }
}
