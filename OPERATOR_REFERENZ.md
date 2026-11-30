# Operatormodul · Stand 0.3.0

## Abgleich mit den bereitgestellten Produktunterlagen

Von zehn PDF-Dateien sind zwei Paare bytegleich (Grundblatt und Maßnahmenpläne). Die acht unterschiedlichen Unterlagen beschreiben Produkte und Beispiele. Die nachstehenden Nachweise beziehen sich auf die jeweilige PDF-Seite. Sie sind keine Schnittstellenspezifikationen.

| Herstellerunterlage | Beschriebener Arbeitsablauf | Umsetzung in AMCore |
|---|---|---|
| DLS4000_10, S. 1–2 | Menü und Werkzeugleiste, gruppierter Meldestapel, Auswahl einer Meldung, Objektdaten, Maßnahmen und direkte Vorgangsaktionen | Native Windows-Menüs für System, Ansicht, Stammdaten und Meldungen. Links gruppierte aktive Meldungen; rechts Originaltext, Objektpfad, Zeit, Plan, Protokoll und Aktionsleiste. |
| Produktbroschüre_DLS4000_01-00, S. 2–4 | Empfang, Zuordnung, Operatorbearbeitung und Reporting sind getrennte Aufgaben | Erster nutzbarer Eingang ist die manuelle Dokumentation, etwa eines Telefonanrufs. Kanal und Originaltext bleiben im Vorgang. Automatische Zentralenanbindungen und Wiedervorlage sind offen. |
| DLS4000_Massnahmenplaene_07, S. 1–2 | Maßnahmenpakete für Meldungen, Kunden und Objekte; zugeordnete Schritte und chronologische Protokollierung | Auswahl nach Meldungsart und nächstem passenden Objektvorfahren, anschließend globaler Plan. Planversion und Schritte werden bei manueller Erfassung eingefroren. Zeitabhängige Alternativen und Wahlmaßnahmen sind offen. |
| DLS4000_Mandanten_04, S. 1–2 | Eigene Arbeitsplätze und Datensicht je Mandant | Kundenstruktur und Firmenlizenz sind vorhanden. Eine Trennung von Mandantendaten ist nicht implementiert. |
| DLS4000_Schluesselverwaltung_02, S. 1 | Schlüsselverwaltung und Nachweis der Ausgabe | Eigenständiger späterer Funktionsbereich. |
| DLS4000_OWKS_01, S. 1–2 | Intervention und Rückmeldung über mobile App | Kein OWKS-Adapter vorhanden. |
| DLS4000_Statistik_09, S. 1–2 | Zeitraumbezogene Auswertung von Meldungen und Reaktionszeiten | Journal mit Zeitstempeln vorhanden, Statistikberichte offen. |
| MCC4000_Produktinfoblatt_00-04, S. 1–2 | Automatisierte Benachrichtigung über Kommunikationskanäle | Eingangskanal wird erfasst; kein automatischer Versand. |

Das Protokoll lässt sich über die Anwendung nur ergänzen. Manipulationsschutz gegenüber direktem Datenbankzugriff und eine Abnahme für Leitstellenbetrieb stehen aus. Grafiken, Texte und Programmdateien der Herstellerprodukte sind nicht Bestandteil des Installers.
