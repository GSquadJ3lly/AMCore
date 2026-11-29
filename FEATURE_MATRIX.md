# Funktionsabgleich DLS4000

## Quellenstand

Die folgenden Belege sind die vom Auftraggeber bereitgestellten Hersteller-PDFs. Die Kennung in der Spalte „Dokument“ stammt aus dem Dateinamen bzw. Titelblatt; Seitenzahlen bezeichnen die Fundstelle im jeweiligen PDF. Das belegt nur, was in diesen Unterlagen beschrieben wird – nicht Verfügbarkeit in einer bestimmten Lizenz, Verhalten einer installierten Version, Kompatibilität mit AMCore oder eine Herstellerfreigabe. Die Varianten mit `(1)` werden als separat gelieferte Dateien geführt und nicht als zusätzliche Produktversion ausgegeben.

| Dokument | Dokumentkennung | Fundstelle |
|---|---|---|
| `Produktbroschuere_DLS4000_01-00.pdf` | 01-00 | S. 2–4 |
| `DLS4000_10.pdf`; `DLS4000_10 (1).pdf` | 10 | S. 1–2 |
| `DLS4000_Statistik_09.pdf` | 09 | S. 1–2 |
| `DLS4000_Schluesselverwaltung_02.pdf` | 02 | S. 1–2 |
| `DLS4000_OWKS_01.pdf` | 01 | S. 1–2 |
| `DLS4000_Massnahmenplaene_07.pdf`; `DLS4000_Massnahmenplaene_07 (1).pdf` | 07 | S. 1–2 |
| `DLS4000_Mandanten_04.pdf` | 04 | S. 1–2 |
| `MCC4000_Produktinfoblatt_00-04.pdf` | 00-04 | S. 1–2 |

## Funktionsumfang und AMCore-Stand

| Herstellerfunktion / Arbeitsablauf | Quelle und Fundstelle | AMCore-Stand | Nachweis bzw. offene Arbeit |
|---|---|---|---|
| Arbeitsplatz für Gefahrenmanagement, Alarmbearbeitung und mehrere Funktionsmodule | DLS4000-Broschüre 01-00, S. 2–4; DLS4000_10, S. 1–2 | Teilweise: lokale WPF-Simulation mit Baum, Alarmdesk, Historie, Journal und Simulator | Keine produktionsfähige Leitstelle, kein Modul-/Lizenzmodell; manuelle Windows-Sicht- und Einsatzprüfung offen |
| Kunden-, Standort-, Gebäude- und Anlagenstammdaten mit stabiler Melderzuordnung | DLS4000-Broschüre 01-00, S. 2–4; DLS4000_10, S. 1–2 | Teilweise: sieben typisierte Ebenen, Import/Export, Move und Archiv mit Historienerhalt | Ansprechpartner, technische Merkmale, Verträge, Melderdetails und viele weitere Stammdaten fehlen |
| Bereiche und Sicherungsbereiche als fachliche Gruppierung | DLS4000_10, S. 1–2 | Teilweise: lokale Bereiche als n:m-Zuordnung, verwaltbar im Register und in Strukturdatei v2 importier-/exportierbar | Migration, case-insensitive Wiederverwendung, additive Zuordnung und Journal sind getestet; Sicherungsbereichs-Semantik, Rechte und Herstellerkompatibilität bleiben offen |
| Maßnahmenplan-Bibliotheken, alarmbezogene Pläne, zeit-/zustandsabhängige Schritte, Kontaktabläufe und Eskalation | DLS4000_Massnahmenplaene_07, S. 1–2 | Offen | Versionierte Zustandsmaschine, Fristen, Wiederanlauf und Fehlerfälle spezifizieren und testen |
| Empfangsfenster mit Alarmpriorität, Quelle, Bearbeitungszustand und nachvollziehbarem Quellpfad | DLS4000-Broschüre 01-00, S. 2–4; DLS4000_10, S. 1–2 | Teilweise: sechs simulierte Meldungsarten, vier Prioritäten, Quittierung und Pfad-Snapshot | Keine realen Eingangsprotokolle, Filter-/Detailansichten und Betriebszustände einer Anlage |
| MCC4000-Meldungsweiterleitung bzw. Benachrichtigung über unterstützte Kanäle | MCC4000_Produktinfoblatt_00-04, S. 1–2 | Offen | Kein MCC4000-Dienst, keine SMS-/E-Mail-/Sprachzustellung, Vorlagen, Zustellstatus oder sichere Schnittstelle |
| OWKS: mobile/operative Auftragsbearbeitung, Rückmeldungen und zeitkritische Kontrollen | DLS4000_OWKS_01, S. 1–2 | Offen | Kein mobiler Client, Disposition, Rückmeldekanal, Totmann-/Panikablauf oder VdS-Konformitätsnachweis |
| Schlüsselverwaltung mit Ausgabe, Rücknahme, Fristen und überfälliger Rückmeldung | DLS4000_Schluesselverwaltung_02, S. 1–2 | Offen | Kein Schlüsselbestand, Berechtigtenmodell, Fristüberwachung oder Alarmworkflow |
| Mandanten- und Kundentrennung an gemeinsam genutzten Arbeitsplätzen | DLS4000_Mandanten_04, S. 1–2 | Offen | Kein Mandantenmodell, keine datenbezogene Autorisierung oder Isolationstests |
| Statistiken und Auswertungen für Betriebs-/Bearbeitungsdaten | DLS4000_Statistik_09, S. 1–2 | Offen | Kein Berichtsdienst, Kennzahlenmodell, Export, Zeitfilter oder fachliche Validierung |
| Empfangsgeräte, Kommunikationswege, Verbindungsüberwachung und Wiederholung | DLS4000-Broschüre 01-00, S. 2–4; DLS4000_10, S. 1–2 | Offen; nur lokale Simulation vorhanden | Keine Geräteadapter, Protokollverifikation, Warteschlange, Heartbeat, Leitungsbestätigung oder echte Anlagentests |
| Lage-/Gebäudepläne, Melderposition und Alarmfokus | DLS4000-Broschüre 01-00, S. 2–4; DLS4000_10, S. 1–2 | Offen | Kein Planimport, Editor, Symbolzustand, Koordinatenmodell oder Datenschutz-/Dateiformatprüfung |
| Betreiberkonten, Rollen, Bedienplatz- und Administrationsfunktionen | DLS4000-Broschüre 01-00, S. 2–4; DLS4000_Mandanten_04, S. 1–2 | Teilweise: OS-Benutzername wird bei Quittierung gespeichert | Keine Authentifizierung, Rollen, Rechteprüfung, zentrale Administration oder manipulationsgeschützte Audit-Kette |
| Journal, Wiederanlauf, Sicherung und Wiederherstellung | DLS4000_10, S. 1–2 | Teilweise: lokales SQLite-Journal, Migration v1→v2, Wiederanlauftests | Kein unveränderlicher Audit-Speicher, Backup-/Restore-Verfahren, Hochverfügbarkeit oder qualifizierte Wiederherstellungsprobe |

## Bewertungsregeln

„Umgesetzt“ gilt nur für konkret implementierte AMCore-Funktionen mit bestandenem Test. „Teilweise“ bedeutet, dass ein lokaler Kern existiert, aber der Herstellerablauf nicht vollständig abgedeckt ist. Keine Zeile belegt Funktionsgleichheit, Zertifizierung oder Austauschbarkeit mit DLS4000/MCC4000. Herstellerprotokolle und -funktionen dürfen erst nach Prüfung gegen Produkt, tatsächlich installierte Version, Dokumentfundstelle und zugelassene Nutzung als verifiziert bezeichnet werden. Keine echten Anlagendaten, Kundengrundrisse oder Zugangsdaten in Tests oder Repository aufnehmen.
