using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using OkeyPrime.Api.Data;
using OkeyPrime.Api.Domain;

namespace OkeyPrime.Api.Hubs;

public class GameHub : Hub
{
    private readonly AppDbContext _db;
    private readonly ILogger<GameHub> _logger;

    public GameHub(AppDbContext db, ILogger<GameHub> logger)
    {
        _db = db;
        _logger = logger;
    }

    // ---- Online (senin mevcut mantık) ----
    // playerId -> nickname
    private static readonly ConcurrentDictionary<long, string> Online = new();

    // connectionId -> playerId
    private static readonly ConcurrentDictionary<string, long> ConnToPlayer = new();

    // playerId -> connectionId
    private static readonly ConcurrentDictionary<long, string> PlayerToConn = new();

    // ---- Rooms DTO ----
    public record RoomDto(long id, string gameKey, string name, int maxPlayers, int currentPlayers, bool isSystem);

    // ---- helpers ----
    long GetPlayerId()
    {
        var qs = Context.GetHttpContext()?.Request.Query;
        long.TryParse(qs?["playerId"], out var playerId);
        return playerId;
    }

    string GetNicknameFallback()
    {
        var qs = Context.GetHttpContext()?.Request.Query;
        var nickname = (qs?["nickname"].ToString() ?? "").Trim();
        if (string.IsNullOrWhiteSpace(nickname))
            nickname = $"Guest{Random.Shared.Next(100000, 999999)}";
        return nickname;
    }

    static string LobbyGroup(string gameKey) => $"lobby:{gameKey}";

    static RoomDto ToDto(Room r) => new(r.Id, r.GameKey, r.Name, r.MaxPlayers, r.CurrentPlayers, r.IsSystem);

    // ---- connection lifecycle ----
    public override async Task OnConnectedAsync()
    {
        var playerId = GetPlayerId();
        if (playerId <= 0)
        {
            Context.Abort();
            return;
        }

        var nickname = GetNicknameFallback();

        // aynı playerId daha önce bağlıysa (reconnect / çift giriş)
        if (PlayerToConn.TryGetValue(playerId, out var oldConnId))
        {
            if (oldConnId != Context.ConnectionId)
                ConnToPlayer.TryRemove(oldConnId, out _);
        }

        ConnToPlayer[Context.ConnectionId] = playerId;
        PlayerToConn[playerId] = Context.ConnectionId;

        Online.TryAdd(playerId, nickname);

        await Clients.All.SendAsync("LobbyEvent", $"{Online[playerId]} bağlandı");
        await Clients.All.SendAsync("OnlineCount", Online.Count);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // ✅ önce online sayacı (senin mantık)
        if (ConnToPlayer.TryRemove(Context.ConnectionId, out var playerId))
        {
            if (PlayerToConn.TryGetValue(playerId, out var currentConnId) && currentConnId == Context.ConnectionId)
            {
                PlayerToConn.TryRemove(playerId, out _);

                if (Online.TryRemove(playerId, out var nick))
                {
                    await Clients.All.SendAsync("LobbyEvent", $"{nick} ayrıldı");
                    await Clients.All.SendAsync("OnlineCount", Online.Count);
                }
            }
        }

        // ✅ sonra room cleanup: bu connection hangi odalardaydı?
        try
        {
            var connId = Context.ConnectionId;

            var rows = await _db.RoomPlayers
                .Where(x => x.ConnectionId == connId)
                .ToListAsync();

            if (rows.Count > 0)
            {
                var affectedRoomIds = rows.Select(x => x.RoomId).Distinct().ToList();

                _db.RoomPlayers.RemoveRange(rows);
                await _db.SaveChangesAsync();

                // her room için count düş + user-room boşsa sil
                var affectedGameKeys = new HashSet<string>();

                foreach (var rid in affectedRoomIds)
                {
                    var removedCount = rows.Count(x => x.RoomId == rid);

                    var room = await _db.Rooms.FirstOrDefaultAsync(r => r.Id == rid);
                    if (room == null) continue;

                    affectedGameKeys.Add(room.GameKey);

                    room.CurrentPlayers = Math.Max(0, room.CurrentPlayers - removedCount);

                    if (!room.IsSystem && room.CurrentPlayers == 0)
                        _db.Rooms.Remove(room);
                }

                await _db.SaveChangesAsync();

                // etkilenen lobby’lere update bas
                foreach (var gk in affectedGameKeys)
                    await BroadcastRooms(gk);
            }
        }
        catch
        {
            // MVP: düşürme
        }

        await base.OnDisconnectedAsync(exception);
    }

    // ---- Lobby ----
    public async Task JoinLobby(string? gameKey = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(gameKey))
            {
                _logger.LogWarning("JoinLobby parametresiz çağrıldı. Varsayılan olarak 'okey1' kullanılıyor. Client'ı JoinLobby(string gameKey) kullanacak şekilde güncellemeyi düşünün.");
                gameKey = "okey1";
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, LobbyGroup(gameKey));
            var list = await GetRooms(gameKey);
            await Clients.Caller.SendAsync("RoomsSnapshot", list);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("LobbyEvent", $"❌ JoinLobby sunucu hatası: {ex.GetType().Name}: {ex.Message}");
            throw; 
        }
    }

    public async Task LeaveLobby(string gameKey)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, LobbyGroup(gameKey));
    }

    // ---- Rooms ----
    public async Task<List<RoomDto>> GetRooms(string gameKey)
    {
        var rooms = await _db.Rooms
            .AsNoTracking()
            .Where(r => r.GameKey == gameKey)
            .OrderByDescending(r => r.IsSystem)  // system önce
            .ThenBy(r => r.Name)
            .ToListAsync();

        if (rooms.Count == 0)
        {
            _logger.LogWarning("GetRooms: '{GameKey}' için oda bulunamadı. Client'ın doğru key kullandığından emin ol (örn: 'okey1').", gameKey);
        }

        return rooms.Select(ToDto).ToList();
    }

    public async Task<RoomDto?> JoinRoom(string gameKey, long roomId)
    {
        var playerId = GetPlayerId();
        if (playerId <= 0) return null;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var room = await _db.Rooms
            .Where(r => r.Id == roomId && r.GameKey == gameKey)
            .FirstOrDefaultAsync();

        if (room == null) return null;

        if (room.CurrentPlayers >= room.MaxPlayers)
        {
            await Clients.Caller.SendAsync("LobbyEvent", "❌ Oda dolu");
            return ToDto(room);
        }

        var exists = await _db.RoomPlayers.AnyAsync(x => x.RoomId == roomId && x.PlayerId == playerId);
        if (!exists)
        {
            _db.RoomPlayers.Add(new RoomPlayer
            {
                RoomId = roomId,
                PlayerId = playerId,
                ConnectionId = Context.ConnectionId
            });

            room.CurrentPlayers += 1;
            await _db.SaveChangesAsync();
        }

        await tx.CommitAsync();

        await BroadcastRooms(gameKey);
        return ToDto(room);
    }

    public async Task<RoomDto> CreateRoom(string gameKey, string roomName)
    {
        var name = string.IsNullOrWhiteSpace(roomName) ? $"{gameKey} Masa" : roomName.Trim();

        var room = new Room
        {
            GameKey = gameKey,
            Name = name,
            IsSystem = false,      // ✅ user-room (boş kalınca sil)
            MaxPlayers = 2,
            CurrentPlayers = 0,
            CreatedUtc = DateTime.UtcNow
        };

        _db.Rooms.Add(room);
        await _db.SaveChangesAsync();

        // host auto-join
        await JoinRoom(gameKey, room.Id);

        await BroadcastRooms(gameKey);
        return ToDto(room);
    }

    public async Task LeaveRoom(string gameKey, long roomId)
    {
        var playerId = GetPlayerId();
        if (playerId <= 0) return;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var rp = await _db.RoomPlayers.FirstOrDefaultAsync(x => x.RoomId == roomId && x.PlayerId == playerId);
        if (rp == null) return;

        _db.RoomPlayers.Remove(rp);

        var room = await _db.Rooms.FirstOrDefaultAsync(r => r.Id == roomId && r.GameKey == gameKey);
        if (room != null)
        {
            room.CurrentPlayers = Math.Max(0, room.CurrentPlayers - 1);

            // ✅ user-room boşsa sil
            if (!room.IsSystem && room.CurrentPlayers == 0)
                _db.Rooms.Remove(room);

            await _db.SaveChangesAsync();
        }

        await tx.CommitAsync();

        await BroadcastRooms(gameKey);
    }

    // ---- broadcast ----
    async Task BroadcastRooms(string gameKey)
    {
        var list = await GetRooms(gameKey);
        await Clients.Group(LobbyGroup(gameKey)).SendAsync("RoomsUpdated", list);
    }
}
