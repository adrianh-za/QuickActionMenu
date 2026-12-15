namespace QuickActionMenu.Core.Placement;

/// <summary>Which display the launcher opens on.</summary>
public enum MonitorPreference
{
    /// <summary>Always the main (primary) display.</summary>
    Primary,

    /// <summary>The display the launcher was on when it was last hidden; the main display when that one is gone.</summary>
    Last,
}

/// <summary>Where on its display the launcher opens.</summary>
public enum PositionPreference
{
    /// <summary>Centred in the display's work area.</summary>
    Center,

    /// <summary>The last position on the display, when it still fits; otherwise centred.</summary>
    Last,
}

/// <summary>A rectangle in virtual-screen physical pixels.</summary>
public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    /// <summary>Whether <paramref name="other"/> lies entirely inside this rectangle.</summary>
    public bool Contains(ScreenRect other) =>
        other.X >= X && other.Y >= Y && other.Right <= Right && other.Bottom <= Bottom;

    /// <summary>Whether the point lies inside this rectangle.</summary>
    public bool Contains(int x, int y) => x >= X && y >= Y && x < Right && y < Bottom;

    /// <summary>The area shared with <paramref name="other"/>; zero when they do not overlap.</summary>
    public long IntersectionArea(ScreenRect other)
    {
        long width = Math.Min(Right, other.Right) - Math.Max(X, other.X);
        long height = Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y);
        return width > 0 && height > 0 ? width * height : 0;
    }
}

/// <summary>A connected display.</summary>
/// <param name="Id">Stable device name, such as <c>\\.\DISPLAY2</c>.</param>
/// <param name="WorkArea">The display's work area (excluding the taskbar) in virtual-screen pixels.</param>
/// <param name="IsPrimary">Whether this is the main display.</param>
/// <param name="Scale">Pixels per device-independent pixel (DPI / 96).</param>
public sealed record DisplayInfo(string Id, ScreenRect WorkArea, bool IsPrimary, double Scale = 1);

/// <summary>Where the launcher was when last hidden: its display, offset from that display's work area and its size, in pixels.</summary>
public sealed record SavedPlacement(string DisplayId, int OffsetX, int OffsetY, int Width, int Height);

/// <summary>The placement settings.</summary>
public sealed record PlacementOptions(MonitorPreference Monitor = MonitorPreference.Primary, PositionPreference Position = PositionPreference.Center)
{
    public static PlacementOptions Default { get; } = new();
}

/// <summary>Chooses where the launcher opens (spec QAM-004) and records where it was.</summary>
public static class WindowPlacement
{
    /// <summary>
    /// Calculates the launcher's bounds. The last size is kept, limited to the display. A last position is used only when
    /// the launcher opens on the display it was last on and the whole window still fits there; otherwise the window is
    /// centred on the display it opens on.
    /// </summary>
    /// <param name="displays">Connected displays.</param>
    /// <param name="saved">Where the launcher was last; <see langword="null"/> on first run.</param>
    /// <param name="options">Monitor and position preferences.</param>
    /// <param name="defaultWidthDip">Width when no size has been saved, in device-independent pixels.</param>
    /// <param name="defaultHeightDip">Height when no size has been saved, in device-independent pixels.</param>
    /// <param name="minimumWidthDip">Smallest allowed width, in device-independent pixels.</param>
    /// <param name="minimumHeightDip">Smallest allowed height, in device-independent pixels.</param>
    public static ScreenRect Calculate(IReadOnlyList<DisplayInfo> displays, SavedPlacement? saved, PlacementOptions options,
        int defaultWidthDip, int defaultHeightDip, int minimumWidthDip, int minimumHeightDip)
    {
        ArgumentNullException.ThrowIfNull(displays);
        ArgumentNullException.ThrowIfNull(options);
        if (displays.Count == 0)
        {
            return new ScreenRect(0, 0, saved?.Width ?? defaultWidthDip, saved?.Height ?? defaultHeightDip);
        }

        var primary = displays.FirstOrDefault(static display => display.IsPrimary) ?? displays[0];
        var savedDisplay = saved is null
            ? null
            : displays.FirstOrDefault(display => string.Equals(display.Id, saved.DisplayId, StringComparison.OrdinalIgnoreCase));
        var target = options.Monitor == MonitorPreference.Last && savedDisplay is not null ? savedDisplay : primary;
        var area = target.WorkArea;
        var scale = ValidScale(target.Scale);

        // The saved size is in the pixels of the display it was saved on; on another display keep its size in
        // device-independent pixels, so it looks the same at a different scale.
        var sizeRatio = savedDisplay is not null && !ReferenceEquals(savedDisplay, target) ? scale / ValidScale(savedDisplay.Scale) : 1;
        var minimumWidth = Math.Min(Scale(minimumWidthDip, scale), area.Width);
        var minimumHeight = Math.Min(Scale(minimumHeightDip, scale), area.Height);
        var savedWidth = saved is null ? (int?)null : Scale(saved.Width, sizeRatio);
        var savedHeight = saved is null ? (int?)null : Scale(saved.Height, sizeRatio);
        var width = Math.Clamp(savedWidth ?? Scale(defaultWidthDip, scale), minimumWidth, Math.Max(minimumWidth, area.Width));
        var height = Math.Clamp(savedHeight ?? Scale(defaultHeightDip, scale), minimumHeight, Math.Max(minimumHeight, area.Height));
        var centred = new ScreenRect(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);

        // A last position belongs to its display: when the launcher opens on another one (main display chosen, or the
        // remembered display is gone), it is centred there instead.
        if (options.Position == PositionPreference.Center || saved is null || !ReferenceEquals(savedDisplay, target))
        {
            return centred;
        }

        var last = new ScreenRect(area.X + saved.OffsetX, area.Y + saved.OffsetY, width, height);
        return area.Contains(last) ? last : centred;
    }

    /// <summary>
    /// Records the window's display (the one holding its centre, else the one it overlaps most), its offset from that
    /// display's work area and its size. Returns <see langword="null"/> when there are no displays.
    /// </summary>
    public static SavedPlacement? Capture(IReadOnlyList<DisplayInfo> displays, ScreenRect window)
    {
        ArgumentNullException.ThrowIfNull(displays);
        if (displays.Count == 0)
        {
            return null;
        }

        var centreX = window.X + window.Width / 2;
        var centreY = window.Y + window.Height / 2;
        var display = displays.FirstOrDefault(candidate => candidate.WorkArea.Contains(centreX, centreY))
            ?? displays.MaxBy(candidate => candidate.WorkArea.IntersectionArea(window))!;
        return new SavedPlacement(display.Id, window.X - display.WorkArea.X, window.Y - display.WorkArea.Y, window.Width, window.Height);
    }

    private static int Scale(int dip, double scale) => (int)Math.Round(dip * scale);

    private static double ValidScale(double scale) => scale > 0 ? scale : 1;
}
