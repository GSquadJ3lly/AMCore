# Bekannte Grenzen

## Updatekanal

GitHub-Zugriff und gültiges, noch nicht abgelaufenes Actions-Artefakt sind für ein Update erforderlich. Die Setup-Datei ist weiterhin ohne Authenticode-Signatur. Nach dem Start kann die heruntergeladene Setup-Datei im benutzerspezifischen Temp-Ordner verbleiben. Die Installation von 0.1.0 auf 0.2.0 erfolgt einmal manuell.

- Die Cloud läuft unter Linux. Nativer Fensterstart, UI Automation, Installer, DPI-Wechsel und Mehrmonitorverhalten benötigen Windows-Nachweise. Eine erzeugte PE-Datei belegt lediglich die Veröffentlichung für Windows.
- Angelegte Objekte lassen sich umbenennen. Verschieben, Löschen und Import/Massenkonfiguration benötigen Regeln zum Erhalt der Historie. Großbestände im Baum und große geladene Journalansichten sind noch nicht vermessen.
- SQLite NOCASE vergleicht ASCII ohne Beachtung der Großschreibung. Eine fachliche Namensnormalisierung für internationale Objektbestände ist offen.
- Single-User-Simulation. Quittierungen tragen das OS-Benutzerkonto. Zentrale Authentifizierung, Rollen, manipulationsgeschützte Audit-Kette, Datensicherung und Wiederherstellung fehlen.
- Der Arbeitsplatz aktualisiert sich unmittelbar nach eigenen Aktionen und manuell mit F5. Eine zweite Station mit laufenden Fremdeingängen ist kein geprüfter Betriebsmodus.
- Deutsch ist vollständig bedienbar. Weitere Sprachpakete müssen auch Enum-Anzeigen, Spaltenüberschriften, Meldungstexte und Zeitformate abdecken.
- Offene Alarme bleiben nach der Quittierung in der Historie. Ein technischer Rückstell- oder Ruhe-Zustand einer echten Anlage wird erst nach verifizierter Rückmeldung modelliert.
- Installer und EXE sind unsigniert. Releasebetrieb benötigt Signierung, Updatestrategie, Wiederherstellungstest und eine qualifizierte Abnahme.
