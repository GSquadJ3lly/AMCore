# Architekturentscheidungen · 0.1.0

## Lokaler Arbeitsplatz

WPF auf .NET 10 verwendet das native Fluent-Dunkelthema. Ein MVVM-Arbeitsplatz bündelt Baum, Meldungseingang, Objektverwaltung, Simulator, Historie und Journal. Die Oberflächenbefehle laufen über CommunityToolkit.Mvvm. Die Datenspeicherung läuft auf Hintergrundthreads, während die Oberflächenbefehle serialisiert sind. Die Auswahl bleibt beim Navigieren zwischen den Registern erhalten. Statische Beschriftungen sind in einem austauschbaren ResourceDictionary gebündelt. Weitere Übersetzungsarbeit ist in KNOWN_ISSUES.md erfasst.

| Projekt | Verantwortung | Abhängigkeiten im Produkt |
|---|---|---|
| Domain | Unveränderliche fachliche Daten, Knotentypen, erlaubte Unterebene | – |
| Application | Vertrag IStation für Struktur, Eingang, Quittierung und Abfrage | Domain |
| Infrastructure | SQLite-Datei, EF-Core-Kontext pro Operation, Migration und Transaktionen | Application |
| Simulator | Lokale Zustell-ID, UTC-Quellzeit und typisierte Meldung | Domain |
| Desktop | Composition Root, DI, Serilog, MVVM, Navigation, WPF-Fenster | Infrastructure, Simulator |
| Tests | xUnit-Integrationstests mit temporären echten SQLite-Dateien | Infrastructure, Simulator |
| Setup | Inno Setup für benutzerbezogene Installation | veröffentlichte Desktop-EXE |

Visualisierung, Kommunikationsdienst, Plugin-SDK, Rechteverwaltung und Reporting erhalten eigene Projekte, sobald ihre erste Funktion integriert wird. Aktuell gehört der Prozess mitsamt lokaler Datenbank dem angemeldeten Windows-Benutzer.

## Speicherung und Wiederanlauf

Die initiale versionierte EF-Migration erstellt Assets, Alarms und Journal. Die Fremdschlüsselprüfung ist je Verbindung aktiv, die Datei arbeitet im WAL-Modus. Der Anlagenbaum erzwingt fachlich eine Richtung vom Kunden zum Melder. Namen sind je Elternelement eindeutig (SQLite NOCASE). Historische Alarmquellen tragen eine Kopie des damaligen Objektpfads.

Der Simulator übergibt eine Zustell-ID, Quell-ID, Meldungsart und Zeitpunkt. Eine SQLite-Schreibtransaktion prüft auf wiederholte Zustellung, schreibt Meldung und Journaleintrag und bestätigt den Eingang erst nach Commit. Bei identischer Wiederholung wird die bestehende Alarm-ID zurückgegeben. Abweichender Inhalt zur gleichen ID löst einen Fehler aus. Die Quittierung prüft den Zustand innerhalb der Schreibtransaktion. Ein erneuter Aufruf ändert weder Erstbearbeiter noch Journal. UTC-Zeitstempel sind als Unix-Millisekunden gespeichert und werden in der lokalen Zeitzone angezeigt.

Die Datenbank speichert alle angenommenen Meldungen. Eine transportseitige Eingangsqueue für fremde Geräte, Empfangsbestätigung auf Leitungsebene und Wiederholung unbestätigter Nachrichten sind spätere Integrationsaufgaben. Im Simulator erzeugt die Bedienaktion genau eine Meldung. Schlägt das Speichern fehl, zeigt der Arbeitsplatz den Fehler und protokolliert ihn.

Offene Alarme sind nach Priorität und innerhalb gleicher Priorität nach absteigender ID sortiert. Historie und Journal verwenden die Einfügereihenfolge. Cursorabfragen laden jeweils bis zu 100 weitere Datensätze. F5 kehrt zum aktuellen Kopf der Liste zurück. Die erste Version ist für einen einzelnen Arbeitsplatz ausgelegt.

## Strukturaustausch

Das Format `amcore-structure` (Version 1) ist ein verschachtelter Baum aus `kind`, `name` und optionalen `children`. Der Typ muss zur Tiefe passen, Namen werden wie in der Datenbank geprüft (Trimmen, 1 bis 100 druckbare Zeichen, ASCII-NOCASE eindeutig je Ebene), unbekannte Felder werden abgelehnt. Parser und Abgleichlogik (`StructureFile`, `StructurePlanner`) liegen in Application und kennen weder WPF noch EF Core. Die Vorschau berechnet den Plan gegen den aktuellen Bestand ohne Schreibzugriff. `ImportStructure` berechnet den Plan erneut innerhalb der Schreibtransaktion und legt je Ebene alle fehlenden Objekte an. Vorhandene Objekte behalten ihre ID. Dadurch bleiben Quellpfade und Verknüpfungen zu Alarmen und Journal unberührt. Ein Fehler verwirft die gesamte Übernahme. Die Oberfläche zeigt ihn an.

## Updatekanal

GitHub Actions stellt nach dem Windows-Bedientest bei Push auf `main` das Artefakt `AMCore-Update-x64` (Installer) bereit. `MainBranchUpdates` liegt in Infrastructure und kennt weder WPF noch EF Core. Der Client vertraut GitHub und den Schreibberechtigten des Repositorys. Er verlangt einen Nachfolgecommit des installierten Stands, einen erfolgreichen Windows-Pushlauf für genau diesen `main`-Commit im selben Repository, ein nicht abgelaufenes Artefakt und den SHA-256-Abgleich mit der Prüfsumme der GitHub-API. Das ZIP darf genau eine passend benannte Setup-Datei enthalten, deren Version nicht älter als die installierte ist. Ein Abbruch des Downloads lässt die bestehende Installation unverändert. Das Setup startet erst nach Bestätigung des Bedieners. Fehler erscheinen im Systemfenster und im Betriebsprotokoll. Das Token liegt nur im Arbeitsspeicher des offenen Fensters. Der Updatekanal ist von Simulator und Anlagenkommunikation getrennt.

## Lieferweg

Windows-CI stellt gesperrte Paketversionen wieder her, baut die Lösung, testet die Kernlogik und installiert die eigenständige EXE mit dem neu erzeugten Installer. Ein separater UI-Automation-Test bedient diese Installation und prüft den Prozessneustart. Nur der Tag-Job verfügt über Schreibrechte für Releases.
