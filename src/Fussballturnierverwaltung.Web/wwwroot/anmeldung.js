// QR-Code und Einmal-Link (#658): Der Code steht hinter # und wurde deshalb nicht an den Server gesendet.
(() => {
    const formular = document.getElementById("code-formular");
    const rueckfrage = document.getElementById("code-rueckfrage");
    const senden = () => {
        document.getElementById("code-laeuft").hidden = false;
        formular.submit();
    };
    // Der Token im Formular gehört zur Anmeldung beim Seitenaufruf. Während die Rückfrage offen steht, kann sie enden
    // (Abmelden in einem zweiten Tab, abgelaufener Zugang): Dann gälte er nicht mehr, deshalb vorher einen neuen holen.
    const bestaetigen = async () => {
        rueckfrage.hidden = true;
        try {
            const seite = await (await fetch(location.pathname)).text();
            const token = "__RequestVerificationToken";
            formular.elements[token].value =
                new DOMParser().parseFromString(seite, "text/html").querySelector(`[name=${token}]`).value;
        } finally {
            senden();
        }
    };
    document.getElementById("code-bestaetigen")?.addEventListener("click", bestaetigen);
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
