# Schnittstellen und Nachweisstand

| Integration | Datenrichtung | Implementierung | Autorisierung und Spezifikation | Nachweis / nächster Schritt |
|---|---|---|---|---|
| AMCore.PanelSimulator | Bedienaktion → lokaler Kernel | Signal mit Guid, Objekt-ID, Typ und UTC-Zeit | eigenes Datenmodell; kein Netzwerkzugriff | Zustellung, Duplikat, Parallelität, Konflikt, Journalfehler getestet |
| SQLite | Kernel ↔ lokale Datei | EF Core 10, SQLite-Provider, Schema-Migration und Fremdschlüssel | lokale Rechte des OS-Kontos | Tests öffnen die Datei über neue Kontexte erneut |
| DLS4000 | Herstellerseite belegt Empfang über VdS 2465 sowie SIA, ContactID, Telim, SMS, E-Mail | keine Verbindung oder Steuerung implementiert | Quelle atsonline.de, Abschnitt Übersicht, abgerufen 2026-11-29; keine Versionsnummer; VdS-Anerkennung I 115101 ist Herstellerangabe | autorisierte Protokollspezifikation VdS 2465, Testgerät und Empfangseinrichtung beschaffen |
| AM/Win | Herstellerseite belegt Alarmstapel, Maßnahmenpläne, Scharf-/Unscharf- und Routineruf-Überwachung, Video-/Aufzug-/Cloud-Anbindung | keine Verbindung oder Steuerung implementiert | Quelle insocam.de/produkte, abgerufen 2026-11-29; VdS-3534-Zertifizierung laut Herstellernews 2021-09 | autorisierte Schnittstellen- und Importformatspezifikation beschaffen |
| TCP und seriell | künftig Eingang und bestätigte Rückmeldung | offen | Transportart allein definiert kein Geräteprotokoll; VdS 2465 nutzt RS232 oder TCP/IP je nach Teil | Parser mit autorisierten, anonymisierten Testvektoren prüfen |
| VdS 2465 | Empfangseinrichtung → AMCore | geplant, nicht implementiert | Öffentlich belegt als DLS4000-Eingangsprotokoll; Satzaufbau und Prozedur sind normiert, aber nicht im Repository | Spezifikation VdS 2465 (Teile 1–5) beschaffen, Testvektoren und Quittungsverhalten festlegen |
| SIA / ContactID / Telim | Empfangseinrichtung → AMCore | geplant, nicht implementiert | Öffentlich belegt als weitere DLS4000-Protokolle | Spezifikation und Testvektoren je Protokoll beschaffen |
| SMS / E-Mail | Empfang → AMCore | geplant, nicht implementiert | Öffentlich belegt als DLS4000-Eingangskanäle | Provider, Authentifizierung und Nachrichtenformat festlegen |
| PostgreSQL | optional | offen | kein Server erforderlich für Version 0.1 | Transaktionen, Migration und Wiederherstellung separat erproben |
| Windows Service / Plugin-SDK | künftig Kommunikation außerhalb der UI | offen | IPC-Authentifizierung, Adapterrechte und Lebenszyklus festzulegen | Ausfall und Neustart mit lokaler Queue testen |

Vor der ersten realen Integration Geräte- und Schnittstellenversion, erlaubte Operationen, Feldbedeutungen, Zeitlimits, Sequenzen und Fehlerfälle dokumentieren. Lesen und Steuern separat abnehmen. Reale Steuerung erfordert zusätzlich eine berechtigte Sitzung, eindeutige Zielidentität, eine bestätigte Anlagenantwort und Abnahme am freigegebenen Prüfstand.
