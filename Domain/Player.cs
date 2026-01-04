namespace OkeyPrime.Api.Domain;

public class Player
{
    public long Id { get; set; }
    public string DeviceId { get; set; } = default!;
    public string Nickname { get; set; } = "Guest";
    public int Coin { get; set; }
    public int Diamond { get; set; }
    public int Ruby { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastLoginUtc { get; set; } = DateTime.UtcNow;
}
