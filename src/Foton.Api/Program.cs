using Foton.Application.Quotes;
using Foton.Infrastructure;
using Foton.Infrastructure.Persistence;
using Foton.Infrastructure.Persistence.Snapshots;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("web", policy =>
    {
        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:4200"];

        if (allowedOrigins.Contains("*"))
        {
            policy.AllowAnyOrigin();
        }
        else
        {
            policy.WithOrigins(allowedOrigins);
        }

        policy
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddScoped<CreateQuoteUseCase>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks();

var app = builder.Build();

if (app.Configuration.GetValue("Database:EnsureCreatedOnStartup", false))
{
    var snapshotStore = app.Services.GetRequiredService<IDatabaseSnapshotStore>();
    await snapshotStore.DownloadAsync(CancellationToken.None);

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<FotonDbContext>();
    await dbContext.Database.EnsureCreatedAsync();
    // EnsureCreated does not upgrade existing SQLite databases.
    var connection = dbContext.Database.GetDbConnection();
    await connection.OpenAsync();
    try
    {
        using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA table_info(quotes)";
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var reader = await check.ExecuteReaderAsync())
            while (await reader.ReadAsync()) columns.Add(reader.GetString(1));
        foreach (var column in new[] { "PostalCode", "VehicleMake", "VehicleModel" })
        {
            if (columns.Contains(column)) continue;
            using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE quotes ADD COLUMN {column} TEXT NOT NULL DEFAULT ''";
            await alter.ExecuteNonQueryAsync();
        }
    }
    finally { await connection.CloseAsync(); }

    await snapshotStore.UploadAsync(CancellationToken.None);
}

app.UseCors("web");

app.MapHealthChecks("/health");

app.MapPost("/api/quotes", async (
    CreateQuoteRequest request,
    CreateQuoteUseCase useCase,
    CancellationToken cancellationToken) =>
{
    try
    {
        var response = await useCase.ExecuteAsync(request, cancellationToken);
        return Results.Created($"/api/quotes/{response.Id}", response);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.Run();
