# Entwicklungsetappen

| Meilenstein | Stand | Nächste nachprüfbare Abnahme |
|---|---|---|
| 1 · Basis | Architektur, Migration, Build und Windows-Paket implementiert | Windows-CI-Protokoll und lokale Sichtprüfung zum Stand hinterlegen |
| 2 · Arbeitsplatz und Verwaltung | Baum, Navigation, Objektanlage, Umbenennung sowie additiver Strukturexport/-import mit Vorschau umgesetzt (Test- und Windows-Nachweis offen) | Verschieben und Archivieren mit Historienerhalt, danach Bereiche als n:m-Zuordnung |
| 3 · Ereignisse | Lokaler Eingang bis Journal implementiert | Maßnahmenplan mit versionierten Bearbeitungsschritten und Wiederanlauf |
| 4 · Visualisierung | offen | Privaten Testgrundriss laden, Melder verorten, aus Alarm fokussieren |
| 5 · Kommunikation | lokaler Simulator | Adaptervertrag für Empfang, Bestätigung, Wiederholung und Verlustdiagnose gegen Simulator testen |
| 6 · Administration | offen | Rollenprüfung in jedem privilegierten Anwendungsfall, konsistente Sicherung und Restore-Probe |
| 7 · Robustheit | Transaktions-, Konflikt- und Paralleltests vorhanden | Prozessabbruch unter Last, voller Datenträger, Wiederanlauf, definierte Last- und Latenzgrenzen |
| 8 · Auslieferung | Windows- und Tag-Pipeline sowie Updateclient (ungeprüft) implementiert | Native Installations-/Upgradeprüfung inklusive In-App-Update von einem echten Release, signierte Binärdateien und freigegebene Betriebsdokumentation |

Als nächster fachlicher Abschnitt folgt das Verschieben und Archivieren von Objekten mit Erhalt der Historie, danach die Bereichszuordnung. Ein Journal für Strukturänderungen benötigt eine versionierte Migration, weil `Journal.AlarmId` bisher Pflicht ist. Referenzmaterial ist für unabhängige Arbeit am Kern keine Voraussetzung.
