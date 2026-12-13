using FileStoringService.Services;
using FileStoringService.Middleware;

using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddSingleton<IArtifactStorage, FileSystemArtifactStorage>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// настройка допустимого размера файлов
const long maxRequestSize = 51L * 1024 * 1024;
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxRequestSize;
});
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxRequestSize;
});

var app = builder.Build();

app.UseExceptionHandler();

app.MapControllers();

app.Run();