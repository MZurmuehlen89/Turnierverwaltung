// Kleine Browser-Helfer der Web-Oberfläche (#794)
(() => {
    // Der Browser zeigt beim Verlassen seinen eigenen Text; preventDefault allein reicht nicht in jedem Browser
    const verlassenWarnen = (ereignis) => {
        ereignis.preventDefault();
        ereignis.returnValue = "";
    };

    // Offene Gesamtübersichten des Turnierbaums, je Fenster-Id
    const baeume = new Map();
    // Breitenbeobachter der Verlaufsdiagramme, je Rahmen-Id
    const diagramme = new Map();

    window.turnierverwaltung = {
        // Das Formular steht in App.razor; submit() lädt die ganze Seite neu, an Blazor vorbei
        abmelden: (formularId) => document.getElementById(formularId).submit(),

        // Ein Jahr gültig, nur für diese Anwendung (Theme je Browser, K9)
        cookieSetzen: (name, wert) => {
            document.cookie = `${name}=${encodeURIComponent(wert)}; path=/; max-age=31536000; samesite=lax`;
        },

        // Neuladen, Zurück aus der App heraus und Schließen des Tabs fragen nach, solange ungespeicherte Änderungen
        // bestehen (K3). Doppeltes Anmelden derselben Funktion ist wirkungslos.
        verlassenSchuetzen: (aktiv) => {
            if (aktiv) window.addEventListener("beforeunload", verlassenWarnen);
            else window.removeEventListener("beforeunload", verlassenWarnen);
        },

        // Export (#807): Der Server überträgt den Inhalt als Strom, der Browser speichert ihn wie jeden Download
        dateiHerunterladen: async (name, strom) => {
            const url = URL.createObjectURL(new Blob([await strom.arrayBuffer()]));
            const verweis = document.createElement("a");
            verweis.href = url;
            verweis.download = name;
            document.body.appendChild(verweis);
            verweis.click();
            verweis.remove();
            // erst nach dem Klick freigeben, sonst bricht der Download in manchen Browsern ab
            setTimeout(() => URL.revokeObjectURL(url), 0);
        },

        // Der per Pfeiltaste gewählte Listeneintrag (AuswahlListe.razor) rollt in den sichtbaren Bereich
        // Virtualisierte Liste (AuswahlListe): Ist die Zeile noch nicht gebaut, rollt die Liste zur berechneten Position.
        sichtbarMachen: (id, listeId, index, hoehe) => {
            const zeile = document.getElementById(id);
            if (zeile) { zeile.scrollIntoView({ block: "nearest" }); return; }
            const liste = document.getElementById(listeId);
            if (!liste || index == null) return;
            const oben = index * hoehe;
            if (liste.scrollHeight > liste.clientHeight) {
                if (oben < liste.scrollTop) liste.scrollTop = oben;
                else if (oben + hoehe > liste.scrollTop + liste.clientHeight) liste.scrollTop = oben + hoehe - liste.clientHeight;
                return;
            }
            // Ohne eigenen Rollbalken (Spielliste, #803) rollt die Seite: die Zeile in die Fenstermitte holen
            let roller = liste.parentElement;
            while (roller && !(roller.scrollHeight > roller.clientHeight && /auto|scroll/.test(getComputedStyle(roller).overflowY)))
                roller = roller.parentElement;
            (roller ?? window).scrollBy(0, liste.getBoundingClientRect().top + oben - window.innerHeight / 2);
        },

        // Knopfgruppe und Reiterleiste (KnopfGruppe.razor, Reiter.razor): Nach dem Umwählen mit der Pfeiltaste folgt der Fokus
        fokussieren: (id) => document.getElementById(id)?.focus(),

        // Kontextmenü (KontextMenue.razor, #803): an den Mauszeiger oder, ohne Maus, unter den Anker setzen, im Fenster
        // halten und den ersten Eintrag fokussieren. Fehlt auch der Anker (Zeile der langen Liste nicht gebaut): mittig.
        menueOeffnen: (id, x, y, ankerId, eintragId) => {
            const menue = document.getElementById(id);
            if (!menue) return;
            const ohneMaus = !x && !y;
            const anker = ohneMaus && ankerId ? document.getElementById(ankerId)?.getBoundingClientRect() : null;
            const links = anker ? anker.left + 48 : ohneMaus ? (window.innerWidth - menue.offsetWidth) / 2 : x;
            const oben = anker ? anker.bottom : ohneMaus ? (window.innerHeight - menue.offsetHeight) / 2 : y;
            menue.style.left = `${Math.max(4, Math.min(links, window.innerWidth - menue.offsetWidth - 4))}px`;
            menue.style.top = `${Math.max(4, Math.min(oben, window.innerHeight - menue.offsetHeight - 4))}px`;
            menue.style.visibility = "visible";
            document.getElementById(eintragId)?.focus();
        },

        // Vollbild der Ziehung (#802, VollbildKnopf.razor). Lehnt der Browser den Vollbildmodus ab, bleibt die
        // vergrößerte Ansicht ohne Menü; Escape beendet sie dann.
        vollbildEin: async (knopf) => {
            vollbildKnopf = knopf;
            document.documentElement.classList.add("vollbild");
            try {
                if (!document.fullscreenElement) await document.documentElement.requestFullscreen({ navigationUI: "hide" });
            } catch { /* ohne Vollbild des Browsers */ }
        },
        vollbildAus: async () => {
            const knopf = vollbildKnopf;
            vollbildKnopf = null;
            document.documentElement.classList.remove("vollbild");
            if (document.fullscreenElement) await document.exitFullscreen().catch(() => { });
            await knopf?.invokeMethodAsync("VollbildBeendet").catch(() => { });
        },

        // Ziehung (#802): das erste passende Element, das bedienbar ist. Ein Knopf der Befehlsleiste wird erst nach dem
        // nächsten Zeichnen frei; darum wiederholen (höchstens rund eine Sekunde).
        fokusSuchen: (selektoren, versuche = 60) => {
            for (const selektor of selektoren) {
                const element = document.querySelector(selektor);
                if (element && !element.disabled) { element.focus(); return; }
            }
            if (versuche > 0) requestAnimationFrame(() => window.turnierverwaltung.fokusSuchen(selektoren, versuche - 1));
        },

        // Gesamtübersicht des Turnierbaums (GesamtbaumAnsicht.razor, #804): Zoom und Verschieben bleiben im Browser.
        // Gemeldet wird nur die Größe des Fensters (mit Rand, damit auftauchende Rollbalken keine Rückkopplung auslösen).
        baumEinrichten: (id, dotnet, minZoom, maxZoom) => {
            const fenster = document.getElementById(id);
            const leiste = document.getElementById(`${id}-leiste`);
            if (!fenster || !leiste) return;
            const flaeche = fenster.firstElementChild;
            const anzeige = leiste.querySelector(".baum-zoom-anzeige");
            const zoom = () => Number(flaeche.style.zoom) || 1;
            const setzen = (wert) => {
                flaeche.style.zoom = String(Math.min(maxZoom, Math.max(minZoom, wert)));
                anzeige.textContent = `${Math.round(zoom() * 100)} %`;
            };
            // Der Punkt unter (x, y) im Fenster bleibt beim Zoomen stehen
            const zoomen = (faktor, x = fenster.clientWidth / 2, y = fenster.clientHeight / 2) => {
                // Lage der Fläche im Fenster, nicht der Rollstand: Schmalere Bäume stehen mit Rand in der Mitte
                const lage = () => {
                    const f = flaeche.getBoundingClientRect(), r = fenster.getBoundingClientRect();
                    return { x: f.left - r.left, y: f.top - r.top };
                };
                const alt = zoom(), vorher = lage();
                const links = (x - vorher.x) / alt;
                const oben = (y - vorher.y) / alt;
                setzen(alt * faktor);
                const nachher = lage();
                fenster.scrollLeft += nachher.x + links * zoom() - x;
                fenster.scrollTop += nachher.y + oben * zoom() - y;
            };
            fenster.addEventListener("wheel", (ereignis) => {
                if (!ereignis.ctrlKey) return;
                ereignis.preventDefault();
                const rahmen = fenster.getBoundingClientRect();
                zoomen(ereignis.deltaY < 0 ? 1.1 : 1 / 1.1, ereignis.clientX - rahmen.left, ereignis.clientY - rahmen.top);
            }, { passive: false });
            leiste.addEventListener("click", (ereignis) => {
                const richtung = ereignis.target.closest?.("[data-zoom]")?.dataset.zoom;
                if (richtung) zoomen(richtung === "+" ? 1.25 : 0.8);
            });
            // Ziehen mit der Maus auf freier Fläche; Karten bleiben Knöpfe, am Touchschirm rollt der Finger
            let start = null;
            fenster.addEventListener("pointerdown", (ereignis) => {
                if (ereignis.pointerType !== "mouse" || ereignis.button !== 0 || ereignis.target.closest("button")) return;
                // Die Rollbalken ziehen selbst
                const rahmen = fenster.getBoundingClientRect();
                if (ereignis.clientX - rahmen.left >= fenster.clientWidth || ereignis.clientY - rahmen.top >= fenster.clientHeight) return;
                start = { x: ereignis.clientX, y: ereignis.clientY, links: fenster.scrollLeft, oben: fenster.scrollTop };
                fenster.setPointerCapture(ereignis.pointerId);
                fenster.classList.add("zieht");
                ereignis.preventDefault();
            });
            fenster.addEventListener("pointermove", (ereignis) => {
                if (!start) return;
                fenster.scrollLeft = start.links - (ereignis.clientX - start.x);
                fenster.scrollTop = start.oben - (ereignis.clientY - start.y);
            });
            const loslassen = () => { start = null; fenster.classList.remove("zieht"); };
            fenster.addEventListener("pointerup", loslassen);
            fenster.addEventListener("pointercancel", loslassen);

            let wartend = 0;
            let groesse = "";
            const melden = () => {
                const neu = `${fenster.offsetWidth}x${fenster.offsetHeight}`;
                if (neu === groesse) return;
                groesse = neu;
                dotnet.invokeMethodAsync("FensterGroesse", fenster.offsetWidth, fenster.offsetHeight).catch(() => { });
            };
            const beobachter = new ResizeObserver(() => {
                clearTimeout(wartend);
                wartend = setTimeout(melden, 100);
            });
            beobachter.observe(fenster, { box: "border-box" });
            melden();
            baeume.set(id, { setzen, fenster, beobachter });
        },
        baumEinpassen: (id, zoom) => {
            const baum = baeume.get(id);
            if (!baum) return;
            baum.setzen(zoom);
            baum.fenster.scrollLeft = 0;
            baum.fenster.scrollTop = 0;
        },
        baumEntfernen: (id) => {
            baeume.get(id)?.beobachter.disconnect();
            baeume.delete(id);
        },

        // Verlaufsdiagramm (VerlaufDiagramm.razor): meldet die Breite seines Rahmens. Der Rahmen rollt, sein Inhalt
        // macht ihn also nicht breiter.
        diagrammBeobachten: (id, dotnet) => {
            const rahmen = document.getElementById(id);
            if (!rahmen) return;
            let wartend = 0;
            let breite = 0;
            const melden = () => {
                const neu = rahmen.clientWidth;
                if (neu <= 0 || neu === breite) return;
                breite = neu;
                dotnet.invokeMethodAsync("BreiteGemessen", neu).catch(() => { });
            };
            const beobachter = new ResizeObserver(() => {
                clearTimeout(wartend);
                wartend = setTimeout(melden, 100);
            });
            beobachter.observe(rahmen);
            melden();
            diagramme.set(id, beobachter);
        },
        diagrammEntfernen: (id) => {
            diagramme.get(id)?.disconnect();
            diagramme.delete(id);
        },

        // Meldungsleiste (MeldungsLeiste.razor): Ein Feld in einem eben geöffneten Bereich ist erst nach dem nächsten
        // Zeichnen vom Server sichtbar; darum wiederholen, bis es das ist (höchstens rund eine Sekunde).
        fokussierenWennSichtbar: (id, versuche = 60) => {
            const element = document.getElementById(id);
            if (element && element.offsetParent !== null) {
                element.scrollIntoView({ block: "center" });
                element.focus({ preventScroll: true });
                return;
            }
            if (versuche > 0) requestAnimationFrame(() => window.turnierverwaltung.fokussierenWennSichtbar(id, versuche - 1));
        },
    };

    // Vollbild der Ziehung: Escape und das Verlassen des Browser-Vollbilds (das Escape dort selbst auslöst) beenden es
    let vollbildKnopf = null;
    const vollbildBeenden = () => {
        if (document.documentElement.classList.contains("vollbild")) window.turnierverwaltung.vollbildAus();
    };
    document.addEventListener("fullscreenchange", () => { if (!document.fullscreenElement) vollbildBeenden(); });
    document.addEventListener("keydown", (ereignis) => { if (ereignis.key === "Escape") vollbildBeenden(); });

    // Strg+S speichert das Ergebnis im Spielplan (#803), statt die Seite zu sichern. In einem Dialog bleibt die Taste frei.
    document.addEventListener("keydown", (ereignis) => {
        if (!(ereignis.ctrlKey || ereignis.metaKey) || ereignis.key.toLowerCase() !== "s") return;
        const speichern = document.querySelector("[data-speichern]");
        if (!speichern || (ereignis.target instanceof Element && ereignis.target.closest(".mud-dialog"))) return;
        ereignis.preventDefault();
        speichern.click();
    });

    // Menütaste und Umschalt+F10 öffnen in Listen mit eigenem Menü nicht zusätzlich das Menü des Browsers (#803)
    document.addEventListener("keydown", (ereignis) => {
        const menueTaste = ereignis.key === "ContextMenu" || (ereignis.shiftKey && ereignis.key === "F10");
        if (menueTaste && ereignis.target instanceof Element && ereignis.target.matches("[data-menue]")) ereignis.preventDefault();
    });

    // Pfeiltasten in einer Liste wählen nur um, statt zugleich die Seite oder die Liste zu rollen. Blazor erhält das
    // Ereignis trotzdem; welche Taste es auswertet, entscheidet die Komponente.
    // Gleiches für Knopfgruppen (radiogroup) und Reiterleisten (tablist): Die Taste gehört dem Element in der Gruppe.
    document.addEventListener("keydown", (ereignis) => {
        if (!(ereignis.target instanceof Element)) return;
        const pfeile = ["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End"];
        const inGruppe = ereignis.target.closest('[role="radiogroup"], [role="tablist"]') !== null;
        if ((ereignis.target.matches('[role="listbox"]') && ["ArrowUp", "ArrowDown", "Home", "End"].includes(ereignis.key))
            || (ereignis.target.matches('[role="tree"]') && ["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End"].includes(ereignis.key))
            || (ereignis.target.matches('[role="combobox"]') && ["ArrowUp", "ArrowDown"].includes(ereignis.key))
            || (ereignis.target.matches('[role="grid"][aria-multiselectable]') && ["ArrowUp", "ArrowDown", "Home", "End", " "].includes(ereignis.key))
            || (ereignis.target.closest(".kontextmenue") !== null && [...pfeile, "Tab"].includes(ereignis.key))
            || (inGruppe && pfeile.includes(ereignis.key))) ereignis.preventDefault();
    });

    // Ziehen in der Markierliste (MarkierListe.razor) und aus einer Auswahlliste (data-ziehbar, #800): Der Browser braucht für den Zug Daten (Firefox) und ein Ziel, das das
    // Ablegen erlaubt. Beides muss sofort entschieden werden, nicht erst nach dem Weg zum Server.
    document.addEventListener("dragstart", (ereignis) => {
        if (!(ereignis.target instanceof Element) || !ereignis.target.matches("[data-ablage], [data-ziehbar]")) return;
        ereignis.dataTransfer.setData("text/plain", "");
        ereignis.dataTransfer.effectAllowed = "move";
    });
    // Das Ziel unter dem Zeiger trägt data-ablage-aktiv, ohne Weg zum Server (CSS hebt es hervor). Kein Klassenwechsel:
    // Die Klassen verwaltet Blazor.
    let markiertesZiel = null;
    const ablageMarkieren = (ziel) => {
        if (markiertesZiel === ziel) return;
        markiertesZiel?.removeAttribute("data-ablage-aktiv");
        markiertesZiel = ziel;
        ziel?.setAttribute("data-ablage-aktiv", "");
    };
    const ablageZiel = (element) => element instanceof Element ? element.closest("[data-ablage]") : null;

    document.addEventListener("dragover", (ereignis) => {
        const ziel = ablageZiel(ereignis.target);
        ablageMarkieren(ziel);
        if (ziel) ereignis.preventDefault();
    });
    document.addEventListener("dragleave", (ereignis) => {
        if (markiertesZiel && !markiertesZiel.contains(ereignis.relatedTarget)) ablageMarkieren(null);
    });
    document.addEventListener("drop", (ereignis) => {
        ablageMarkieren(null);
        if (ablageZiel(ereignis.target)) ereignis.preventDefault();
    });
    document.addEventListener("dragend", () => ablageMarkieren(null));

    // ── Verbindungsabbruch (Verbindungsanzeige.razor, K3) ────────────────────────
    // Nach der Vorlage von Blazor (ReconnectModal.razor.js, .NET 10)
    const anzeige = document.getElementById("components-reconnect-modal");
    if (!anzeige) return;

    const wiederverbinden = async () => {
        document.removeEventListener("visibilitychange", wiederverbindenWennSichtbar);
        try {
            // true: verbunden; false: Server erreicht, Sitzung dort unbekannt; Ausnahme: Server nicht erreichbar
            if (await Blazor.reconnect()) return;
            if (await Blazor.resumeCircuit()) anzeige.close();
            else location.reload();
        } catch {
            document.addEventListener("visibilitychange", wiederverbindenWennSichtbar);
        }
    };

    const wiederverbindenWennSichtbar = async () => {
        if (document.visibilityState === "visible") await wiederverbinden();
    };

    const fortsetzen = async () => {
        try {
            if (!(await Blazor.resumeCircuit())) location.reload();
        } catch {
            anzeige.classList.replace("components-reconnect-paused", "components-reconnect-resume-failed");
        }
    };

    anzeige.addEventListener("components-reconnect-state-changed", (ereignis) => {
        switch (ereignis.detail.state) {
            case "show": if (!anzeige.open) anzeige.showModal(); break;
            case "hide": anzeige.close(); break;
            case "failed": document.addEventListener("visibilitychange", wiederverbindenWennSichtbar); break;
            // Die Sitzung ist am Server nicht mehr da: nur eine neue hilft
            case "rejected": location.reload(); break;
        }
    });
    // Escape schließt einen modalen Dialog; die Sperre soll bleiben, bis die Verbindung steht
    anzeige.addEventListener("cancel", (ereignis) => ereignis.preventDefault());
    document.getElementById("components-reconnect-button").addEventListener("click", wiederverbinden);
    document.getElementById("components-resume-button").addEventListener("click", fortsetzen);
})();
