using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var databaseDirectory = "/data";
Directory.CreateDirectory(databaseDirectory);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowGame", policy =>
    {
        policy
            .AllowAnyOrigin()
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

app.MapGet("/api/debug/token", () =>
{
    var token = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN");

    return Results.Ok(new
    {
        configured = !string.IsNullOrWhiteSpace(token),
        length = token?.Length ?? 0
    });
});

app.MapGet("/api/avatar/{userId}", async (string userId) =>
{
    var token = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN");

    if (string.IsNullOrWhiteSpace(token))
    {
        return Results.Problem("Telegram bot token is not configured.");
    }

    using var http = new HttpClient();

    var photosUrl =
        $"https://api.telegram.org/bot{token}/getUserProfilePhotos?user_id={userId}&limit=1";

    var photosResponse =
        await http.GetFromJsonAsync<TelegramPhotosResponse>(photosUrl);

    if (photosResponse?.Result == null || photosResponse.Result.TotalCount == 0)
    {
        return Results.NotFound("No Telegram profile photos found.");
    }

    var photoSizes = photosResponse.Result.Photos[0];

    if (photoSizes.Count == 0)
    {
        return Results.NotFound("No Telegram profile photo sizes found.");
    }

    var largestPhoto = photoSizes[^1];
    var fileId = largestPhoto.FileId;

    var fileUrl =
        $"https://api.telegram.org/bot{token}/getFile?file_id={fileId}";

    var fileResponse =
        await http.GetFromJsonAsync<TelegramFileResponse>(fileUrl);

    if (fileResponse?.Result == null || string.IsNullOrWhiteSpace(fileResponse.Result.FilePath))
    {
        return Results.NotFound("Telegram file path not found.");
    }

    var avatarUrl =
        $"https://api.telegram.org/file/bot{token}/{fileResponse.Result.FilePath}";

    return Results.Ok(new { avatarUrl });
});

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
    else
    {
        existing.Name = dto.Name;
        existing.Username = dto.Username;

        if (!string.IsNullOrWhiteSpace(dto.AvatarUrl))
        {
            existing.AvatarUrl = dto.AvatarUrl;
        }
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

public record TelegramPhotosResponse(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("result")] TelegramPhotosResult? Result
);

public record TelegramPhotosResult(
    [property: JsonPropertyName("total_count")] int TotalCount,
    [property: JsonPropertyName("photos")] List<List<TelegramPhotoSize>> Photos
);

public record TelegramPhotoSize(
    [property: JsonPropertyName("file_id")] string FileId
);

public record TelegramFileResponse(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("result")] TelegramFileResult? Result
);

public record TelegramFileResult(
    [property: JsonPropertyName("file_path")] string FilePath
);