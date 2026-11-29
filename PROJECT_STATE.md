# Übergabe · 0.1.0

**Erreichter Entwicklungsmeilenstein:** Aus einem leeren Repository entstand ein durchgängiger lokaler Simulationsablauf. Eine Bedienperson legt eine Objektstruktur an, löst eine typisierte Meldung aus, sieht sie priorisiert im Eingang und quittiert sie. Die Datenbank erhält Meldung, Quellpfad bei Eingang, Bearbeiter und Journal bei einem erneuten Öffnen. Für Struktur und Simulationsbetrieb sind keine Geheimnisse und keine laufenden Dienste erforderlich.

## Prüfstand

- Linux x64, .NET SDK 10.0.404. Die Microsoft-SDK-Datei wurde gegen die SHA-512-Angabe aus den Release-Metadaten geprüft.
- Lösung inklusive WPF auf Linux im Release-Modus cross-kompiliert. NuGet-Lockdateien und `global.json` sind versioniert.
- Elf xUnit-Fälle gegen echte SQLite-Dateien: vollständige Hierarchie; Namensregeln; sechs Meldungsarten mit Quittierung und Wiederöffnung; paralleler Eingang und Quittierung; transaktionaler Rollback bei injiziertem Journalfehler; priorisierte und chronologische Folgeseiten.
- Eigenständige x64-Windows-GUI-EXE aus Linux veröffentlicht. Der Linux-Prozess kann WPF nicht nativ anzeigen.
- Windows-Workflow erstellt Installer und führt Bedienprüfung am installierten Programm aus. Ein bestätigtes Ergebnis dieses nativen Laufs und die manuelle Sichtprüfung stehen aus.

## Strukturaustausch (nächster Roadmap-Schritt)

Export und Import der Objekthierarchie als versioniertes JSON (`amcore-structure`, Version 1) sind implementiert. Die Datei wird strikt geprüft und bei jedem Fehler vollständig abgelehnt. Eine Vorschau zeigt neue und vorhandene Objekte ohne Schreibzugriff. Die Übernahme läuft in einer SQLite-Transaktion, ist rein additiv und lässt vorhandene Objekte, Meldungen und Journal unverändert. Das Dateiformat ist eine eigene Festlegung und kein DLS4000- oder AM/Win-Format. Es gibt keine Schemaänderung und damit keine neue Migration.

**Testnachweis:** `tests/AMCore.Tests/StructureTests.cs` enthält fünf Testmethoden mit 14 Fällen: Roundtrip, Wiederholung, Erhalt von Identität und Historie, neun Ablehnungsfälle, zu tiefe Ebene, Rollback bei injiziertem Schreibfehler. Die Tests wurden in der Erstellungssitzung weder kompiliert noch ausgeführt, weil dort kein Build-Zugriff bestand. Der Nachweis steht bis zum CI-Lauf oder einem lokalen Lauf der README-Prüfkommandos aus. Das neue Register **Struktur-Austausch** und die Dateidialoge sind nicht auf Windows geprüft.

## Updatekanal (Update-Knopf)

Das Fenster **System** prüft den GitHub-Zweig `main` und installiert den geprüften Stand per Knopf (Details in ARCHITECTURE.md und README.md). Keine Schemaänderung und keine neue Migration.

**Testnachweis:** `tests/AMCore.Tests/MainBranchUpdateTests.cs` enthält zwei Testmethoden mit sechs Fällen (Auflösung nur für erfolgreichen `main`-Push, Prüfsumme, Dateiname, Pfadtrick, ältere Version). Der Code wurde in der Erstellungssitzung weder kompiliert noch ausgeführt. Der Nachweis steht bis zum CI-Lauf oder einem lokalen Lauf der README-Prüfkommandos aus. Das Systemfenster und der Setup-Wechsel sind nicht auf Windows geprüft. Der Windows-Smoke-Test öffnet und schließt das Systemfenster, ist aber noch nicht gelaufen.

## Wiederaufnahme

Vor der nächsten Datenmodelländerung die Prüfkommandos im README ausführen. Für die Windows-Abnahme Actions-Artefakt und Testergebnisse zum Commit prüfen. Zusätzlich Start auf einem frischen Benutzerkonto, Tastaturbedienung, Darstellungswechsel zwischen 100/150/200 Prozent DPI, mehrstufige Objektanlage, Umbenennung, Update über vorhandene Daten und Deinstallation mit Datenerhalt erproben. Ergebnisse und Plattformversion eintragen.

Danach den nächsten Abschnitt aus ROADMAP.md umsetzen. Die Feature-Matrix trennt den implementierten Kern von geplanten Erweiterungen und offenen Herstellerbelegen.
