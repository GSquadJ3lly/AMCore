# Entwicklungsetappen

| Meilenstein | Stand | Nächste nachprüfbare Abnahme |
|---|---|---|
| 1 · Basis | Architektur, Migration, Build und Windows-Paket implementiert | Installer-/Upgradeprüfung, Sicht-/DPI-Abnahme und signierte Binärdateien |
| 2 · Arbeitsplatz und Verwaltung | Baum, Import/Export, typgerechtes Verschieben, Archiv/Wiederherstellung und Bereiche als n:m-Zuordnung mit Import-/Journalregeln umgesetzt; 41 Tests und nativer Windows-Smoke bestanden | Übergang zu Meilenstein 3 · Ereignisse |
| 3 · Ereignisse | Lokaler Simulatoreingang, Quittierung, Historie und Journal implementiert | Maßnahmenplan als versionierte Zustandsmaschine, Fristen, Eskalation und Wiederanlauf |

| 1 · Basis | Architektur, Migration, Build und Windows-Paket implementiert | Windows-CI-Protokoll und lokale Sichtprüfung zum Stand hinterlegen |
| 2 · Arbeitsplatz und Verwaltung | Baum, Navigation, Objektanlage, Umbenennung sowie additiver Strukturexport/-import mit Vorschau umgesetzt (Test- und Windows-Nachweis offen) | Verschieben und Archivieren mit Historienerhalt, danach Bereiche als n:m-Zuordnung |
| 3 · Ereignisse | Eingang, Journal, Bearbeitungszustände und versionierte Maßnahmenpläne implementiert (ungeprüft) | Eskalation bei überschrittener Frist und automatische Zuweisung an freie Arbeitsplätze |
| 4 · Visualisierung | offen | Privaten Testgrundriss laden, Melder verorten, aus Alarm fokussieren |
| 5 · Kommunikation | lokaler Simulator | Adaptervertrag für Empfang, Bestätigung, Wiederholung und Verlustdiagnose gegen Simulator testen |
| 6 · Administration | Rollen, Einstellungen, Verwaltungsjournal und Online-Sicherung implementiert (ungeprüft) | Restore-Probe je Schema, zentrale Authentifizierung und manipulationsgeschützte Audit-Kette |
| 7 · Robustheit | Transaktions-, Konflikt- und Paralleltests vorhanden | Prozessabbruch unter Last, voller Datenträger, Wiederanlauf, definierte Last- und Latenzgrenzen |
| 8 · Auslieferung | Windows- und Tag-Pipeline sowie Updateclient (ungeprüft) implementiert | Native Installations-/Upgradeprüfung inklusive In-App-Update von einem echten Release, signierte Binärdateien und freigegebene Betriebsdokumentation |

Die Bereichszuordnung ist als lokaler Entwicklungsablauf umgesetzt: n:m-Beziehung, versionierte Migration, additive Importkonfliktregeln und explizite Journalereignisse. Als nächster fachlicher Abschnitt folgen Maßnahmenpläne als versionierte Zustandsmaschine. Die bereitgestellten PDF-Belege sind in `FEATURE_MATRIX.md` verzeichnet; vor produktionskritischer Funktion sind Bedienabläufe, Versionen und Schnittstellen weiterhin gegen die passende Herstellerinstallation zu verifizieren.

Als nächster fachlicher Abschnitt folgt das Verschieben und Archivieren von Objekten mit Erhalt der Historie, danach die Bereichszuordnung. Aus den Herstellerquellen (2026-11-29) kommen als eigene Anforderungen hinzu: Maßnahmenpläne mit versionierten Schritten, Alarmstapel, zeitliche Überwachung von Scharf-/Unscharf-Status und Routinerufen, Historie über Objekt- und Benutzerdatenänderungen sowie ein Adaptervertrag für Empfangseinrichtungen. Das ändert nichts an der fehlenden Zertifizierung von AMCore. Ein Journal für Strukturänderungen benötigt eine versionierte Migration, weil `Journal.AlarmId` bisher Pflicht ist. Referenzmaterial ist für unabhängige Arbeit am Kern keine Voraussetzung.
