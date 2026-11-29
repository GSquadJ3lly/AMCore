# Architekturentscheidungen · 0.1.0

## Main-Updatekanal ab 0.2.0

GitHub Actions veröffentlicht nach dem Windows-Bedientest bei Push auf main das ZIP-Artefakt AMCore-Update-x64. Die Desktop-App vertraut GitHub und den Schreibberechtigten des Repositorys. Der Updater verlangt einen Nachfolgecommit, den zugehörigen erfolgreichen Windows-Pushlauf im selben Repository, ein gültiges unexpired Artefakt und den SHA-256-Abgleich mit der GitHub-API. Das ZIP darf genau eine passend benannte Setup-Datei enthalten. Die bestehende Installation bleibt beim Abbruch eines Downloads nutzbar. Das OS startet das interaktive Setup nach Bestätigung.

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

## Lieferweg

Windows-CI stellt gesperrte Paketversionen wieder her, baut die Lösung, testet die Kernlogik und installiert die eigenständige EXE mit dem neu erzeugten Installer. Ein separater UI-Automation-Test bedient diese Installation und prüft den Prozessneustart. Nur der Tag-Job verfügt über Schreibrechte für Releases.
