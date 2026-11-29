# Übergabe · 0.1.0

## Stand 0.2.0

Der Arbeitsplatz nutzt eine vertikale Bereichsnavigation. Systemupdates vergleichen Git-Commits und verwenden ein dediziertes Installer-Artefakt des erfolgreichen main-Builds. Release-Cross-Build ohne Warnungen, 17 erfolgreiche Tests (darunter sechs Updatefälle). Windows-CI prüft auch Öffnen und Schließen der Systemeinstellungen. Der erste vollständige Updatewechsel zwischen zwei veröffentlichten main-Builds ist separat abzunehmen.

**Erreichter Entwicklungsmeilenstein:** Aus einem leeren Repository entstand ein durchgängiger lokaler Simulationsablauf. Eine Bedienperson legt eine Objektstruktur an, löst eine typisierte Meldung aus, sieht sie priorisiert im Eingang und quittiert sie. Die Datenbank erhält Meldung, Quellpfad bei Eingang, Bearbeiter und Journal bei einem erneuten Öffnen. Für Struktur und Simulationsbetrieb sind keine Geheimnisse und keine laufenden Dienste erforderlich.

## Prüfstand

- Linux x64, .NET SDK 10.0.404. Die Microsoft-SDK-Datei wurde gegen die SHA-512-Angabe aus den Release-Metadaten geprüft.
- Lösung inklusive WPF auf Linux im Release-Modus cross-kompiliert. NuGet-Lockdateien und `global.json` sind versioniert.
- Elf xUnit-Fälle gegen echte SQLite-Dateien: vollständige Hierarchie; Namensregeln; sechs Meldungsarten mit Quittierung und Wiederöffnung; paralleler Eingang und Quittierung; transaktionaler Rollback bei injiziertem Journalfehler; priorisierte und chronologische Folgeseiten.
- Eigenständige x64-Windows-GUI-EXE aus Linux veröffentlicht. Der Linux-Prozess kann WPF nicht nativ anzeigen.
- Windows-Workflow erstellt Installer und führt Bedienprüfung am installierten Programm aus. Ein bestätigtes Ergebnis dieses nativen Laufs und die manuelle Sichtprüfung stehen aus.

## Wiederaufnahme

Vor der nächsten Datenmodelländerung die Prüfkommandos im README ausführen. Für die Windows-Abnahme Actions-Artefakt und Testergebnisse zum Commit prüfen. Zusätzlich Start auf einem frischen Benutzerkonto, Tastaturbedienung, Darstellungswechsel zwischen 100/150/200 Prozent DPI, mehrstufige Objektanlage, Umbenennung, Update über vorhandene Daten und Deinstallation mit Datenerhalt erproben. Ergebnisse und Plattformversion eintragen.

Danach den nächsten Abschnitt aus ROADMAP.md umsetzen. Die Feature-Matrix trennt den implementierten Kern von geplanten Erweiterungen und offenen Herstellerbelegen.
