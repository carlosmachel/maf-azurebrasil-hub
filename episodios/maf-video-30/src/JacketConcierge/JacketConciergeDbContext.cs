using Microsoft.EntityFrameworkCore;

namespace JacketConcierge;

public sealed class UserEntity
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class SessionEntity
{
    public string Id { get; set; } = "";
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ChatHistoryEntity
{
    public int Id { get; set; }
    public string SessionId { get; set; } = "";
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class JacketEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Color { get; set; } = "";
    public string Material { get; set; } = "";
    public string Style { get; set; } = "";
    public decimal PriceBrl { get; set; }
}

public sealed class JacketConciergeDbContext(DbContextOptions<JacketConciergeDbContext> options) : DbContext(options)
{
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<SessionEntity> Sessions => Set<SessionEntity>();
    public DbSet<ChatHistoryEntity> ChatHistory => Set<ChatHistoryEntity>();
    public DbSet<JacketEntity> Jackets => Set<JacketEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>()
            .HasIndex(u => u.Username)
            .IsUnique();

        modelBuilder.Entity<SessionEntity>()
            .HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(s => s.UserId);

        modelBuilder.Entity<ChatHistoryEntity>()
            .HasOne<SessionEntity>()
            .WithMany()
            .HasForeignKey(m => m.SessionId);

        modelBuilder.Entity<ChatHistoryEntity>()
            .HasIndex(m => new { m.SessionId, m.CreatedAt });

        modelBuilder.Entity<JacketEntity>()
            .Property(j => j.PriceBrl)
            .HasColumnType("decimal(10,2)");
    }
}

public static class JacketConciergeDbContextFactory
{
    public static DbContextOptions<JacketConciergeDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<JacketConciergeDbContext>()
            .UseSqlServer(connectionString)
            .Options;
}
