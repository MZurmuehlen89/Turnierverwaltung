// Spike #789 (Wegwerf-Code): eigenständiger Server (Variante 2), Verbindung aus der Konfiguration.
var app = await Fussballturnierverwaltung.Web.WebServer.ErstellenAsync(new Microsoft.AspNetCore.Builder.WebApplicationOptions { Args = args });
app.Run();
