# Übergabe · 0.1.0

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

## Wiederaufnahme

Die Prüfkommandos in `README.md` mit dem festgelegten SDK 10.0.404 erneut ausführen, sobald es verfügbar ist. Für Windows stehen Installer-/Upgradeprüfung, frisches Benutzerkonto, 100/150/200-%-DPI, Mehrmonitorbetrieb und manuelle Sichtprüfung aus. Migration `Down` ist bewusst nicht verfügbar, weil ein Rückbau die assetbezogenen Strukturjournal-Einträge verlieren würde.

Als nächster nachprüfbarer Funktionsschritt folgt der Maßnahmenplan als versionierte Zustandsmaschine mit Fristen, Eskalation und Wiederanlauf. `FEATURE_MATRIX.md` trennt den nachweisbaren AMCore-Stand von den in den PDFs beschriebenen, noch offenen Modulen.
