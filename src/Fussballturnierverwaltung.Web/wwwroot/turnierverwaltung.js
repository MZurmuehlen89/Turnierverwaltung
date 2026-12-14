// Kleine Browser-Helfer der Web-Oberfläche (#794)
window.turnierverwaltung = {
    // Ein Jahr gültig, nur für diese Anwendung (Theme je Browser, K9)
    cookieSetzen: (name, wert) => {
        document.cookie = `${name}=${encodeURIComponent(wert)}; path=/; max-age=31536000; samesite=lax`;
    },
};
