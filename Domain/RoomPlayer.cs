namespace OkeyPrime.Api.Domain;

public class RoomPlayer
{
    public long Id { get; set; }

    public long RoomId { get; set; }
    public Room Room { get; set; } = null!;

    public long PlayerId { get; set; }

    // ✅ disconnect olduğunda kimin çıktığını bulmak için
    public string ConnectionId { get; set; } = "";

    public DateTime JoinedUtc { get; set; } = DateTime.UtcNow;
}
