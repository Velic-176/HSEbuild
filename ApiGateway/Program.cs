using ApiGateway.Clients;
using ApiGateway.Services;
using ApiGateway.Middleware;

using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

// регистрация контроллеров
builder.Services.AddControllers();

// регистрация Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddHttpClient<
    IFileStoringClient, FileStoringClient>(client =>
        {
            client.BaseAddress = new Uri(builder.Configuration["FileStoringService:BaseUrl"]!);

            client.Timeout = TimeSpan.FromSeconds(
                builder.Configuration.GetValue<int>("FileStoringService:TimeoutSeconds"));
        });

builder.Services.AddHttpClient<
    IFileAnalysisClient, FileAnalysisClient>(client =>
        {
            client.BaseAddress = new Uri(builder.Configuration["FileAnalysisService:BaseUrl"]!);

            client.Timeout = TimeSpan.FromSeconds(
                builder.Configuration.GetValue<int>("FileAnalysisService:TimeoutSeconds"));
        });

builder.Services.AddScoped<ISubmissionService, SubmissionService>();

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

app.UseSwagger();

app.UseSwaggerUI(options =>
{
    options.RoutePrefix = string.Empty;
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "ВышBuild API v1");
});

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.MapGet("/", () => Results.Ok(new
{
    service = "ApiGateway",
    status = "Running"
}));

app.Run();