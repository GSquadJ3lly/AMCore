# Änderungen

## Unveröffentlicht

- Update-System: Register **Update** prüft GitHub-Releases, lädt den Installer, prüft die SHA-256-Summe und installiert still mit Neustart der Anwendung. Der Installer startet die Anwendung nach `/Relaunch=1` neu.
- Strukturaustausch: Export der Objekthierarchie als versioniertes JSON, geprüfte Vorschau und additive Übernahme in einer Transaktion (Register **Struktur-Austausch**).

## 0.1.0 · Entwicklungsstand

- Erste native WPF-Arbeitsstation mit Anlagenbaum und fünf Bedienbereichen.
- Persistente siebenstufige Objektstruktur, Anlage und Umbenennung.
- Sechs simulierte Meldungsarten, prioritärer Meldungseingang, Quittierung, Historie und Journal.
- Versionierte SQLite-Struktur, Erkennung doppelter Zustellungen und transaktionale Bearbeitung.
- .NET-10-Build, Kerntests, Windows-Bedienprüfung, Installer und Tag-Workflow eingerichtet.
