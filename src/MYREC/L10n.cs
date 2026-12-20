using System.Globalization;

namespace MyRec;

public enum AppLanguage { En, De }

/// <summary>Translations. English text is the key; German comes from the table below.
/// "Replay buffer" is "Replaypuffer" in German.</summary>
public static class L
{
    public static AppLanguage Lang { get; set; } = AppLanguage.En;

    public static CultureInfo Culture => Lang == AppLanguage.De ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");

    public static AppLanguage SystemDefault =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? AppLanguage.De : AppLanguage.En;

    public static string T(string en) =>
        Lang == AppLanguage.De && De.TryGetValue(en, out var de) ? de : en;

    public static string F(string en, params object[] args) => string.Format(Culture, T(en), args);

    public static bool Has(string en) => De.ContainsKey(en);

    static readonly Dictionary<string, string> De = new()
    {
        // ---- bar, tray menu, toasts
        ["Hide to tray"] = "In den Infobereich minimieren",
        ["Show bar"] = "Leiste anzeigen",
        ["Save replay"] = "Replay speichern",
        ["Start recording"] = "Aufnahme starten",
        ["Stop and save recording"] = "Aufnahme beenden und speichern",
        ["Restart recording"] = "Aufnahme neu starten",
        ["System audio"] = "Systemton",
        ["Keep bar on top"] = "Leiste im Vordergrund halten",
        ["Gallery"] = "Galerie",
        ["Open output folder"] = "Ausgabeordner öffnen",
        ["Settings"] = "Einstellungen",
        ["Open log"] = "Protokoll öffnen",
        ["MYREC is already running (see the tray icon)."] = "MYREC läuft bereits (siehe Symbol im Infobereich).",
        ["Exit MYREC"] = "MYREC beenden",
        ["Start tutorial"] = "Tutorial starten",
        ["Keep bar on top: on (turn off)"] = "Leiste im Vordergrund: an (ausschalten)",
        ["Keep bar on top: off (turn on)"] = "Leiste im Vordergrund: aus (einschalten)",
        ["System audio: on (turn off)"] = "Systemton: an (ausschalten)",
        ["System audio: off (turn on)"] = "Systemton: aus (einschalten)",
        ["Restart recording: discard and record again"] = "Aufnahme neu starten: verwerfen und neu aufnehmen",
        ["Stop recording and save MP4"] = "Aufnahme beenden und als MP4 speichern",
        ["Toggle system audio"] = "Systemton an/aus",
        ["Minimize to tray"] = "In den Infobereich minimieren",
        ["Starting"] = "Startet",
        ["Capture could not start"] = "Aufnahme konnte nicht starten",
        ["Right-click the bar, then Open log"] = "Rechtsklick auf die Leiste, dann „Protokoll öffnen“",
        ["Hotkey already in use"] = "Tastenkürzel schon belegt",
        ["{0} is taken by another app. Pick another in Settings."] = "{0} wird von einer anderen App benutzt. Wähle in den Einstellungen ein anderes.",
        ["Replay buffer is off"] = "Replaypuffer ist aus",
        ["Turn it on in Settings"] = "In den Einstellungen einschalten",
        ["Saving"] = "Speichert",
        ["Saved"] = "Gespeichert",
        ["Replay saved"] = "Replay gespeichert",
        ["Failed"] = "Fehler",
        ["Replay not saved"] = "Replay nicht gespeichert",
        ["Recording started"] = "Aufnahme gestartet",
        ["Waiting for your game: nothing is captured until it is active"] = "Warte auf dein Spiel: Aufgenommen wird erst, wenn es aktiv ist",
        ["Recording restarted"] = "Aufnahme neu gestartet",
        ["Recording saved"] = "Aufnahme gespeichert",
        ["Recording not saved"] = "Aufnahme nicht gespeichert",
        ["Bar stays on top"] = "Leiste bleibt im Vordergrund",
        ["Bar no longer on top"] = "Leiste nicht mehr im Vordergrund",
        ["Other windows can cover it now"] = "Andere Fenster können sie jetzt verdecken",
        ["System audio on"] = "Systemton an",
        ["System audio off"] = "Systemton aus",
        ["Changing resolution, frame rate or capture source ends the current recording. What should happen to it?"] =
            "Eine Änderung von Auflösung, Bildrate oder Aufnahmequelle beendet die laufende Aufnahme. Was soll mit ihr passieren?",
        ["Cancel"] = "Abbrechen",
        ["Discard recording"] = "Aufnahme verwerfen",
        ["Save recording"] = "Aufnahme speichern",
        ["MYREC is still running"] = "MYREC läuft weiter",
        ["Click the tray icon to bring the bar back. Hotkeys keep working."] = "Klicke auf das Symbol im Infobereich, um die Leiste zurückzuholen. Tastenkürzel funktionieren weiter.",
        ["A recording is in progress and has not been saved. Exit anyway?"] = "Eine Aufnahme läuft und ist noch nicht gespeichert. Trotzdem beenden?",
        ["Exit without saving"] = "Ohne Speichern beenden",
        ["Bar stays on top of all windows (click to unpin)"] = "Leiste bleibt über allen Fenstern (klicken zum Lösen)",
        ["Bar can be covered by other windows (click to keep it on top)"] = "Leiste kann verdeckt werden (klicken, um sie im Vordergrund zu halten)",
        ["Save the last {0} s"] = "Die letzten {0} s speichern",
        ["Replay buffer is off (turn it on in Settings)"] = "Replaypuffer ist aus (in den Einstellungen einschalten)",
        ["System audio: on (click to mute)"] = "Systemton: an (klicken zum Stummschalten)",
        ["System audio: off (click to record audio)"] = "Systemton: aus (klicken, um Ton aufzunehmen)",
        ["Pause recording"] = "Aufnahme pausieren",
        ["Resume recording"] = "Aufnahme fortsetzen",
        ["Stop and save (start a recording first)"] = "Beenden und speichern (zuerst eine Aufnahme starten)",
        ["No game"] = "Kein Spiel",
        ["Rec"] = "Aufn.",
        ["Paused"] = "Pausiert",
        ["Error"] = "Fehler",
        ["Buffer off"] = "Puffer aus",
        ["Buffer {0}s"] = "Puffer {0}s",
        ["Capturing {0}"] = "Nimmt {0} auf",
        ["Game-only mode: waiting for a game"] = "Nur-Spiel-Modus: warte auf ein Spiel",
        ["Capturing the whole display"] = "Nimmt den ganzen Bildschirm auf",
        ["MYREC: recording {0}"] = "MYREC: Aufnahme {0}",

        // ---- settings
        ["Press keys…  (Esc cancels, Backspace clears)"] = "Tasten drücken…  (Esc bricht ab, Rücktaste löscht)",
        ["None"] = "Keins",
        ["MYREC Settings"] = "MYREC Einstellungen",
        ["Replay buffer"] = "Replaypuffer",
        ["Replay buffer on"] = "Replaypuffer an",
        ["Keeps the last seconds ready to save"] = "Hält die letzten Sekunden zum Speichern bereit",
        ["Video"] = "Video",
        ["Resolution"] = "Auflösung",
        ["Frame rate"] = "Bildrate",
        ["Hotkeys"] = "Tastenkürzel",
        ["Record / pause"] = "Aufnehmen / Pause",
        ["Stop and save"] = "Beenden und speichern",
        ["Click a box, then press the keys. Backspace clears it."] = "Klicke in ein Feld und drücke die Tasten. Die Rücktaste löscht es.",
        ["Output"] = "Ausgabe",
        ["Browse"] = "Durchsuchen",
        ["Where to save MP4 files"] = "Wo MP4-Dateien gespeichert werden",
        ["Capture"] = "Aufnahmequelle",
        ["Whole display"] = "Ganzer Bildschirm",
        ["Records everything on one monitor"] = "Nimmt alles auf einem Monitor auf",
        ["Game only: automatic"] = "Nur Spiel: automatisch",
        ["Detects the active fullscreen or borderless game"] = "Erkennt das aktive Vollbild- oder randlose Spiel",
        ["Game only: pick the game"] = "Nur Spiel: Spiel auswählen",
        ["Choose the game's exe from running apps"] = "Wähle die Exe des Spiels aus den laufenden Apps",
        ["Display"] = "Bildschirm",
        ["Display {0}"] = "Bildschirm {0}",
        ["main"] = "Hauptbildschirm",
        ["Refresh the list of running apps"] = "Liste der laufenden Apps aktualisieren",
        ["Pick a running game…"] = "Laufendes Spiel auswählen…",
        ["Live preview"] = "Live-Vorschau",
        ["No picture yet"] = "Noch kein Bild",
        ["Bar layout"] = "Leistenlayout",
        ["Click a button to take it off the bar or put it back. The pin button switches keep-on-top right from the bar. Drag to reorder, and drag big or small separators onto the bar as often as you like. Everything you remove stays in the tray icon menu (right-click the MYREC icon in the taskbar tray; double-click it for Settings)."] =
            "Klicke auf einen Button, um ihn von der Leiste zu nehmen oder zurückzulegen. Der Pin-Button schaltet „im Vordergrund“ direkt auf der Leiste um. Ziehen ordnet neu, und große oder kleine Trenner kannst du beliebig oft auf die Leiste ziehen. Alles Entfernte bleibt im Menü des Infobereich-Symbols (Rechtsklick auf das MYREC-Symbol in der Taskleiste; Doppelklick öffnet die Einstellungen).",
        ["Horizontal"] = "Horizontal",
        ["Vertical"] = "Vertikal",
        ["Default layout"] = "Standardlayout",
        ["Minimal layout"] = "Minimallayout",
        ["Keep the bar on top of all windows"] = "Leiste über allen Fenstern halten",
        ["Save"] = "Speichern",
        ["The preview shows the current settings. Press Save to apply changes."] = "Die Vorschau zeigt die aktuellen Einstellungen. „Speichern“ übernimmt Änderungen.",
        ["Off"] = "Aus",
        ["Game"] = "Spiel",
        ["not running"] = "läuft nicht",
        ["Pick the game from the list first (start the game, then press the refresh button)."] = "Wähle zuerst das Spiel aus der Liste (Spiel starten, dann auf Aktualisieren klicken).",
        ["Two actions use the same hotkey. Give each one its own."] = "Zwei Aktionen haben dasselbe Tastenkürzel. Gib jeder ein eigenes.",
        ["Recording"] = "Aufnahme",
        ["Capture error"] = "Aufnahmefehler",
        ["Buffering"] = "Puffert",
        ["Waiting for game"] = "Warte auf Spiel",
        ["Idle"] = "Inaktiv",
        ["Waiting for the game. Nothing is captured right now. Switch to your game, then come back to see it here."] =
            "Warte auf das Spiel. Gerade wird nichts aufgenommen. Wechsle zu deinem Spiel und komm zurück, um es hier zu sehen.",
        ["Capture is idle (replay buffer is off and nothing is recording)."] = "Aufnahme ist inaktiv (Replaypuffer aus, keine Aufnahme läuft).",
        ["Capturing the whole display."] = "Nimmt den ganzen Bildschirm auf.",
        ["Language"] = "Sprache",
        ["Language and help"] = "Sprache und Hilfe",
        ["The language changes when you press Save."] = "Die Sprache wechselt, sobald du auf „Speichern“ klickst.",
        ["Shows where everything is, step by step."] = "Zeigt Schritt für Schritt, wo alles zu finden ist.",

        // ---- gallery
        ["MYREC Gallery"] = "MYREC Galerie",
        ["All"] = "Alle",
        ["Replays"] = "Replays",
        ["Recordings"] = "Aufnahmen",
        ["Open folder"] = "Ordner öffnen",
        ["Refresh"] = "Aktualisieren",
        ["{0} videos"] = "{0} Videos",
        ["No videos yet.\nSaved replays and recordings appear here."] = "Noch keine Videos.\nGespeicherte Replays und Aufnahmen erscheinen hier.",
        ["Nothing in this filter."] = "Nichts in diesem Filter.",
        ["Click to play, right-click for more"] = "Klicken zum Abspielen, Rechtsklick für mehr",
        ["Play"] = "Abspielen",
        ["Show in folder"] = "Im Ordner zeigen",
        ["Copy path"] = "Pfad kopieren",
        ["Delete"] = "Löschen",
        ["Delete video"] = "Video löschen",
        ["Delete {0}? It goes to the Recycle Bin."] = "{0} löschen? Die Datei kommt in den Papierkorb.",
        ["REPLAY"] = "REPLAY",
        ["RECORDING"] = "AUFNAHME",

        // ---- bar editor and item names
        ["{0}: click to remove, drag to move"] = "{0}: klicken zum Entfernen, ziehen zum Verschieben",
        ["{0}: click or drag onto the bar to add"] = "{0}: klicken oder auf die Leiste ziehen zum Hinzufügen",
        ["NOT ON THE BAR"] = "NICHT AUF DER LEISTE",
        ["All buttons are on the bar"] = "Alle Buttons sind auf der Leiste",
        ["Timer"] = "Timer",
        ["Output folder"] = "Ausgabeordner",
        ["Exit"] = "Beenden",
        ["Big separator"] = "Großer Trenner",
        ["Small separator"] = "Kleiner Trenner",
        ["Select…"] = "Auswählen…",
        ["(nothing to choose)"] = "(keine Auswahl)",

        // ---- engine messages
        ["Screen capture could not start. See log: "] = "Bildschirmaufnahme konnte nicht starten. Siehe Protokoll: ",
        ["Capture stopped unexpectedly; recording was lost."] = "Aufnahme unerwartet gestoppt; die Aufnahme ging verloren.",
        ["No game footage captured yet."] = "Noch keine Spielaufnahme vorhanden.",
        ["Nothing has been captured yet."] = "Noch nichts aufgenommen.",
        ["Saving failed: "] = "Speichern fehlgeschlagen: ",

        // ---- tutorial
        ["Next step"] = "Nächster Schritt",
        ["Exit tutorial"] = "Tutorial beenden",
        ["Finish"] = "Fertig",
        ["Step {0} of {1}"] = "Schritt {0} von {1}",
        ["Welcome to MYREC"] = "Willkommen bei MYREC",
        ["This short tour shows where everything is. The bar stays on top of your games and keeps the last seconds ready to save as MP4."] =
            "Diese kurze Tour zeigt dir, wo alles ist. Die Leiste bleibt über deinen Spielen und hält die letzten Sekunden bereit, um sie als MP4 zu speichern.",
        ["Save the replay"] = "Replay speichern",
        ["Saves the last seconds of the replay buffer as an MP4. The hotkey is {0}."] =
            "Speichert die letzten Sekunden des Replaypuffers als MP4. Das Tastenkürzel ist {0}.",
        ["Timer and status"] = "Timer und Status",
        ["Shows how long you have been recording. The line below tells you what is happening: buffering, recording, paused or waiting for a game."] =
            "Zeigt, wie lange du schon aufnimmst. Die Zeile darunter sagt dir, was gerade passiert: Puffern, Aufnahme, Pause oder Warten auf ein Spiel.",
        ["The red button starts recording and pauses it. The arrow throws the take away and starts again. The check mark stops and saves it as MP4."] =
            "Der rote Button startet und pausiert die Aufnahme. Der Pfeil verwirft sie und startet neu. Der Haken beendet sie und speichert sie als MP4.",
        ["Turns recording of what you hear on or off, for replays and recordings."] =
            "Schaltet die Aufnahme dessen, was du hörst, an oder aus, für Replays und Aufnahmen.",
        ["Your videos"] = "Deine Videos",
        ["The folder opens where your MP4s are saved. The gallery shows them all with thumbnails; click one to play it."] =
            "Der Ordner öffnet den Speicherort deiner MP4s. Die Galerie zeigt alle mit Vorschaubild; ein Klick spielt sie ab.",
        ["Settings: Replay buffer length, resolution, frame rate, capture source (whole display or only your game), hotkeys, language and the bar layout."] =
            "Einstellungen: Länge des Replaypuffers, Auflösung, Bildrate, Aufnahmequelle (ganzer Bildschirm oder nur dein Spiel), Tastenkürzel, Sprache und das Leistenlayout.",
        ["Tray, pin and exit"] = "Infobereich, Pin und Beenden",
        ["Hide the bar to the tray, keep it on top of all windows or not, or exit MYREC."] =
            "Blende die Leiste in den Infobereich aus, halte sie über allen Fenstern oder nicht, oder beende MYREC.",
        ["The tray icon"] = "Das Symbol im Infobereich",
        ["MYREC's icon sits in the taskbar tray (maybe behind the ^ arrow). Click it to show or hide the bar, double-click it for Settings, right-click it for every action."] =
            "Das MYREC-Symbol sitzt im Infobereich der Taskleiste (eventuell hinter dem ^-Pfeil). Klick blendet die Leiste ein oder aus, Doppelklick öffnet die Einstellungen, Rechtsklick zeigt alle Aktionen.",
        ["You're all set"] = "Alles bereit",
        ["Drag the bar by its timer or separators to move it. You can run this tour again from Settings."] =
            "Ziehe die Leiste am Timer oder an den Trennern, um sie zu verschieben. Diese Tour kannst du in den Einstellungen erneut starten.",
    };
}
