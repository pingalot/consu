namespace OkeyPrime.Api.Domain;

public class LoginEvent
{
    public long Id { get; set; }

    public bool Success { get; set; }

    public long? PlayerId { get; set; }

    public string DeviceId { get; set; } = default!;
    public string? Nickname { get; set; }

    public string? Ip { get; set; }
    public string? UserAgent { get; set; }

    // başarısızsa hata mesajı
    public string? Error { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
