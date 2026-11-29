# Sicherheits- und Einsatzgrenzen

Version 0.1.0 ist ein lokaler Simulationsarbeitsplatz. Für Live-Anlagen, Fernsteuerung oder eine Leitstellenfreigabe liegen keine Nachweise vor. Es gibt keine Herstellerprotokolle, Anlagenschlüssel oder ausgehenden Anlagenverbindungen im Produkt.

Die Vertrauensgrenze ist das lokale Windows-Konto. Der Dateizugriff des Kontos umfasst Datenbank, WAL und Betriebsprotokolle. Der Benutzername im Journal identifiziert die lokale Sitzung. Eine Person mit Schreibzugriff auf die Datenbank kann Datensätze ändern. Das transaktionale Journal dient der Nachvollziehbarkeit innerhalb der Anwendung. Für einen Mehrbenutzerbetrieb fehlen serverseitige Rechteprüfung und unabhängig gesicherte Auditnachweise.

Der Updateclient lädt ausschließlich per HTTPS von github.com und githubusercontent.com und akzeptiert nur Release-Dateien des fest eingebauten Repositorys. Weiterleitungen werden einzeln geprüft. Die Integrität wird über die Datei SHA256SUMS desselben Releases geprüft. Das schützt vor beschädigten Downloads, nicht vor einem kompromittierten Repository oder Release-Konto. Installer und EXE sind unsigniert, eine Signaturprüfung vor dem Start fehlt. Ein Update beendet die Anwendung und sollte nicht bei offenen Alarmen ausgelöst werden.

Meldungen über Schwachstellen zunächst privat an die Repository-Verantwortlichen richten. Zum Nachstellen synthetische Daten und Datenbankkopien verwenden. Schlüssel, Kundeninformationen und private Lagepläne nicht in Commits, öffentliche Tickets, Logs oder Testartefakte aufnehmen. Zum Sichern einer laufenden SQLite-Datenbank ist eine konsistente Online-Sicherung erforderlich. Kopieren nur der Hauptdatei kann WAL-Daten auslassen.

## Prüfauftrag vor Feldeinsatz in Deutschland / EU

| Einsatzbezug | Zu klärender Rahmen | Nachweis vor Freigabe |
|---|---|---|
| Personenbeziehbare Bedienerkennung, Meldehistorie und Gebäudezuordnung | DSGVO, insbesondere Art. 5, 6, 25 und 32 | Verantwortlichen, Zweck, Rechtsgrundlage, Löschfristen, Zugriffskonzept und Wiederherstellung festlegen |
| Arbeitsplatz in einer Alarmempfangsstelle | Anwendbarkeit der DIN EN 50518 mit Betreiber und Prüfstelle klären | Betriebsabläufe, Ausfallbehandlung, Verfügbarkeit und Dokumentationspflichten im konkreten System prüfen |
| Zusammenspiel mit Brandmeldeanlagen | DIN 14675, DIN VDE 0833 und einschlägige Teile der EN 54 anhand der Systemgrenze prüfen | Planer, Hersteller und Betreiber bestimmen zulässige Anzeige-, Übertragungs- und Bedienfunktionen |
| Einbruch-/Überfallmeldungen und Übertragung | Relevante Teile von EN 50131 und EN 50136 sowie vertragliche Vorgaben prüfen | Einstufung, Leitungsüberwachung, Zeitvorgaben und Abnahme für die konkrete Installation klären |
| Softwarelieferung und Aktualisierung | Rollen und Pflichten nach EU-Verordnung 2024/2847 prüfen, sofern das Produkt in Verkehr gebracht wird | Schwachstellenbehandlung, Supportzeitraum, Komponentenverzeichnis, signierte Updates und technische Dokumentation vorbereiten |

Diese Zuordnung ist eine Arbeitsliste für die Fachprüfung. Verbindlichkeit, Normausgaben und Produktgrenzen hängen vom konkreten Einsatz ab. Es gibt keine erklärte Zertifizierung. [DSGVO](https://eur-lex.europa.eu/eli/reg/2016/679/oj) · [Cyber Resilience Act](https://eur-lex.europa.eu/eli/reg/2024/2847/oj)
