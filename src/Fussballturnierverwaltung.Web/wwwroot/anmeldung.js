// QR-Code und Einmal-Link (#658): Der Code steht hinter # und wurde deshalb nicht an den Server gesendet.
(() => {
    const formular = document.getElementById("code-formular");
    const rueckfrage = document.getElementById("code-rueckfrage");
    const senden = () => {
        if (rueckfrage) rueckfrage.hidden = true;
        document.getElementById("code-laeuft").hidden = false;
        formular.submit();
    };
    document.getElementById("code-bestaetigen")?.addEventListener("click", senden);
    const absenden = () => {
        const code = location.hash.slice(1);
        // Aus Adresszeile und Verlauf entfernen, bevor irgendetwas anderes geschieht
        history.replaceState(null, "", location.pathname);
        document.getElementById("code-fehlt").hidden = code !== "";
        if (code === "") return;
        formular.elements.code.value = code;
        // Jemand ist schon angemeldet (#864): Der Code wartet, bis der Wechsel bestätigt ist
        if (rueckfrage) rueckfrage.hidden = false;
        else senden();
    };
    // Derselbe Tab bekommt einen neuen Code: Der Browser lädt dafür nicht neu
    window.addEventListener("hashchange", () => { if (location.hash.length > 1) absenden(); });
    absenden();
})();
