# Funktionsabgleich

Quellenstand: Der Projektauftrag benennt DLS4000 als primäre und AM/Win als ergänzende Referenz. Im bereitgestellten Material fehlen Handbücher, Versionsstände, Schnittstellenspezifikationen und autorisierte Bedienmitschnitte. Die folgenden Arbeitsabläufe sind Anforderungen und eigene Produktentscheidungen. Für beide Originalprodukte bleibt der Funktionsnachweis je Zeile offen. Ein Geschwindigkeits-, Bedien- oder Funktionsvorsprung gegenüber einem Original wurde bisher nicht gemessen.

| Zu untersuchende Originalfunktion | Beschreibung des Arbeitsablaufs | Technische Anforderung | AMCore-Implementierung | Angestrebte Verbesserung (Vergleich offen) | Stand AMCore | Prüfung AMCore |
|---|---|---|---|---|---|---|
| Kunden, Standorte, Gebäude | Stammdaten nach Standort auffinden | Typisierte Elternbeziehung | Baum und Neuanlage | zulässige Unterebene wird angezeigt | umgesetzt | Hierarchietest |
| Anlage, Zentrale, Gruppen, Einzelmelder | Meldequelle identifizieren | stabile IDs, Fremdschlüssel | vier weitere Knotentypen und Umbenennung | Quelle bleibt historisch lesbar | umgesetzt | Hierarchie- und Wiederanlauftests |
| Bereiche, Sicherungsbereiche | Melder über Strukturgrenzen gruppieren | n:m-Zuordnung, Rechte | separate Bereichszuordnung | Mehrfachzuordnung ohne Baumduplikate | offen | ausstehend |
| Konfiguration, Import und Export | Struktur zwischen Arbeitsplätzen übertragen | Versionsformat, Konfliktprüfung | validierter Import in einer Transaktion | Vorschau vor Übernahme | geplant | ausstehend |
| Alarmeingang | Brand, Einbruch, Überfall, Technik, Störung und Sabotage unterscheiden | kanonischer Ereignistyp, Quellzeit | sechs Meldungsarten mit vier Prioritäten | Quittierliste nach Dringlichkeit | Simulator umgesetzt | sechs Testfälle plus Sortierung |
| Alarmbearbeitung | Meldung erkennen und quittieren | Bedieneridentität, Transaktion | Erstquittierung mit Zeit und Benutzer | erneute Quittierung bleibt wirkungslos | umgesetzt | Parallel- und Wiederanlauftests |
| Journal und Historie | Ereignisfolge nach Objektumbau nachvollziehen | persistente IDs, Pfadkopie bei Eingang | getrennte Listen mit Folgeseiten | frühere Bezeichnung bleibt nachvollziehbar | umgesetzt | Pfad-, Cursor- und Rollbacktests |
| Maßnahmenpläne und Eskalation | Bearbeitungsschritte und Fristen nachhalten | Planversion, persistenter Timer | Maßnahmeninstanz pro Alarm | Wiederanlauf erhält offene Fristen | offen | ausstehend |
| Akustik | Meldungen nach Priorität hörbar machen | Audioausgabe und lokales Profil | quittierbare Signalisierung | prüfbare Geräteauswahl | offen | ausstehend |
| Zustandsabfragen, Schalten, Wartung | Befehl an berechtigte Quelle richten | Rechte, Zustandsmodell, Rückmeldung | zuerst lokaler Befehlssimulator | explizite Trennung von Anfrage und Bestätigung | offen | keine realen Befehle |
| Lagepläne und Editor | Melder auf Gebäude und Geschoss verorten | Bild-/SVG-Import, Koordinaten, sichere Parser | Planmodell mit Symbolbibliothek, Drag & Drop | Editor mit prüfbaren Zuordnungen | offen | ausstehend |
| Alarmfokus und Navigation im Plan | Quelle im Grundriss finden | Symbolzustand, Zoom, Pan | Kopplung Meldung–Melder–Plan | Fokus ohne Verlust der Alarmauswahl | offen | ausstehend |
| Arbeitsplatz und Layouts | Parallelansichten für Bediener | DPI-fähige Layouts, Fokus und Tastatur | WPF-Baum mit Splitter, fünf Registern, Tastenkürzeln | kompakter Wechsel zwischen Quelle und Meldung | Arbeitsplatznavigation, Auswahlkontext und Journalzugriff umgesetzt; Docking, Mehrmonitorprofile und Vollbild offen | Cross-Build; Windows-Sichtprüfung offen |
| Verbindungsüberwachung | TCP-/Seriell-Ausfall erkennen | Heartbeat, Zeitlimits, Backoff | Zustandsautomat je Adapter | Verbindung und Anlagenzustand separat anzeigen | offen | keine Schnittstellendaten |
| Pufferung und Wiederholung | Nach Unterbrechung konsistent weiterarbeiten | Queue, Zustell-ID, Ack nach Commit | Kern prüft doppelte IDs; Transportqueue geplant | wiederholte Zustellung erzeugt keinen zweiten Alarm | Kern umgesetzt | Parallelzustellung und Fehler-Injektion |
| Benutzer und Administration | Konten, Rollen und Betriebswartung | Autorisierung am Anwendungseinstieg | Windows-Benutzer als Bediener erfasst; Rollen geplant | privilegierte Vorgänge gezielt prüfen | teilweise | keine Rollenabnahme |
| Audit, Backup und Wiederherstellung | Bearbeitung und Datenstand sichern | konsistenter Snapshot und Manipulationserkennung | transaktionales Journal, Backupverfahren geplant | Wiederherstellungsprobe je Schema | Journal umgesetzt; Sicherung offen | Rollback getestet; Restore offen |
| Diagnose, Reporting, Update | Fehler untersuchen und Version ausliefern | Protokolle, Datenexport, Paketprüfung | Serilog-Dateien und versionierte Buildpipeline | getrennte Betriebslogs und Fachhistorie | main-Updateclient umgesetzt; Fachberichte offen | Cross-Publish erfolgt |

## Nachweisverfahren

Für jeden Referenzbeleg Produkt, Version, Dokumenttitel, Fundstelle und zulässige Nutzung erfassen. Den realen Ablauf mit Eingangszustand, Bedienhandlungen, Rückmeldungen, Fehlerfällen und Nachwirkung protokollieren. Erst danach den Status der betroffenen Zeile für das jeweilige Original ändern. Protokollbeschreibungen benötigen eigenständige Integrationsnachweise. Im ersten Abgleich haben Meldequellenkonfiguration, Priorisierung, Quittierung und historische Quellauflösung Vorrang.
