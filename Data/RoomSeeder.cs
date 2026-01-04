using Microsoft.EntityFrameworkCore;
using OkeyPrime.Api.Domain;

namespace OkeyPrime.Api.Data;

public static class RoomSeeder
{
    public static async Task SeedSystemRooms(IServiceProvider sp)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        const string gameKey = "okey1";

        var sysRooms = await db.Rooms
            .Where(r => r.GameKey == gameKey && r.IsSystem)
            .OrderBy(r => r.Id)
            .ToListAsync();

        if (sysRooms.Count >= 3) return;

        // Eksikse tamamla
        for (int i = sysRooms.Count + 1; i <= 3; i++)
        {
            db.Rooms.Add(new Room
            {
                GameKey = gameKey,
                Name = $"Okey1 Masa {i}",
                IsSystem = true,
                MaxPlayers = 2,
                CurrentPlayers = 0
            });
        }

        await db.SaveChangesAsync();
    }
}
