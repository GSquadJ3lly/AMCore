# Änderungen

## Unveröffentlicht

- Systemeinstellungen mit Update-Knopf: prüft den GitHub-Zweig `main`, lädt das Installer-Artefakt des erfolgreichen Windows-Laufs, verifiziert SHA-256 und startet das Setup nach Bestätigung.
- Strukturaustausch: Export der Objekthierarchie als versioniertes JSON, geprüfte Vorschau und additive Übernahme in einer Transaktion (Register **Struktur-Austausch**).

## 0.1.0 · Entwicklungsstand

- Erste native WPF-Arbeitsstation mit Anlagenbaum und fünf Bedienbereichen.
- Persistente siebenstufige Objektstruktur, Anlage und Umbenennung.
- Sechs simulierte Meldungsarten, prioritärer Meldungseingang, Quittierung, Historie und Journal.
- Versionierte SQLite-Struktur, Erkennung doppelter Zustellungen und transaktionale Bearbeitung.
- .NET-10-Build, Kerntests, Windows-Bedienprüfung, Installer und Tag-Workflow eingerichtet.
