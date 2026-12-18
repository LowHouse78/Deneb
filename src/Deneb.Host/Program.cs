using Deneb.Host;
using Deneb.Host.Hubs;
using Deneb.Host.Plugins;
using Deneb.Plugins.Astro;
using Deneb.Plugins.Auto;
using Deneb.Plugins.Pv;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDashboardHost();

// Reihenfolge = Reihenfolge der Kacheln auf dem Startbildschirm.
builder.Services.AddAutoPlugin();
builder.Services.AddPvPlugin();
builder.Services.AddAstroPlugin();

var app = builder.Build();

// Angular-Build liegt in wwwroot (ng build → src/Deneb.Host/wwwroot).
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapPluginApi();
app.MapHub<DashboardHub>("/hubs/dashboard");
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
