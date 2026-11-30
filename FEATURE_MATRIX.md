# Funktionsabgleich DLS4000

Der aktuelle dokumentgestützte Abgleich der acht verschiedenen Herstellerunterlagen steht in [OPERATOR_REFERENZ.md](OPERATOR_REFERENZ.md).

## Quellenstand

Die folgenden Belege sind die vom Auftraggeber bereitgestellten Hersteller-PDFs. Die Kennung in der Spalte „Dokument“ stammt aus dem Dateinamen bzw. Titelblatt; Seitenzahlen bezeichnen die Fundstelle im jeweiligen PDF. Das belegt nur, was in diesen Unterlagen beschrieben wird – nicht Verfügbarkeit in einer bestimmten Lizenz, Verhalten einer installierten Version, Kompatibilität mit AMCore oder eine Herstellerfreigabe. Die Varianten mit `(1)` werden als separat gelieferte Dateien geführt und nicht als zusätzliche Produktversion ausgegeben.

Quellenstand: Der Projektauftrag benennt DLS4000 als primäre und AM/Win als ergänzende Referenz. Seit 2026-11-29 liegen die öffentlichen Herstellerseiten als Quellen vor (siehe unten). Es fehlen weiterhin Handbücher, Versionsstände, Schnittstellenspezifikationen und autorisierte Bedienmitschnitte. Die folgenden Arbeitsabläufe sind Anforderungen und eigene Produktentscheidungen. Der Funktionsnachweis je Zeile bezieht sich auf die Herstellerangabe, nicht auf einen selbst durchgeführten Bedienablauf. Ein Geschwindigkeits-, Bedien- oder Funktionsvorsprung gegenüber einem Original wurde bisher nicht gemessen.

**Belegte Herstellerangaben (abgerufen 2026-11-29):**

- DLS4000 ([atsonline.de](https://www.atsonline.de/de/sicherheitstechnik/gefahrenmanagement/gefahrenmanagement-system-dls4000/), Abschnitt Übersicht): Empfang und Darstellung von Alarm- und Technikmeldungen für NSL, Alarmdienste und Sicherheitsleitzentralen; Protokoll VdS 2465 von verschiedenen Empfangseinrichtungen; weitere Protokolle SIA, ContactID, Telim sowie SMS und E-Mail; VdS-Anerkennung I 115101; Modul Maßnahmenpläne als Produktinfo. Keine Versionsnummer auf der Seite.
- AM/Win ([insocam.de/produkte](https://www.insocam.de/produkte)): Alarmstapel für zu bearbeitende Alarmfälle; prozessorientierte Maßnahmenpläne; Alarmgenerierung durch zeitliche Überwachung von Scharf-/Unscharf-Status und Routineruf-Intervallen; Anbindung von Schutzobjekt-Kunden, Interventionskräften und Anlagenerrichtern; Videosysteme, Aufzugnotruf und cloudbasierte Empfänger. Keine Versionsnummer auf der Seite.
- AM/Win Zertifizierung ([insocam.de/news](https://www.insocam.de/news/am-win-nach-vds3534-zertifiziert), 2021-09): VdS 3534, Konformität für NSL und DIN EN 50518 AES; Historie über Vertragsobjekt- und Benutzerdatenänderungen als Konfigurationsvoraussetzung; Zeitsynchronität der Rechnerkomponenten als Systemvoraussetzung.

Daraus folgen für AMCore als nächste eigene Funktionen: Maßnahmenpläne mit versionierten Schritten (Roadmap 3), Alarmstapel statt reiner Liste, zeitliche Überwachung von Scharf-/Unscharf-Status und Routinerufen, Historie über Objekt- und Benutzerdatenänderungen und ein Adaptervertrag für Empfangseinrichtungen. Das sind Anforderungen aus den Quellen, keine Implementierungsaussage und keine Zertifizierung von AMCore.

| Zu untersuchende Originalfunktion | Beschreibung des Arbeitsablaufs | Technische Anforderung | AMCore-Implementierung | Angestrebte Verbesserung (Vergleich offen) | Stand AMCore | Prüfung AMCore |
|---|---|---|---|---|---|---|
| Kunden, Standorte, Gebäude | Stammdaten nach Standort auffinden | Typisierte Elternbeziehung | Baum und Neuanlage | zulässige Unterebene wird angezeigt | umgesetzt | Hierarchietest |
| Anlage, Zentrale, Gruppen, Einzelmelder | Meldequelle identifizieren | stabile IDs, Fremdschlüssel | vier weitere Knotentypen und Umbenennung | Quelle bleibt historisch lesbar | umgesetzt | Hierarchie- und Wiederanlauftests |
| Bereiche, Sicherungsbereiche | Melder über Strukturgrenzen gruppieren | n:m-Zuordnung, Rechte | separate Bereichszuordnung | Mehrfachzuordnung ohne Baumduplikate | offen | ausstehend |
| Konfiguration, Import und Export | Struktur zwischen Arbeitsplätzen übertragen | Versionsformat, Konfliktprüfung | validierter, rein additiver Import in einer Transaktion; eigenes JSON-Format, kein Herstellerformat | Vorschau vor Übernahme, gesamte Datei wird bei Fehlern abgelehnt | Hierarchie umgesetzt; Bereiche, Melderdaten und Löschen offen | Tests geschrieben (Roundtrip, Wiederholung, Historie, Rollback, neun Ablehnungsfälle); CI-Lauf und Windows-Sichtprüfung offen |
| Alarmeingang | Brand, Einbruch, Überfall, Technik, Störung und Sabotage unterscheiden | kanonischer Ereignistyp, Quellzeit | sechs Meldungsarten mit vier Prioritäten | Quittierliste nach Dringlichkeit | Simulator umgesetzt | sechs Testfälle plus Sortierung |
| Alarmbearbeitung | Meldung erkennen und quittieren | Bedieneridentität, Transaktion | Erstquittierung mit Zeit und Benutzer | erneute Quittierung bleibt wirkungslos | umgesetzt | Parallel- und Wiederanlauftests |
| Journal und Historie | Ereignisfolge nach Objektumbau nachvollziehen | persistente IDs, Pfadkopie bei Eingang | getrennte Listen mit Folgeseiten | frühere Bezeichnung bleibt nachvollziehbar | umgesetzt | Pfad-, Cursor- und Rollbacktests |
| Maßnahmenpläne und Eskalation | Bearbeitungsschritte und Fristen nachhalten | Planversion, persistenter Timer | Versionierte Pläne je Meldungsart, Schritte mit Frist und Erledigung, Abschluss erst ohne offene Schritte | Wiederanlauf erhält offene Fristen | umgesetzt (ungeprüft); Eskalation und automatische Zuweisung offen | Tests geschrieben; CI-Lauf und Windows-Sichtprüfung offen |
| Akustik | Meldungen nach Priorität hörbar machen | Audioausgabe und lokales Profil | quittierbare Signalisierung | prüfbare Geräteauswahl | offen | ausstehend |
| Zustandsabfragen, Schalten, Wartung | Befehl an berechtigte Quelle richten | Rechte, Zustandsmodell, Rückmeldung | zuerst lokaler Befehlssimulator | explizite Trennung von Anfrage und Bestätigung | offen | keine realen Befehle |
| Lagepläne und Editor | Melder auf Gebäude und Geschoss verorten | Bild-/SVG-Import, Koordinaten, sichere Parser | Planmodell mit Symbolbibliothek, Drag & Drop | Editor mit prüfbaren Zuordnungen | offen | ausstehend |
| Alarmfokus und Navigation im Plan | Quelle im Grundriss finden | Symbolzustand, Zoom, Pan | Kopplung Meldung–Melder–Plan | Fokus ohne Verlust der Alarmauswahl | offen | ausstehend |
| Arbeitsplatz und Layouts | Parallelansichten für Bediener | DPI-fähige Layouts, Fokus und Tastatur | Dreispaltiges Operatormodul mit Alarmstapel und Bearbeitung, Akzentfarben, Anmeldung, acht Register | kompakter Wechsel zwischen Quelle und Meldung | umgesetzt (ungeprüft); Docking, Mehrmonitorprofile und Vollbild offen | Cross-Build; Windows-Sichtprüfung offen |
| Verbindungsüberwachung | TCP-/Seriell-Ausfall erkennen | Heartbeat, Zeitlimits, Backoff | Zustandsautomat je Adapter | Verbindung und Anlagenzustand separat anzeigen | offen | keine Schnittstellendaten |
| Pufferung und Wiederholung | Nach Unterbrechung konsistent weiterarbeiten | Queue, Zustell-ID, Ack nach Commit | Kern prüft doppelte IDs; Transportqueue geplant | wiederholte Zustellung erzeugt keinen zweiten Alarm | Kern umgesetzt | Parallelzustellung und Fehler-Injektion |
| Benutzer und Administration | Konten, Rollen und Betriebswartung | Autorisierung am Anwendungseinstieg | Lokale Konten mit PBKDF2, Rollen Administrator/Operator/Betrachter, Einstellungen, Verwaltungsjournal, Online-Sicherung | privilegierte Vorgänge gezielt prüfen | umgesetzt (ungeprüft); zentrale Authentifizierung und Restore offen | Tests geschrieben; CI-Lauf und Windows-Sichtprüfung offen |
| Audit, Backup und Wiederherstellung | Bearbeitung und Datenstand sichern | konsistenter Snapshot und Manipulationserkennung | transaktionales Journal, Backupverfahren geplant | Wiederherstellungsprobe je Schema | Journal umgesetzt; Sicherung offen | Rollback getestet; Restore offen |
| Diagnose, Reporting, Update | Fehler untersuchen und Version ausliefern | Protokolle, Datenexport, Paketprüfung | Serilog-Dateien und versionierte Buildpipeline | getrennte Betriebslogs und Fachhistorie | teilweise; Updateclient implementiert, ungeprüft auf Windows; Fachberichte offen | Cross-Publish erfolgt; Updatelogik mit simuliertem Server getestet (CI-Lauf offen) |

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

Für jeden Referenzbeleg Produkt, Version, Dokumenttitel, Fundstelle und zulässige Nutzung erfassen. Den realen Ablauf mit Eingangszustand, Bedienhandlungen, Rückmeldungen, Fehlerfällen und Nachwirkung protokollieren. Erst danach den Status der betroffenen Zeile für das jeweilige Original ändern. Protokollbeschreibungen benötigen eigenständige Integrationsnachweise. Im ersten Abgleich haben Meldequellenkonfiguration, Priorisierung, Quittierung und historische Quellauflösung Vorrang.

Die Operatorprüfung auf codex umfasst den Wiederanlauf mit übernommenem Alarm, Pflichtschritte, Abschluss, Kennworteinrichtung und geschützte Strukturänderungen. Fensterberechtigungen werden am Datenzugriff erneut geprüft.
