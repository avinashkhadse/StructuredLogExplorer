using StructuredLogExplorer.Core.Options;
using StructuredLogExplorer.Core.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.Configure<LogSearchOptions>(builder.Configuration.GetSection("LogSearchOptions"));
builder.Services.AddSingleton<ILogSearchService, LogSearchService>();

var app = builder.Build();

// Configure the HTTP request pipeline
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

app.Run();

// Make Program public for WebApplicationFactory in integration tests
public partial class Program { }
