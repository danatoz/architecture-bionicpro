using System.Text.Json;
using BionicPro.Auth.Models;
using BionicPro.Auth.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<TokenStore>();
builder.Services.AddSingleton<ConsentStore>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddHttpClient<KeycloakService>();
builder.Services.AddHttpClient<YandexService>();

builder.Services.AddDbContext<AuthDbContext>(options =>
{
    var dbPath = Path.Combine(AppContext.BaseDirectory, "bionicpro-auth.db");
    options.UseSqlite($"Data Source={dbPath}");
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    db.Database.EnsureCreated();
}

app.UseCors();
app.MapControllers();

app.Run();
