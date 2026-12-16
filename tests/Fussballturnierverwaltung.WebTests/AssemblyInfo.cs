using Fussballturnierverwaltung.WebTests;

// Ein Server und ein Browser für den ganzen Lauf (#796): Migration und Seed dauern rund 9 s
[assembly: AssemblyFixture(typeof(WebServer))]
[assembly: AssemblyFixture(typeof(ChromiumBrowser))]
