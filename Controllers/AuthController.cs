using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OkeyPrime.Api.Data;
using OkeyPrime.Api.Domain;

namespace OkeyPrime.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    public AuthController(AppDbContext db) { _db = db; }

    public record GuestReq(string deviceId, string? nickname);

    // ✅ Guest login: create or login (deviceId ile)
    [HttpPost("guest")]
    public async Task<IActionResult> Guest([FromBody] GuestReq req)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers.UserAgent.ToString();

        try
        {
            if (req == null || string.IsNullOrWhiteSpace(req.deviceId))
            {
                await LogLoginSafe(success: false, playerId: null, deviceId: req?.deviceId ?? "",
                    nickname: null, ip: ip, ua: ua, error: "deviceId boş");
                return BadRequest("deviceId boş olamaz");
            }

            var deviceId = req.deviceId.Trim();
            var incomingNick = string.IsNullOrWhiteSpace(req.nickname) ? null : req.nickname.Trim();

            var p = await _db.Players.FirstOrDefaultAsync(x => x.DeviceId == deviceId);

            if (p == null)
            {
                var randomNick = $"Guest{Random.Shared.Next(100000, 999999)}";

                p = new Player
                {
                    DeviceId = deviceId,
                    Nickname = incomingNick ?? randomNick,
                    Coin = 15000,
                    Diamond = 50,
                    Ruby = 40,
                    CreatedUtc = DateTime.UtcNow,
                    LastLoginUtc = DateTime.UtcNow
                };

                _db.Players.Add(p);
                await _db.SaveChangesAsync();

                Console.WriteLine($"[GUEST CREATED] Nickname:{p.Nickname} Id:{p.Id} DeviceId:{p.DeviceId}");
            }
            else
            {
                // user varsa: nick dolu geldiyse güncelle
                if (incomingNick != null)
                    p.Nickname = incomingNick;

                // user varsa ama nick boşsa (eski bug) random düzelt
                if (string.IsNullOrWhiteSpace(p.Nickname))
                    p.Nickname = $"Guest{Random.Shared.Next(100000, 999999)}";

                p.LastLoginUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                Console.WriteLine($"[GUEST LOGIN] Nickname:{p.Nickname} Id:{p.Id} DeviceId:{p.DeviceId}");
            }

            await LogLoginSafe(success: true, playerId: p.Id, deviceId: p.DeviceId,
                nickname: p.Nickname, ip: ip, ua: ua, error: null);

            return Ok(p);
        }
        catch (Exception ex)
        {
            var dev = req?.deviceId ?? "";

            await LogLoginSafe(success: false, playerId: null, deviceId: dev,
                nickname: null, ip: ip, ua: ua, error: ex.GetType().Name + ": " + ex.Message);

            Console.WriteLine($"[GUEST LOGIN FAIL] DeviceId:{dev} Err:{ex.GetType().Name}: {ex.Message}");
            return StatusCode(500, "Sunucu hatası");
        }
    }

    // ✅ DEBUG: son login eventleri (genel)
    // Swagger: GET /api/auth/logins?take=50
    [HttpGet("logins")]
    public async Task<IActionResult> GetLogins([FromQuery] int take = 50)
    {
        take = Math.Clamp(take, 1, 200);

        var list = await _db.LoginEvents
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedUtc)
            .Take(take)
            .ToListAsync();

        return Ok(list);
    }

    // ✅ DEBUG: deviceId’e göre login eventleri
    // Swagger: GET /api/auth/logins/device/27caee...
    [HttpGet("logins/device/{deviceId}")]
    public async Task<IActionResult> GetLoginsByDevice([FromRoute] string deviceId, [FromQuery] int take = 50)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return BadRequest("deviceId boş olamaz");

        take = Math.Clamp(take, 1, 200);
        var dev = deviceId.Trim();

        var list = await _db.LoginEvents
            .AsNoTracking()
            .Where(x => x.DeviceId == dev)
            .OrderByDescending(x => x.CreatedUtc)
            .Take(take)
            .ToListAsync();

        return Ok(list);
    }

    // ✅ DEBUG: playerId’e göre login eventleri
    // Swagger: GET /api/auth/logins/player/2
    [HttpGet("logins/player/{playerId:long}")]
    public async Task<IActionResult> GetLoginsByPlayer([FromRoute] long playerId, [FromQuery] int take = 50)
    {
        take = Math.Clamp(take, 1, 200);

        var list = await _db.LoginEvents
            .AsNoTracking()
            .Where(x => x.PlayerId == playerId)
            .OrderByDescending(x => x.CreatedUtc)
            .Take(take)
            .ToListAsync();

        return Ok(list);
    }

    // ✅ logging asla sistemi düşürmesin
    private async Task LogLoginSafe(bool success, long? playerId, string deviceId, string? nickname, string? ip, string? ua, string? error)
    {
        try
        {
            var dev = string.IsNullOrWhiteSpace(deviceId) ? "unknown" : deviceId.Trim();

            _db.LoginEvents.Add(new LoginEvent
            {
                Success = success,
                PlayerId = playerId,
                DeviceId = dev,
                Nickname = nickname,
                Ip = ip,
                UserAgent = string.IsNullOrWhiteSpace(ua) ? null : (ua.Length > 256 ? ua[..256] : ua),
                Error = string.IsNullOrWhiteSpace(error) ? null : (error.Length > 512 ? error[..512] : error),
                CreatedUtc = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
        }
        catch (Exception logEx)
        {
            Console.WriteLine($"[LOGIN LOG FAILED] {logEx.GetType().Name}: {logEx.Message}");
        }
    }
    [HttpGet("online-count")]
public IActionResult OnlineCount()
{
    // şimdilik MVP: login eventlerden son 5dk içinde success olan device say
    // (gerçek online değil ama MVP için)
    return Ok(new { online = 1 });
}
}
