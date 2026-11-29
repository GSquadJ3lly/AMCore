# AMCore Leitstelle

Native Windows-Arbeitsstation für das Gefahrenmanagement. Version 0.1.0 bildet einen lokalen Simulationsarbeitsplatz ab: Strukturimport/-export, typgerechtes Verschieben, Archiv/Wiederherstellung, Bereiche und simulierte Meldungen. DLS4000-Produktmodule und reale Anlagenkommunikation sind noch nicht vollständig umgesetzt; Details und Nachweisstand stehen in [FEATURE_MATRIX.md](FEATURE_MATRIX.md).

## Auf Windows starten

Die Windows-Pipeline stellt nach erfolgreich abgeschlossenem Bedienungstest das Artefakt **AMCore-win-x64** bereit. Die EXE unter `win-x64` lässt sich direkt starten. Das Setup unter `installer` installiert dieselbe EXE pro Benutzer und legt den Startmenüeintrag **AMCore Leitstelle** an. Zielplattform ist Windows x64 mit Desktop. Die Veröffentlichung enthält die .NET-Laufzeit.

1. Unter **Objektverwaltung** einen Namen eingeben und **Kunde anlegen** wählen.
2. Im Anlagenbaum den Kunden auswählen. Für jede gewünschte Unterebene einen Namen eingeben und **Unterobjekt anlegen** wählen. Die nächste zulässige Ebene wird angezeigt.
3. Eine Quelle im Baum auswählen. Unter **Anlagensimulator** eine Meldungsart wählen und **Meldung auslösen** drücken.
4. Im **Meldungseingang** die Zeile auswählen und **Quittieren** drücken. **Alarmhistorie** zeigt den Eingang mit aktuellem Bearbeitungsstand. **Ereignisjournal** enthält Eingang und Quittierung als getrennte Einträge.
5. Nach dem Schließen und erneuten Starten stehen dieselben Daten bereit. F5 lädt den aktuellen Meldungsbestand. **Weitere laden** liest die nächste Seite ein.
6. Unter **Struktur-Austausch** die Objektstruktur als JSON-Datei exportieren. Eine Strukturdatei zuerst mit **Datei prüfen** laden. Der Prüfbericht nennt neue und vorhandene Objekte oder alle Fehler. **Import übernehmen** legt danach nur die fehlenden Objekte an und gleicht Bereichszuordnungen additiv in einer Transaktion ab. Export ist Version 2; Version-1-Dateien bleiben lesbar.
7. Unter **Objektverwaltung** einen Standort auswählen, ein zulässiges neues übergeordnetes Objekt wählen und **Verschieben** ausführen. Der alte Alarmquellpfad bleibt erhalten; der Vorgang schreibt alte und neue Pfade ins Journal.
8. Mit **Archivieren** wird der ausgewählte aktive Knoten samt bisher aktiver Unterobjekte archiviert. Im Register **Archiv** die oberste Archivgruppe auswählen und **Wiederherstellen** wählen. Bestehende Alarmhistorie bleibt erhalten; archivierte Quellen nehmen keine neuen Meldungen an.
9. Unter **Bereiche** einen Bereich anlegen und im Anlagenbaum ein aktives Objekt auswählen. Den Bereich wählen und **Ausgewähltem Objekt zuordnen** drücken. Die Mitgliederliste zeigt Objektpfade; eine ausgewählte Zuordnung lässt sich entfernen. Bereichsanlage, Änderungen und Beziehungen werden im Ereignisjournal festgehalten.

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

## Releases

Die Version in `Directory.Build.props` nach Semantic Versioning pflegen und Änderungen im Changelog festhalten. Ein Tag der Form `vMAJOR.MINOR.PATCH` auf dem freigegebenen Commit stößt den Windows-Build an. Bei übereinstimmender Version und erfolgreichem Test erstellt die Pipeline ein GitHub Release mit Einzel-EXE, Inno-Setup-Installer und SHA-256-Prüfsummen. Ein normaler Feature-Build veröffentlicht ausschließlich Actions-Artefakte.

[Projektstand](PROJECT_STATE.md) · [Architektur](ARCHITECTURE.md) · [Funktionsmatrix](FEATURE_MATRIX.md) · [Integrationen](INTEGRATION_MATRIX.md) · [Betriebsgrenzen](SECURITY.md)
