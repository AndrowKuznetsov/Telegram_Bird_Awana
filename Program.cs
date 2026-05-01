using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var databaseDirectory = "/data";
Directory.CreateDirectory(databaseDirectory);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowGame", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:8000",
                "https://awana-bird.vercel.app"
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlite($"Data Source={databaseDirectory}/awana-bird.db");
});

var app = builder.Build();

app.UseCors("AllowGame");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

app.MapGet("/", () => Results.Ok("Awana Bird API is running"));

app.MapGet("/api/deaths", async (AppDbContext db) =>
{
    return await db.Deaths
        .OrderByDescending(x => x.Score)
        .ToListAsync();
});

app.MapPost("/api/deaths/record", async (DeathDto dto, AppDbContext db) =>
{
    var existing = await db.Deaths
        .FirstOrDefaultAsync(x => x.PlayerId == dto.PlayerId);

    if (existing == null)
    {
        db.Deaths.Add(new DeathRecord
        {
            PlayerId = dto.PlayerId,
            Name = dto.Name,
            Username = dto.Username,
            AvatarUrl = dto.AvatarUrl,
            Score = dto.Score,
            Y = dto.Y,
            Distance = dto.Distance,
            CreatedAt = DateTime.UtcNow
        });
    }
    else if (dto.Score > existing.Score)
    {
        existing.Name = dto.Name;
        existing.Username = dto.Username;
        existing.AvatarUrl = dto.AvatarUrl;
        existing.Score = dto.Score;
        existing.Y = dto.Y;
        existing.Distance = dto.Distance;
        existing.CreatedAt = DateTime.UtcNow;
    }

    await db.SaveChangesAsync();

    return Results.Ok();
});

app.Run();

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<DeathRecord> Deaths => Set<DeathRecord>();
}

public class DeathRecord
{
    public int Id { get; set; }

    public string PlayerId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Username { get; set; }
    public string? AvatarUrl { get; set; }

    public int Score { get; set; }
    public double Y { get; set; }
    public double Distance { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class DeathDto
{
    public string PlayerId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Username { get; set; }
    public string? AvatarUrl { get; set; }

    public int Score { get; set; }
    public double Y { get; set; }
    public double Distance { get; set; }
}