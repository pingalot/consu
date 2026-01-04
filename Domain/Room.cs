namespace OkeyPrime.Api.Domain;

public class Room
{
    public long Id { get; set; }

    public string GameKey { get; set; } = "okey1";
    public string Name { get; set; } = "";

    public bool IsSystem { get; set; }          // ✅ kalıcı 3 oda
    public int MaxPlayers { get; set; } = 2;

    // hızlı listelemek için
    public int CurrentPlayers { get; set; } = 0;

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
