using Microsoft.EntityFrameworkCore;
using FileAnalysisService.Data;
using FileAnalysisService.Clients;
using FileAnalysisService.Analyzers;
using FileAnalysisService.Services;
using FileAnalysisService.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

builder.Services.AddDbContext<AnalysisDbContext>(options => options.UseNpgsql(
    builder.Configuration.GetConnectionString("AnalysisDatabase")));


builder.Services.AddHttpClient<IFileStoringClient, FileStoringClient>(
    client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["FileStoringService:BaseUrl"]!);

        client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue<int>(
            "FileStoringService:TimeoutSeconds"));
    });

builder.Services.AddScoped<IProjectAnalyzer, CSharpProjectAnalyzer>();
builder.Services.AddScoped<ISubmissionService, SubmissionService>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();

//инициализация бд
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider
        .GetRequiredService<AnalysisDbContext>();

    await context.Database.EnsureCreatedAsync();
}

app.MapControllers();
app.Run();