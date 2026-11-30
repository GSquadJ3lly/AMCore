# Architekturentscheidungen · 0.1.0

Die Bedienoberfläche nutzt native Modulmenüs und eine Aktionsleiste für den selektierten Vorgang. Für Bedienereingänge gilt der speziellste hinterlegte Plan zum Eingangszeitpunkt. Authentifizierung und offline signierte Kundennutzung sind getrennt.

## Lokaler Arbeitsplatz

WPF auf .NET 10 verwendet das native Fluent-Dunkelthema. Ein MVVM-Arbeitsplatz bündelt Baum, Meldungseingang, Objektverwaltung, Bereiche, Archiv, Simulator, Historie und Journal. Die Oberflächenbefehle laufen über CommunityToolkit.Mvvm. Die Datenspeicherung läuft auf Hintergrundthreads, während die Oberflächenbefehle serialisiert sind. Die Auswahl bleibt beim Navigieren zwischen den Registern erhalten. Statische Beschriftungen sind in einem austauschbaren ResourceDictionary gebündelt. Weitere Übersetzungsarbeit ist in KNOWN_ISSUES.md erfasst.

| Projekt | Verantwortung | Abhängigkeiten im Produkt |
|---|---|---|
| Domain | Unveränderliche fachliche Daten, Knotentypen, erlaubte Unterebene | – |
| Application | Vertrag IStation für Struktur, Bereiche, Verschieben/Archivieren, Eingang, Quittierung und Abfrage | Domain |
| Infrastructure | SQLite-Datei, EF-Core-Kontext pro Operation, Migration und Transaktionen | Application |
| Simulator | Lokale Zustell-ID, UTC-Quellzeit und typisierte Meldung | Domain |
| Desktop | Composition Root, DI, Serilog, MVVM, Navigation, WPF-Fenster | Infrastructure, Simulator |
| Tests | xUnit-Integrationstests mit temporären echten SQLite-Dateien | Infrastructure, Simulator |
| Setup | Inno Setup für benutzerbezogene Installation | veröffentlichte Desktop-EXE |

Visualisierung, Kommunikationsdienst, Plugin-SDK, Rechteverwaltung und Reporting erhalten eigene Projekte, sobald ihre erste Funktion integriert wird. Aktuell gehört der Prozess mitsamt lokaler Datenbank dem angemeldeten Windows-Benutzer.

## Speicherung und Wiederanlauf

Die initiale versionierte EF-Migration erstellt Assets, Alarms und Journal. Migration `20261129000200_AssetLifecycle` ergänzt `Assets.ArchiveRootId`, `Journal.AssetId` und `Journal.Details`; `Journal.AlarmId` wird nullable. Migration `20261129000300_Areas` legt `Areas` und die n:m-Tabelle `AreaAssignments` mit eindeutigen Fremdschlüsseln an. Die Fremdschlüsselprüfung ist je Verbindung aktiv, die Datei arbeitet im WAL-Modus. Der Anlagenbaum erzwingt fachlich eine Richtung vom Kunden zum Melder. Namen aktiver Geschwister sind eindeutig (SQLite NOCASE); archivierte Einträge sind davon ausgenommen. Bereichsnamen sind global eindeutig (SQLite NOCASE). Historische Alarmquellen tragen eine Kopie des damaligen Objektpfads.

`Move` erlaubt nur typgerechte Ziel-Eltern und erhält IDs, Kinderbeziehungen sowie Alarm-Snapshots. Der Eintrag im Journal enthält den alten und neuen Pfad. `Archive` archiviert einen aktiven Teilbaum über `ArchiveRootId`, ohne Zeilen, Alarmdaten oder Beziehungen zu löschen; neue Meldungen, Anlage und Umbenennung am archivierten Objekt werden abgelehnt. `Restore` hebt nur die angegebene Archivgruppe auf, verlangt ein aktives Elternobjekt und lässt vorab archivierte Untergruppen archiviert. Konflikte mit einem aktiven gleichnamigen Geschwister verhindern die Wiederherstellung und werden an die Oberfläche weitergegeben. Archiv-/Move-/Restore-Journaleinträge stehen mit `AssetId` und Details unabhängig von einem Alarm.

Der Migrationstest erzeugt einen Bestand im Schema v1, migriert ihn bis zum aktuellen Schema und prüft Assets, Alarme und Journal nach wiederholter Initialisierung. Ein `Down`-Pfad ist absichtlich gesperrt: Ein Rückbau könnte Struktur- und Bereichsaktionen ohne Alarmbezug nicht verlustfrei darstellen.

Der Simulator übergibt eine Zustell-ID, Quell-ID, Meldungsart und Zeitpunkt. Eine SQLite-Schreibtransaktion prüft auf wiederholte Zustellung, schreibt Meldung und Journaleintrag und bestätigt den Eingang erst nach Commit. Bei identischer Wiederholung wird die bestehende Alarm-ID zurückgegeben. Abweichender Inhalt zur gleichen ID löst einen Fehler aus. Die Quittierung prüft den Zustand innerhalb der Schreibtransaktion. Ein erneuter Aufruf ändert weder Erstbearbeiter noch Journal. UTC-Zeitstempel sind als Unix-Millisekunden gespeichert und werden in der lokalen Zeitzone angezeigt.

Die Datenbank speichert alle angenommenen Meldungen. Eine transportseitige Eingangsqueue für fremde Geräte, Empfangsbestätigung auf Leitungsebene und Wiederholung unbestätigter Nachrichten sind spätere Integrationsaufgaben. Im Simulator erzeugt die Bedienaktion genau eine Meldung. Schlägt das Speichern fehl, zeigt der Arbeitsplatz den Fehler und protokolliert ihn.

Offene Alarme sind nach Priorität und innerhalb gleicher Priorität nach absteigender ID sortiert. Historie und Journal verwenden die Einfügereihenfolge. Cursorabfragen laden jeweils bis zu 100 weitere Datensätze. F5 kehrt zum aktuellen Kopf der Liste zurück. Die erste Version ist für einen einzelnen Arbeitsplatz ausgelegt.

## Strukturaustausch

Das Format `amcore-structure` (Version 2) ist ein verschachtelter Baum aus `kind`, `name`, optionalen `children` und optionalen Bereichsnamen `areas`; Version 1 bleibt lesbar. Der Typ muss zur Tiefe passen, Namen werden wie in der Datenbank geprüft (Trimmen, 1 bis 100 druckbare Zeichen, ASCII-NOCASE eindeutig je Ebene), unbekannte Felder, doppelte Root-Felder und doppelte Bereichsnamen werden abgelehnt. Parser und Abgleichlogik (`StructureFile`, `StructurePlanner`) liegen in Application und kennen weder WPF noch EF Core. Die Vorschau berechnet den Plan gegen den aktuellen Bestand ohne Schreibzugriff. `ImportStructure` berechnet den Plan erneut innerhalb der Schreibtransaktion, legt je Ebene fehlende Objekte an und gleicht Bereiche additiv ab: Namen werden case-insensitiv wiederverwendet, vorhandene Beziehungen bleiben bestehen. Vorhandene Objekte behalten ihre ID. Ein Fehler inklusive Journalfehler verwirft Objekte, Bereiche, Zuordnungen und Journalereignisse gemeinsam. Die Oberfläche zeigt ihn an.

## Bereiche

Bereiche sind eigenständige benannte Datensätze, denen aktive Objekte in einer n:m-Beziehung zugeordnet werden. Anlage, Umbenennung, Löschung sowie Zuordnen/Entfernen schreiben nachvollziehbare Journaleinträge; Löschungen journalisieren zusätzlich entfernte Objektbeziehungen. Archivierte Objekte dürfen keine neuen Zuordnungen erhalten, bestehende Beziehungen bleiben beim Archivieren/Wiederherstellen erhalten. Die UI bietet Bereichspflege und eine objektpfadbasierte Mitgliederliste. Dieses lokale Modell bildet weder Rollen/Berechtigungen noch verifizierte DLS4000-Sicherungsbereichs-Semantik ab.

## Update

`UpdateService` in Application nutzt nur `HttpClient` und kennt weder WPF noch Prozesse. Die Oberfläche (`UpdateViewModel`) startet den Installer und beendet die Anwendung. Ablauf: neuestes nicht vorläufiges Release abfragen, Version vergleichen, Installer und `SHA256SUMS` laden, SHA-256 während des Schreibens berechnen und erst nach Übereinstimmung unter dem Zielnamen ablegen, vor dem Start erneut prüfen. Hosts, Repository-Pfad, Größen und Weiterleitungen sind begrenzt. Updates gelten nur für die per Setup installierte Kopie unter `%LOCALAPPDATA%\Programs\AMCore`. Der Installer ersetzt die EXE, die Betriebsdaten bleiben getrennt.

## Lieferweg

Windows-CI stellt gesperrte Paketversionen wieder her, baut die Lösung, testet die Kernlogik und installiert die eigenständige EXE mit dem neu erzeugten Installer. Ein separater UI-Automation-Test bedient diese Installation und prüft den Prozessneustart. Nur der Tag-Job verfügt über Schreibrechte für Releases.
