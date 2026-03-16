namespace FileDownloadDemo;

/// <summary>
/// Represents the state of a single concurrent download slot.
/// Immutable record — new instances are created on state change,
/// so the Build() method always sees a consistent snapshot.
/// </summary>
public sealed record DownloadSlot(
    string FileName,
    long BytesDownloaded,
    long TotalBytes,
    DateTime StartedAt)
{
    public double Percentage => TotalBytes > 0
        ? Math.Clamp(BytesDownloaded * 100.0 / TotalBytes, 0, 100)
        : 0;

    public TimeSpan Elapsed => DateTime.UtcNow - StartedAt;

    public string FormattedSpeed
    {
        get
        {
            var seconds = Elapsed.TotalSeconds;
            if (seconds < 0.1) return "—";
            var bytesPerSec = BytesDownloaded / seconds;
            return bytesPerSec switch
            {
                >= 1_073_741_824 => $"{bytesPerSec / 1_073_741_824:F1} GB/s",
                >= 1_048_576     => $"{bytesPerSec / 1_048_576:F1} MB/s",
                >= 1_024         => $"{bytesPerSec / 1_024:F1} KB/s",
                _                => $"{bytesPerSec:F0} B/s",
            };
        }
    }

    public string FormattedSize
    {
        get
        {
            return TotalBytes switch
            {
                >= 1_073_741_824 => $"{BytesDownloaded / 1_073_741_824.0:F1}/{TotalBytes / 1_073_741_824.0:F1} GB",
                >= 1_048_576     => $"{BytesDownloaded / 1_048_576.0:F1}/{TotalBytes / 1_048_576.0:F1} MB",
                >= 1_024         => $"{BytesDownloaded / 1_024.0:F1}/{TotalBytes / 1_024.0:F1} KB",
                _                => $"{BytesDownloaded}/{TotalBytes} B",
            };
        }
    }
}
