# Entwicklungsetappen

| Meilenstein | Stand | Nächste nachprüfbare Abnahme |
|---|---|---|
| 1 · Basis | Architektur, Migration, Build und Windows-Paket implementiert | Installer-/Upgradeprüfung, Sicht-/DPI-Abnahme und signierte Binärdateien |
| 2 · Arbeitsplatz und Verwaltung | Baum, Import/Export, typgerechtes Verschieben, Archiv/Wiederherstellung und Bereiche als n:m-Zuordnung mit Import-/Journalregeln umgesetzt; 41 Tests und nativer Windows-Smoke bestanden | Übergang zu Meilenstein 3 · Ereignisse |
| 3 · Ereignisse | Lokaler Simulatoreingang, Quittierung, Historie und Journal implementiert | Maßnahmenplan als versionierte Zustandsmaschine, Fristen, Eskalation und Wiederanlauf |
| 4 · Visualisierung | offen | Privaten Testgrundriss laden, Melder verorten, aus Alarm fokussieren |
| 5 · Kommunikation | lokaler Simulator | Adaptervertrag für Empfang, Bestätigung, Wiederholung und Verlustdiagnose gegen Simulator testen |
| 6 · Administration | offen | Rollenprüfung in jedem privilegierten Anwendungsfall, konsistente Sicherung und Restore-Probe |
| 7 · Robustheit | Transaktions-, Konflikt- und Paralleltests vorhanden | Prozessabbruch unter Last, voller Datenträger, Wiederanlauf, definierte Last- und Latenzgrenzen |
| 8 · Auslieferung | Windows- und Tag-Pipeline implementiert | Native Installations-/Upgradeprüfung, signierte Binärdateien und freigegebene Betriebsdokumentation |

Die Bereichszuordnung ist als lokaler Entwicklungsablauf umgesetzt: n:m-Beziehung, versionierte Migration, additive Importkonfliktregeln und explizite Journalereignisse. Als nächster fachlicher Abschnitt folgen Maßnahmenpläne als versionierte Zustandsmaschine. Die bereitgestellten PDF-Belege sind in `FEATURE_MATRIX.md` verzeichnet; vor produktionskritischer Funktion sind Bedienabläufe, Versionen und Schnittstellen weiterhin gegen die passende Herstellerinstallation zu verifizieren.
