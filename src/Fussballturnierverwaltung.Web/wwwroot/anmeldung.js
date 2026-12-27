// QR-Code und Einmal-Link (#658): Der Code steht hinter # und wurde deshalb nicht an den Server gesendet.
(() => {
    const absenden = () => {
        const code = location.hash.slice(1);
        // Aus Adresszeile und Verlauf entfernen, bevor irgendetwas anderes geschieht
        history.replaceState(null, "", location.pathname);
        document.getElementById("code-fehlt").hidden = code !== "";
        document.getElementById("code-laeuft").hidden = code === "";
        if (code === "") return;
        const formular = document.getElementById("code-formular");
        formular.elements.code.value = code;
        formular.submit();
    };
    // Derselbe Tab bekommt einen neuen Code: Der Browser lädt dafür nicht neu
    window.addEventListener("hashchange", () => { if (location.hash.length > 1) absenden(); });
    absenden();
})();
