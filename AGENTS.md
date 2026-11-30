# Arbeiten an AMCore

Im vorhandenen Checkout arbeiten. Cloud-Aufgaben laufen bereits isoliert. Einen zusätzlichen Worktree ausschließlich auf ausdrücklichen Wunsch anlegen. Deutsch ist die Bedien- und Dokumentationssprache.

Vor Änderungen PROJECT_STATE.md, ARCHITECTURE.md und den betreffenden Matrixeintrag lesen. Den nächsten ausführbaren Bedienablauf aus ROADMAP.md wählen. Projektstand, Testnachweise und bekannte Einschränkungen im selben Pull Request aktualisieren.

Domain und Application bleiben unabhängig von WPF und EF Core. Änderungen am Persistenzschema benötigen eine versionierte Migration und Wiederanlauftests gegen bisherige Daten. Zustell-ID, Alarm, Quittierung und Journal sind fachlich miteinander verknüpft. Schreibfehler müssen den Bediener erreichen. Simulator und reale Anlagenkommunikation als separate Vertrauensbereiche behandeln.

Entwicklungsupdates in dieser Zusammenarbeit auf Development pushen. stable ist der Freigabebranch. Keine Zugangsdaten, echten Anlagendaten oder Kundengrundrisse einchecken. Paketversionen und Lockdateien gemeinsam pflegen. Prüfkommandos stehen in README.md. Aussagen zum Windows-Lauf nur mit tatsächlichem Windows-Nachweis treffen. Herstellerfunktionen nur mit Quelle, Version und Fundstelle als verifiziert bezeichnen.
