# AMCore Leitstelle

Native Windows-Arbeitsstation 0.3.0 für die dokumentierte Bearbeitung manuell eingegangener Meldungen. Den Installer im Windows-Artefakt **AMCore-win-x64** öffnen. Entwicklung erfolgt auf **Development**, stabile Freigaben auf **stable**.

## Erster Vorgang

1. Unter **Benutzersitzung → Konto einrichten** das erste Konto einrichten und anmelden.
2. **Stammdaten → Objektverwaltung** öffnen und einen Kunden samt Objekt anlegen. Unter **System → Verwaltung** für eine Meldungsart einen Plan erfassen. Optional auf den im Objektverzeichnis gewählten Kunden oder Standort begrenzen.
3. **Meldungsaufnahme** (F2) öffnen, Quelle wählen, Kanal, Art und Originalmeldung erfassen.
4. **Operatormodul** (F3) öffnen. Die Meldung im Stapel auswählen und **Bearbeitung übernehmen**. Schritte bearbeiten, Notizen dokumentieren, dann mit Abschlussvermerk abschließen. **Ereignisjournal** (F4) zeigt die übergreifende Chronologie.
5. Über **Stammdaten** sind Archiv, Sicherungsbereiche und Strukturaustausch erreichbar. Betriebsdaten liegen in `%LOCALAPPDATA%\AMCore`.

[Firmenlizenz ausstellen und aktivieren](FIRMENLIZENZ.md) · [DLS4000-Referenzabgleich](OPERATOR_REFERENZ.md)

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

- `stable` enthält nur den stabilen, geprüften Stand. Änderungen kommen ausschließlich per Merge Request aus `Development`. Release-Tags `vMAJOR.MINOR.PATCH` werden nur auf `stable` gesetzt.
- `Development` ist der laufende Entwicklungsstand. Feature-Branches (`feature/...`) gehen per Merge Request nach `Development`.
- Freigabe: Ist `Development` gebaut, getestet und unter Windows geprüft, folgt ein Merge Request `Development` nach `stable`. Einen eigenen Tag auf `Development` für eine Vorabfreigabe erlaubt der Workflow ebenfalls. Beide Branches bleiben dauerhaft bestehen und werden nicht nach dem Merge gelöscht.
- Direkte Commits auf `stable` und `Development` vermeiden. Beide Branches in GitLab als geschützt konfigurieren.

## Releases

Die Version in `Directory.Build.props` nach Semantic Versioning pflegen und Änderungen im Changelog festhalten. Ein Tag der Form `vMAJOR.MINOR.PATCH` auf dem freigegebenen Commit stößt den Windows-Build an. Als Release-Notiz dient der Abschnitt dieser Version im [Changelog](CHANGELOG.md). Bei übereinstimmender Version und erfolgreichem Test erstellt die Pipeline ein GitHub Release mit Einzel-EXE, Inno-Setup-Installer und SHA-256-Prüfsummen. Ein normaler Feature-Build veröffentlicht ausschließlich Actions-Artefakte.

## Updates

Unter **Update** prüft AMCore die GitHub-Releases von `GSquadJ3lly/AMCore`. Ist eine neuere Version vorhanden, lädt **Update installieren** den Installer, vergleicht die SHA-256-Prüfsumme aus `SHA256SUMS` und startet die Installation still. AMCore beendet sich dabei und startet danach neu. Betriebsdaten unter `%LOCALAPPDATA%\AMCore` bleiben erhalten. Voraussetzungen: AMCore wurde einmal mit dem Setup installiert, das Release ist öffentlich lesbar, und die Version in `Directory.Build.props` wurde vor dem Tag erhöht. Eine nicht installierte EXE aktualisiert sich nicht selbst. Ohne veröffentlichtes Release meldet die Prüfung 404. Die [Releases-Seite](https://github.com/GSquadJ3lly/AMCore/releases) zeigt den Stand.

[Projektstand](PROJECT_STATE.md) · [Architektur](ARCHITECTURE.md) · [Funktionsmatrix](FEATURE_MATRIX.md) · [Integrationen](INTEGRATION_MATRIX.md) · [Betriebsgrenzen](SECURITY.md)

## Erstanmeldung und Betrieb

Kontonamen und Kennwort (mindestens acht Zeichen) oben eintragen. Unter **Konto einrichten** das Kennwort bestätigen und **Kennwort festlegen** wählen. Danach **Anmelden**. Ein vorhandenes kennwortloses Konto kann nur vom gleichnamigen Windows-Benutzer eingerichtet werden. Andere kennwortlose Altkonten sind gesperrt. Individuelle Altinstallationen vor dem Upgrade sichern und den Zugang mit einer Kopie überprüfen.
