# AMCore Leitstelle

Native Windows-Arbeitsstation für das Gefahrenmanagement. Version 0.2.0 bildet einen lokalen Simulationsarbeitsplatz ab. Objektstruktur, Meldungen und Quittierungen bleiben in SQLite erhalten.

## Auf Windows starten

Die Windows-Pipeline stellt nach erfolgreich abgeschlossenem Bedienungstest das Artefakt **AMCore-win-x64** bereit. Die EXE unter `win-x64` lässt sich direkt starten. Das Setup unter `installer` installiert dieselbe EXE pro Benutzer und legt den Startmenüeintrag **AMCore Leitstelle** an. Zielplattform ist Windows x64 mit Desktop. Die Veröffentlichung enthält die .NET-Laufzeit.

1. Unter **Objektverwaltung** einen Namen eingeben und **Kunde anlegen** wählen.
2. Im Anlagenbaum den Kunden auswählen. Für jede gewünschte Unterebene einen Namen eingeben und **Unterobjekt anlegen** wählen. Die nächste zulässige Ebene wird angezeigt.
3. Eine Quelle im Baum auswählen. Unter **Anlagensimulator** eine Meldungsart wählen und **Meldung auslösen** drücken.
4. Im **Meldungseingang** die Zeile auswählen und **Quittieren** drücken. **Alarmhistorie** zeigt den Eingang mit aktuellem Bearbeitungsstand. **Ereignisjournal** enthält Eingang und Quittierung als getrennte Einträge.
5. Nach dem Schließen und erneuten Starten stehen dieselben Daten bereit. F5 lädt den aktuellen Meldungsbestand. **Weitere laden** liest die nächste Seite ein.

Betriebsdaten liegen unter `%LOCALAPPDATA%\AMCore`, das Betriebsprotokoll unter `logs\`. Für einen isolierten Test kann `AMCORE_DATA_DIR` auf ein separates lokales Verzeichnis zeigen. Installations- und Datenverzeichnis sind voneinander getrennt.

## Systemeinstellungen und Updates

Version 0.1.0 benötigt einmalig den neuen Windows-Installer. Ab 0.2.0 öffnet **System** die Systemeinstellungen. **Update prüfen** vergleicht den installierten Commit mit `main`. Für das private Repository unter GitHub → Settings → Developer settings → Personal access tokens einen Fine-grained Token für **nur AMCore** mit **Contents: Read** und **Actions: Read** erstellen. Im Passwortfeld eingeben. AMCore speichert ihn nur während der geöffneten Einstellungen im Arbeitsspeicher.

Für den aktuellen main-Commit muss der Windows-Push-Build erfolgreich abgeschlossen sein. **Update installieren** lädt das zugehörige Setup, prüft das Paket und fragt vor dem Schließen der Leitstelle nach. Das normale benutzerbezogene Setup übernimmt die Installation. Die bestehende Datenbank liegt separat. Auch ein neuerer Commit mit gleicher Produktversion ist aktualisierbar. Bei Nutzung einer portablen EXE startet das Update die Installation in das reguläre Programmverzeichnis. Danach über das Startmenü öffnen.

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

## Releases

Die Version in `Directory.Build.props` nach Semantic Versioning pflegen und Änderungen im Changelog festhalten. Ein Tag der Form `vMAJOR.MINOR.PATCH` auf dem freigegebenen Commit stößt den Windows-Build an. Bei übereinstimmender Version und erfolgreichem Test erstellt die Pipeline ein GitHub Release mit Einzel-EXE, Inno-Setup-Installer und SHA-256-Prüfsummen. Ein normaler Feature-Build veröffentlicht ausschließlich Actions-Artefakte.

[Projektstand](PROJECT_STATE.md) · [Architektur](ARCHITECTURE.md) · [Funktionsmatrix](FEATURE_MATRIX.md) · [Integrationen](INTEGRATION_MATRIX.md) · [Betriebsgrenzen](SECURITY.md)
