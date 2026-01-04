using Microsoft.EntityFrameworkCore;
using OkeyPrime.Api.Domain;

namespace OkeyPrime.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Player> Players => Set<Player>();
    public DbSet<LoginEvent> LoginEvents => Set<LoginEvent>();

    // ✅ Rooms
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomPlayer> RoomPlayers => Set<RoomPlayer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---------- Players ----------
        var p = modelBuilder.Entity<Player>();
        p.HasKey(x => x.Id);
        p.Property(x => x.DeviceId).IsRequired().HasMaxLength(128);
        p.HasIndex(x => x.DeviceId).IsUnique();
        p.Property(x => x.Nickname).IsRequired().HasMaxLength(32);

        // ---------- LoginEvents ----------
        var le = modelBuilder.Entity<LoginEvent>();
        le.HasKey(x => x.Id);
        le.Property(x => x.DeviceId).IsRequired().HasMaxLength(128);
        le.Property(x => x.Nickname).HasMaxLength(32);
        le.Property(x => x.Ip).HasMaxLength(64);
        le.Property(x => x.UserAgent).HasMaxLength(256);
        le.Property(x => x.Error).HasMaxLength(512);

        le.HasIndex(x => x.DeviceId);
        le.HasIndex(x => x.PlayerId);
        le.HasIndex(x => x.CreatedUtc);
        le.HasIndex(x => x.Success);

        // ---------- Rooms ----------
        var r = modelBuilder.Entity<Room>();
        r.HasKey(x => x.Id);
        r.Property(x => x.GameKey).IsRequired().HasMaxLength(32);
        r.Property(x => x.Name).IsRequired().HasMaxLength(64);
        r.Property(x => x.IsSystem).IsRequired();
        r.Property(x => x.MaxPlayers).IsRequired();
        r.Property(x => x.CurrentPlayers).IsRequired();
        r.Property(x => x.CreatedUtc).IsRequired();

        // aynı oyunda sistem odaları için hızlı filtre
        r.HasIndex(x => new { x.GameKey, x.IsSystem });

        // ---------- RoomPlayers ----------
        var rp = modelBuilder.Entity<RoomPlayer>();
        rp.HasKey(x => x.Id);

        rp.Property(x => x.ConnectionId).IsRequired().HasMaxLength(128);
        rp.Property(x => x.JoinedUtc).IsRequired();

        // Room -> RoomPlayers ilişki
        rp.HasOne(x => x.Room)
          .WithMany()
          .HasForeignKey(x => x.RoomId)
          .OnDelete(DeleteBehavior.Cascade);

        // aynı oyuncu aynı odaya 2 kez yazılmasın
        rp.HasIndex(x => new { x.RoomId, x.PlayerId }).IsUnique();

        // disconnect için arama
        rp.HasIndex(x => x.ConnectionId);
        rp.HasIndex(x => x.RoomId);
        rp.HasIndex(x => x.PlayerId);
    }
}
