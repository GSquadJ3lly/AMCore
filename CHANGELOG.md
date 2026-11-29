# Änderungen

## Unveröffentlicht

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
