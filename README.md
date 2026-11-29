# AMCore Leitstelle

Native Windows-Arbeitsstation für das Gefahrenmanagement. Version 0.1.0 bildet einen lokalen Simulationsarbeitsplatz ab. Objektstruktur, Meldungen und Quittierungen bleiben in SQLite erhalten.

## Auf Windows starten

Die Windows-Pipeline stellt nach erfolgreich abgeschlossenem Bedienungstest das Artefakt **AMCore-win-x64** bereit. Die EXE unter `win-x64` lässt sich direkt starten. Das Setup unter `installer` installiert dieselbe EXE pro Benutzer und legt den Startmenüeintrag **AMCore Leitstelle** an. Zielplattform ist Windows x64 mit Desktop. Die Veröffentlichung enthält die .NET-Laufzeit.

1. Unter **Objektverwaltung** einen Namen eingeben und **Kunde anlegen** wählen.
2. Im Anlagenbaum den Kunden auswählen. Für jede gewünschte Unterebene einen Namen eingeben und **Unterobjekt anlegen** wählen. Die nächste zulässige Ebene wird angezeigt.
3. Eine Quelle im Baum auswählen. Unter **Anlagensimulator** eine Meldungsart wählen und **Meldung auslösen** drücken.
4. Im **Meldungseingang** die Zeile auswählen und **Quittieren** drücken. **Alarmhistorie** zeigt den Eingang mit aktuellem Bearbeitungsstand. **Ereignisjournal** enthält Eingang und Quittierung als getrennte Einträge.
5. Nach dem Schließen und erneuten Starten stehen dieselben Daten bereit. F5 lädt den aktuellen Meldungsbestand. **Weitere laden** liest die nächste Seite ein.
6. Unter **Struktur-Austausch** die Objektstruktur als JSON-Datei exportieren. Eine Strukturdatei zuerst mit **Datei prüfen** laden. Der Prüfbericht nennt neue und vorhandene Objekte oder alle Fehler. **Import übernehmen** legt danach nur die fehlenden Objekte in einer Transaktion an.

Betriebsdaten liegen unter `%LOCALAPPDATA%\AMCore`, das Betriebsprotokoll unter `logs\`. Für einen isolierten Test kann `AMCORE_DATA_DIR` auf ein separates lokales Verzeichnis zeigen. Installations- und Datenverzeichnis sind voneinander getrennt.

## Entwickeln und prüfen

SDK-Version siehe `global.json`. Im Repository auf Windows:

```powershell
dotnet restore AMCore.slnx --locked-mode
dotnet build AMCore.slnx -c Release --no-restore -warnaserror
dotnet test tests/AMCore.Tests -c Release --no-build
dotnet run --project src/AMCore.Desktop
```

In der Linux-Cloud am selben Ort zuerst `bash scripts/install-sdk.sh` und `source scripts/cloud-env.sh` ausführen. Restore, Build und Kerntests verwenden dieselben Befehle. Der WPF-Cross-Build nutzt `EnableWindowsTargeting`.

```sh
dotnet publish src/AMCore.Desktop -c Release --no-restore -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o artifacts/win-x64
```

## Branch-Modell

- `main` enthält nur den stabilen, geprüften Stand. Änderungen kommen ausschließlich per Merge Request aus `develop`. Release-Tags `vMAJOR.MINOR.PATCH` werden nur auf `main` gesetzt.
- `develop` ist der laufende Entwicklungsstand. Feature-Branches (`feature/...`) gehen per Merge Request nach `develop`.
- Freigabe: Ist `develop` gebaut, getestet und unter Windows geprüft, folgt ein Merge Request `develop` nach `main`. Einen eigenen Tag auf `develop` für eine Vorabfreigabe erlaubt der Workflow ebenfalls. Beide Branches bleiben dauerhaft bestehen und werden nicht nach dem Merge gelöscht.
- Direkte Commits auf `main` und `develop` vermeiden. Beide Branches in GitLab als geschützt konfigurieren.

## Releases

Die Version in `Directory.Build.props` nach Semantic Versioning pflegen und Änderungen im Changelog festhalten. Ein Tag der Form `vMAJOR.MINOR.PATCH` auf dem freigegebenen Commit stößt den Windows-Build an. Als Release-Notiz dient der Abschnitt dieser Version im [Changelog](CHANGELOG.md). Bei übereinstimmender Version und erfolgreichem Test erstellt die Pipeline ein GitHub Release mit Einzel-EXE, Inno-Setup-Installer und SHA-256-Prüfsummen. Ein normaler Feature-Build veröffentlicht ausschließlich Actions-Artefakte.

## Updates

Unter **Update** prüft AMCore die GitHub-Releases von `GSquadJ3lly/AMCore`. Ist eine neuere Version vorhanden, lädt **Update installieren** den Installer, vergleicht die SHA-256-Prüfsumme aus `SHA256SUMS` und startet die Installation still. AMCore beendet sich dabei und startet danach neu. Betriebsdaten unter `%LOCALAPPDATA%\AMCore` bleiben erhalten. Voraussetzungen: AMCore wurde einmal mit dem Setup installiert, das Release ist öffentlich lesbar, und die Version in `Directory.Build.props` wurde vor dem Tag erhöht. Eine nicht installierte EXE aktualisiert sich nicht selbst. Ohne veröffentlichtes Release meldet die Prüfung 404. Die [Releases-Seite](https://github.com/GSquadJ3lly/AMCore/releases) zeigt den Stand.

[Projektstand](PROJECT_STATE.md) · [Architektur](ARCHITECTURE.md) · [Funktionsmatrix](FEATURE_MATRIX.md) · [Integrationen](INTEGRATION_MATRIX.md) · [Betriebsgrenzen](SECURITY.md)

## Erstanmeldung und Betrieb

Kontonamen und Kennwort (mindestens acht Zeichen) oben eintragen. Unter **Konto einrichten** das Kennwort bestätigen und **Kennwort festlegen** wählen. Danach **Anmelden**. Ein vorhandenes kennwortloses Konto kann nur vom gleichnamigen Windows-Benutzer eingerichtet werden. Andere kennwortlose Altkonten sind gesperrt. Individuelle Altinstallationen vor dem Upgrade sichern und den Zugang mit einer Kopie überprüfen.
