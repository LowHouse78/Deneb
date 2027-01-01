using Deneb.Host;
using Deneb.Host.Display;
using Deneb.Host.Hubs;
using Deneb.Host.Plugins;
using Deneb.Host.Power;
using Deneb.Host.Settings;
using Deneb.Plugins.Astro;
using Deneb.Plugins.Astro.StarMessenger;
using Deneb.Plugins.Auto;
using Deneb.Plugins.Calendar;
using Deneb.Plugins.Pv;

var builder = WebApplication.CreateBuilder(args);

// In den Einstellungen erfasste Zugangsdaten (verschlüsselt): letzte Konfigurationsquelle, überschreibt alle anderen.
builder.AddProtectedSettings();
builder.Services.AddDashboardHost();

// Reihenfolge = Reihenfolge der Kacheln auf dem Startbildschirm; was nicht mehr ins Raster passt, kommt auf die nächste Seite.
builder.Services.AddAutoPlugin();
builder.Services.AddPvPlugin();
builder.Services.AddCalendarPlugin();
builder.Services.AddAstroPlugin();

var app = builder.Build();
app.LoadProtectedSettings(); // vor allem anderen, damit Plugins schon beim Start die gespeicherten Werte sehen

// Angular-Build liegt in wwwroot (ng build → src/Deneb.Host/wwwroot).
app.UseDefaultFiles();
var staticFiles = new StaticFileOptions
{
    // index.html verweist auf die Dateien des aktuellen Builds: immer nachfragen, sonst zeigen Handys nach einem Update die alte Seite.
    OnPrepareResponse = context =>
    {
        if (context.File.Name == "index.html")
        {
            context.Context.Response.Headers.CacheControl = "no-cache";
        }
    },
};
app.UseStaticFiles(staticFiles);

app.MapPluginApi();
app.MapGeneralPreferenceApi();
app.MapDisplayApi(); // Abdunkeln bei Inaktivität, nur vom Kiosk am Gerät
app.MapSlideshowApi(); // Diashow statt Abdunkeln; Bilder nur für den Kiosk am Gerät
app.MapPowerApi(); // Herunterfahren, nur vom Kiosk am Gerät
app.MapStarMessengerApi(); // „Send Data to StarBoard“ des N.I.N.A.-Plugins
app.MapHub<DashboardHub>("/hubs/dashboard");
app.MapFallbackToFile("index.html", staticFiles);

app.Run();

public partial class Program;
