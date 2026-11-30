# Übergabe · 0.2.0

0.3.0 auf Development führt die Operatorarbeit und die Objektverwaltung mit Archiv und Sicherungsbereichen zusammen. Lokaler Release-Build und 74 Tests bestanden. Windows-Workflow prüft den installierten Ablauf und liefert eine Fensteraufnahme aus dem Testbestand.

**Erreichter Entwicklungsmeilenstein:** Lokaler Simulationsablauf mit persistentem Alarm, priorisiertem Eingang, Quellpfad-Snapshot und Quittierungsjournal. Objektstrukturen lassen sich importieren/exportieren, typgerecht verschieben sowie samt Unterbaum archivieren und wiederherstellen. Das ist weiterhin ein lokaler Entwicklungsstand, keine einsatzbereite DLS4000-Alternative.

## Prüfstand

- Frühere Baseline: Linux x64 mit .NET SDK 10.0.404; die SDK-Datei wurde gegen die Release-Metadaten geprüft und die Lösung inklusive WPF cross-kompiliert.
- Aktuelle lokale Prüfung: Windows 11 Pro, Build 10.0.26300.0. .NET SDK 11.0.100 wurde verwendet, da das in `global.json` festgelegte SDK 10.0.404 auf diesem Rechner nicht installiert ist.
- Release-Build der gesamten Lösung mit `-warnaserror`: erfolgreich, 0 Warnungen und 0 Fehler.
- 41 xUnit-Tests gegen echte SQLite-Dateien erfolgreich. Abgedeckt sind u. a. sieben Hierarchieebenen, doppelte JSON-Root-Felder, Move-Konflikt, Archiv-Unterbaum, Bereichszuordnungen, additive Importwiederholung, SQLite-NOCASE-Export, Rollback bei Journalfehler und Upgrade einer v1-Datenbank mit anschließendem wiederholtem `Initialize()`.
- Nativer Windows-Smoke-Test mit veröffentlichter x64-EXE erfolgreich: Anlage, Verschieben, Archivieren/Wiederherstellen, Bereich anlegen/zuordnen/entfernen, Simulationsmeldung, Neustart und Quittierung. Der Test ist kein Sicht-, DPI-, Mehrmonitor- oder Installations-/Upgrade-Abnahmetest.

## Strukturverwaltung

Export und Import der Objekthierarchie als versioniertes JSON (`amcore-structure`, Version 2) bleiben additiv und transaktional; Version 1 wird weiterhin gelesen. Bereichsnamen werden im Export an den jeweiligen Knoten gebunden und beim Import case-insensitiv wiederverwendet; vorhandene Beziehungen bleiben erhalten. Wiederholte Eigenschaften auf JSON-Root-Ebene und ungültige/doppelte Bereichsnamen werden abgelehnt. Verschieben prüft Hierarchietyp und Namenskonflikte, schreibt alte/neue Pfade ins Journal und lässt Alarm-Snapshots unverändert. Archivieren setzt für aktive Knoten eines Teilbaums eine Archivgruppe; Alarmhistorie und Fremdschlüssel bleiben erhalten. Wiederherstellung ist nur für Archivgruppen mit aktivem Elternobjekt möglich.

Die versionierten SQLite-Migrationen `20261129000200_AssetLifecycle` und `20261129000300_Areas` ergänzen Archivgruppen, assetbezogene Journalfelder sowie Bereiche und n:m-Zuordnungen. Ein Migrationstest legt eine v1-Datenbank mit Asset, Alarm und Journal an und prüft den Bestand nach Upgrade auf das aktuelle Schema und Wiederanlauf. Bereichsanlage, Umbenennung, Löschung, Zuordnung und Entfernen erzeugen explizite Journalereignisse; Import und Journalierung laufen transaktional. Das selbst definierte JSON-Format ist kein DLS4000- oder AM/Win-Format.

## DLS4000-Abgleich

Die bereitgestellten Produktblätter sind als Anforderungsbelege in `FEATURE_MATRIX.md` erfasst. Bereiche sind lokal teilweise umgesetzt; Sicherungsbereichs-Semantik und Berechtigungen fehlen weiterhin. Maßnahmenpläne, echte Anlagenprotokolle, Empfänger/Kommunikationsdienste, Mandanten, OWKS, Schlüsselverwaltung, Statistiken und Lagedarstellung sind nicht implementiert. Die PDF-Aussagen sind kein Nachweis für eine bestimmte Installation, Lizenz oder AMCore-Kompatibilität.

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

Die Prüfkommandos in `README.md` mit dem festgelegten SDK 10.0.404 erneut ausführen, sobald es verfügbar ist. Für Windows stehen Installer-/Upgradeprüfung, frisches Benutzerkonto, 100/150/200-%-DPI, Mehrmonitorbetrieb und manuelle Sichtprüfung aus. Migration `Down` ist bewusst nicht verfügbar, weil ein Rückbau die assetbezogenen Strukturjournal-Einträge verlieren würde.

Als nächster nachprüfbarer Funktionsschritt folgt der Maßnahmenplan als versionierte Zustandsmaschine mit Fristen, Eskalation und Wiederanlauf. `FEATURE_MATRIX.md` trennt den nachweisbaren AMCore-Stand von den in den PDFs beschriebenen, noch offenen Modulen.

Danach den nächsten Abschnitt aus ROADMAP.md umsetzen. Die Feature-Matrix trennt den implementierten Kern von geplanten Erweiterungen und offenen Herstellerbelegen.

## Korrekturen auf codex

Basis develop c92f6b8. Der Alarmstapel enthält offene und in Bearbeitung befindliche Vorgänge bis zum Abschluss. Die Zähler beziehen sich auf den gesamten DB-Bestand. Der Windows-Smoke führt den Vorgang von der Kontoeinrichtung bis zum Abschluss nach Neustart aus. Stabile Releases verlangen einen Tag-Commit in der Historie von main.
