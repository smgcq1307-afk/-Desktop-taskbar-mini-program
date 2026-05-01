namespace DailyTaskBar;

internal sealed class SavedState
{
    public double Left { get; set; } = double.NaN;

    public double Top { get; set; } = double.NaN;

    public bool IsTopmost { get; set; }

    public bool IsPositionLocked { get; set; }

    public bool IsClickThrough { get; set; }

    public bool IsStartWithWindows { get; set; } = true;

    public List<TaskItem> Tasks { get; set; } = [];
}
