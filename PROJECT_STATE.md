# Übergabe · 0.2.0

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

## Update-System (auf develop, ungeprüft)

In Application liegen `AppVersion` und `UpdateService` (Versionsvergleich, Release-Auswertung, begrenzter Download, Prüfsumme, einzeln geprüfte Weiterleitungen). Das Register **Update** im Arbeitsplatz bietet **Nach Updates suchen** und **Update installieren**. Der Installer wird still mit `/Relaunch=1` gestartet, die Anwendung beendet sich und der Installer startet sie neu. Der Workflow läuft zusätzlich für `develop`.

**Testnachweis:** `tests/AMCore.Tests/UpdateTests.cs` prüft Versionslogik, Release-Auswertung, Ablehnung unzulässiger Quellen, Prüfsummen, Download gegen einen simulierten Server und Verwerfen manipulierter Downloads. Kompilierung und Testlauf stehen aus. Der Neustartablauf, Dateisperren der laufenden EXE und der echte Download von GitHub sind nicht auf Windows geprüft.

## Operatormodul 0.2.0 (auf develop, ungeprüft)

Neues dunkles Design mit Akzentfarben, Kopfbereich mit Anmeldung und Statusleiste mit Notfall-, Bearbeitungs- und Offen-Zählern. Das Operatormodul zeigt links den Anlagenbaum, in der Mitte den Alarmstapel mit Filter und Nur-Notfälle-Schalter und rechts die Bearbeitung mit Maßnahmen, Notiz und Verlauf. Die Verwaltung enthält Arbeitsplatzeinstellungen, versionierte Maßnahmenpläne, Benutzer mit Rollen (Administrator, Operator, Betrachter), Verwaltungsjournal und SQLite-Online-Sicherung. Die Migration `20261129000200_Operations` erweitert eine bestehende Datenbank und macht `Journal.AlarmId` optional. Der Windows-Smoke meldet sich jetzt an und öffnet die Verwaltung.

**Testnachweis:** `tests/AMCore.Tests/OperationsTests.cs` prüft Anmeldung und Rollen, Planversion und Schritte, Notizen und Journal, Einstellungsvalidierung, Sicherung und Migration mit Altbestand. Kompilierung und Testlauf stehen aus. Das Design, die Bearbeitung und die Verwaltung sind nicht auf Windows geprüft. Die Akustik und die automatische Aktualisierung sind als Einstellung gespeichert, aber noch nicht als laufende Funktion umgesetzt.

## Herstellerquellen und Update-Quelle (2026-11-29)

Die öffentlichen Seiten von ATS (DLS4000) und INSOCAM (AM/Win) sind in FEATURE_MATRIX.md und INTEGRATION_MATRIX.md mit Fundstelle und Abrufdatum hinterlegt. Belegt sind unter anderem VdS 2465, SIA, ContactID, Telim, SMS/E-Mail, Alarmstapel, Maßnahmenpläne, Scharf-/Unscharf- und Routineruf-Überwachung sowie die VdS-Anerkennung I 115101 (DLS4000) und die VdS-3534-Zertifizierung (AM/Win, 2021). Das sind Herstellerangaben, keine eigenen Nachweise und keine Zertifizierung von AMCore.

Der Update-404 entsteht, weil auf https://github.com/GSquadJ3lly/AMCore/releases noch kein Release liegt. Public reicht nicht. Der Updater meldet das jetzt verständlich und bietet die Releases-Seite an. Der Workflow erzeugt Release-Notizen aus dem Changelog und erlaubt Tags auch auf develop.

## Wiederaufnahme

Vor der nächsten Datenmodelländerung die Prüfkommandos im README ausführen. Für die Windows-Abnahme Actions-Artefakt und Testergebnisse zum Commit prüfen. Zusätzlich Start auf einem frischen Benutzerkonto, Tastaturbedienung, Darstellungswechsel zwischen 100/150/200 Prozent DPI, mehrstufige Objektanlage, Umbenennung, Update über vorhandene Daten und Deinstallation mit Datenerhalt erproben. Ergebnisse und Plattformversion eintragen.

Danach den nächsten Abschnitt aus ROADMAP.md umsetzen. Die Feature-Matrix trennt den implementierten Kern von geplanten Erweiterungen und offenen Herstellerbelegen.

## Korrekturen auf codex

Basis develop c92f6b8. Der Alarmstapel enthält offene und in Bearbeitung befindliche Vorgänge bis zum Abschluss. Die Zähler beziehen sich auf den gesamten DB-Bestand. Der Windows-Smoke führt den Vorgang von der Kontoeinrichtung bis zum Abschluss nach Neustart aus. Stabile Releases verlangen einen Tag-Commit in der Historie von main.
