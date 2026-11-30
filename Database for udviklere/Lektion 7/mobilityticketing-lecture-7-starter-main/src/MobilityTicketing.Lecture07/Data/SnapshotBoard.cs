using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;

public class SnapshotBoard
{
    public SnapshotBoard()
    {

    }
    public string Id { get; set; } = null!;
    public DateTime FromtUtc { get; set; }
    public DateTime ToUtc { get; set; }
    public string snapshotData { get; set; } = null!;
}