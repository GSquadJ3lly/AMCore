# Änderungen

## 0.3.0

Neuer Operatorarbeitsplatz, manuelle Meldungsaufnahme, Kunden- und Objektpläne, Vorgangsprotokoll und signierte Firmenlizenzen. Archiv und Bereichszuordnung aus Development sind integriert.

## 0.2.0 · Entwicklungsstand

- Neues dunkles Design mit Akzentfarben, Anmeldung und Statusleiste mit Zählern.
- Operatormodul: Anlagenbaum, Alarmstapel mit Filter und Nur-Notfälle, Bearbeitung mit Maßnahmen, Notiz und Verlauf.
- Verwaltung: Arbeitsplatzeinstellungen, versionierte Maßnahmenpläne, Benutzer mit Rollen, Verwaltungsjournal und SQLite-Online-Sicherung.
- Migration `20261129000200_Operations` erweitert bestehende Datenbanken, `Journal.AlarmId` wird optional.

## Unveröffentlicht

- Update-System: Register **Update** prüft GitHub-Releases, lädt den Installer, prüft die SHA-256-Summe und installiert still mit Neustart der Anwendung. Der Installer startet die Anwendung nach `/Relaunch=1` neu.
- Strukturaustausch: Export der Objekthierarchie als versioniertes JSON, geprüfte Vorschau und additive Übernahme in einer Transaktion (Register **Struktur-Austausch**).
- Bereiche: n:m-Zuordnung mit Anlegen, Umbenennen, Löschen, Mitgliederliste sowie Zuordnen/Entfernen und auditierbaren Journalereignissen.
- Strukturaustausch v2: Bereichsnamen werden pro Objekt exportiert und additiv importiert; vorhandene Beziehungen bleiben bestehen, v1-Dateien bleiben lesbar.
- SQLite-Migration `20261129000300_Areas`: globale Bereiche und eindeutige Objektzuordnungen; Schreib- und Journalfehler rollen gemeinsam zurück.
- JSON-Parser: doppelte Eigenschaften im Root-Objekt werden abgelehnt.
- Objektverwaltung: typgerechtes Verschieben, Unterbaum-Archivierung und Wiederherstellung mit Asset-Journal, Pfadprotokoll und erhaltener Alarmhistorie.
- SQLite-Migration `20261129000200_AssetLifecycle`: Archivgruppen, assetbezogene Journaleinträge und Erhalt von Beständen aus Schema v1.
- Desktop: fehlenden `System.IO`-Import ergänzt; Verschiebeziel ist mit einem zugänglichen Namen versehen; Archivregister und Strukturaktionen im Journal ergänzt.
- Prüfung: 41 Integrationstests und nativer Windows-Smoke-Test für Verschieben, Archiv/Wiederherstellung, Bereiche, Neustart und Quittierung erfolgreich.

## 0.1.0 · Entwicklungsstand

- Erste native WPF-Arbeitsstation mit Anlagenbaum und mehreren Bedienbereichen.
- Persistente siebenstufige Objektstruktur, Anlage und Umbenennung.
- Sechs simulierte Meldungsarten, prioritärer Meldungseingang, Quittierung, Historie und Journal.
- Versionierte SQLite-Struktur, Erkennung doppelter Zustellungen und transaktionale Bearbeitung.
- .NET-10-Build, Kerntests, Windows-Bedienprüfung, Installer und Tag-Workflow eingerichtet.
