# Schnittstellen und Nachweisstand

| Integration | Datenrichtung | Implementierung | Autorisierung und Spezifikation | Nachweis / nächster Schritt |
|---|---|---|---|---|
| AMCore.PanelSimulator | Bedienaktion → lokaler Kernel | Signal mit Guid, Objekt-ID, Typ und UTC-Zeit | eigenes Datenmodell; kein Netzwerkzugriff | Zustellung, Duplikat, Parallelität, Konflikt, Journalfehler getestet |
| SQLite | Kernel ↔ lokale Datei | EF Core 10, SQLite-Provider, Schema-Migration und Fremdschlüssel | lokale Rechte des OS-Kontos | Tests öffnen die Datei über neue Kontexte erneut |
| DLS4000 | ungeklärt | keine Verbindung oder Steuerung implementiert | Typ, Version, Freigabe, Transport und Protokoll offen | autorisierte Unterlagen und Testgerät zuordnen |
| AM/Win | ungeklärt | keine Verbindung oder Steuerung implementiert | Version, Importformate und Schnittstellen offen | autorisierte Referenz beschaffen |
| TCP und seriell | künftig Eingang und bestätigte Rückmeldung | offen | Transportart allein definiert kein Geräteprotokoll | Parser mit autorisierten, anonymisierten Testvektoren prüfen |
| PostgreSQL | optional | offen | kein Server erforderlich für Version 0.1 | Transaktionen, Migration und Wiederherstellung separat erproben |
| Windows Service / Plugin-SDK | künftig Kommunikation außerhalb der UI | offen | IPC-Authentifizierung, Adapterrechte und Lebenszyklus festzulegen | Ausfall und Neustart mit lokaler Queue testen |

Vor der ersten realen Integration Geräte- und Schnittstellenversion, erlaubte Operationen, Feldbedeutungen, Zeitlimits, Sequenzen und Fehlerfälle dokumentieren. Lesen und Steuern separat abnehmen. Reale Steuerung erfordert zusätzlich eine berechtigte Sitzung, eindeutige Zielidentität, eine bestätigte Anlagenantwort und Abnahme am freigegebenen Prüfstand.
