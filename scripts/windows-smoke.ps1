param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

function Wait-For([scriptblock]$Probe, [string]$Description) {
    $deadline = [DateTime]::UtcNow.AddSeconds(40)
    do {
        $value = & $Probe
        if ($value) { return $value }
        Start-Sleep -Milliseconds 180
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timeout: $Description"
}

function Find-Control($Root, [string]$Name, $Type) {
    $nameMatch = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name)
    $typeMatch = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, $Type)
    $filter = [Windows.Automation.AndCondition]::new($nameMatch, $typeMatch)
    return $Root.FindFirst([Windows.Automation.TreeScope]::Descendants, $filter)
}

function Click-Tab([string]$Name) {
    $tab = Wait-For { Find-Control $window $Name ([Windows.Automation.ControlType]::TabItem) } $Name
    $tab.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

function Press([string]$Name) {
    try {
        $button = Wait-For {
            $element = Find-Control $window $Name ([Windows.Automation.ControlType]::Button)
            if ($element -and $element.Current.IsEnabled) { $element }
        } $Name
    } catch {
        $element = Find-Control $window $Name ([Windows.Automation.ControlType]::Button)
        if ($element) { throw "Schaltfläche '$Name' ist deaktiviert." }
        $type = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
        $buttons = $window.FindAll([Windows.Automation.TreeScope]::Descendants, $type)
        $names = for ($index = 0; $index -lt $buttons.Count; $index++) { $buttons[$index].Current.Name }
        throw "Schaltfläche '$Name' fehlt; sichtbar: $($names -join ', ')"
    }
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Open-Station {
    $script:proc = Start-Process -FilePath $Executable -PassThru
    $script:window = Wait-For {
        $proc.Refresh()
        if ($proc.HasExited) { throw "AMCore exit $($proc.ExitCode)" }
        if ($proc.MainWindowHandle -ne 0) {
            $candidate = [Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
            if ($candidate.Current.Name -like 'AMCore*Leitstelle') { $candidate }
        }
    } 'WPF-Hauptfenster'
}

function Close-Station {
    $null = $proc.CloseMainWindow()
    if (-not $proc.WaitForExit(15000)) { throw 'Hauptfenster schliesst nicht' }
    if ($proc.ExitCode -ne 0) { throw "Exit $($proc.ExitCode)" }
}

$previousData = $env:AMCORE_DATA_DIR
$env:AMCORE_DATA_DIR = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
try {
    Open-Station
    Click-Tab 'Objektverwaltung'
    $edit = Wait-For { Find-Control $window 'Objektname' ([Windows.Automation.ControlType]::Edit) } 'Eingabefeld'
    $edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Pruefwerk')
    Press 'Kunde anlegen'
    $node = Wait-For { Find-Control $window 'Pruefwerk' ([Windows.Automation.ControlType]::TreeItem) } 'Gespeichertes Objekt'
    $node.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Standort')
    Press 'Unterobjekt anlegen'
    $site = Wait-For { Find-Control $window 'Standort' ([Windows.Automation.ControlType]::TreeItem) } 'Standort'
    $edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Zielkunde')
    Press 'Kunde anlegen'
    $null = Wait-For { Find-Control $window 'Zielkunde' ([Windows.Automation.ControlType]::TreeItem) } 'Zielkunde'
    $original = Wait-For { Find-Control $window 'Pruefwerk' ([Windows.Automation.ControlType]::TreeItem) } 'Ursprünglicher Kunde'
    $original.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $site = Wait-For { Find-Control $window 'Standort' ([Windows.Automation.ControlType]::TreeItem) } 'Standort nach Aktualisierung'
    $site.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Click-Tab 'Objektverwaltung'
    $destination = Wait-For {
        $type = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ComboBox)
        $controls = $window.FindAll([Windows.Automation.TreeScope]::Descendants, $type)
        if ($controls.Count -gt 0) { $controls[0] }
    } 'Verschiebeziel'
    $destination.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $destinationItem = Wait-For {
        Find-Control $destination 'Zielkunde' ([Windows.Automation.ControlType]::ListItem)
    } 'Zielkunde im Verschiebeziel'
    $destinationItem.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Press 'Verschieben'
    $null = Wait-For { Find-Control $window 'Standort verschoben nach Zielkunde.' ([Windows.Automation.ControlType]::Text) } 'Verschieben'
    Press 'Archivieren'
    $null = Wait-For { Find-Control $window 'Standort archiviert: Standort' ([Windows.Automation.ControlType]::Text) } 'Archivieren'
    Click-Tab 'Archiv'
    $archived = Wait-For {
        $type = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::DataItem)
        $rows = $window.FindAll([Windows.Automation.TreeScope]::Descendants, $type)
        if ($rows.Count -gt 0) { $rows[0] }
    } 'Archivierter Standort'
    $archived.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Press 'Wiederherstellen'
    $null = Wait-For { Find-Control $window 'Standort wiederhergestellt: Standort' ([Windows.Automation.ControlType]::Text) } 'Wiederherstellen'
    $node = Wait-For { Find-Control $window 'Pruefwerk' ([Windows.Automation.ControlType]::TreeItem) } 'Ursprünglicher Kunde'
    $node.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Click-Tab 'Bereiche'
    $areaEdit = Wait-For { Find-Control $window 'Bereichsname' ([Windows.Automation.ControlType]::Edit) } 'Bereichsname'
    $areaEdit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Einsatz')
    Press 'Bereich anlegen'
    Press ('Ausgew' + [char]0xE4 + 'hltem Objekt zuordnen')
    $null = Wait-For { Find-Control $window 'Bereich Einsatz dem Objekt Pruefwerk zugeordnet.' ([Windows.Automation.ControlType]::Text) } 'Bereichszuordnung'
    $assignment = Wait-For {
        $type = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::DataItem)
        $rows = $window.FindAll([Windows.Automation.TreeScope]::Descendants, $type)
        if ($rows.Count -gt 0) { $rows[0] }
    } 'Bereichsmitglied'
    $assignment.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Press 'Zuordnung entfernen'
    $null = Wait-For { Find-Control $window 'Bereichszuordnung entfernt: Pruefwerk' ([Windows.Automation.ControlType]::Text) } 'Bereichszuordnung entfernen'
    Click-Tab 'Anlagensimulator'
    Press ('Meldung ausl' + [char]0xF6 + 'sen')
    $null = Wait-For { Find-Control $window 'Offene Meldungen: 1' ([Windows.Automation.ControlType]::Text) } 'Gespeicherte Meldung'
    Close-Station
    Open-Station
    $null = Wait-For { Find-Control $window 'Offene Meldungen: 1' ([Windows.Automation.ControlType]::Text) } 'Wiederanlauf'
    $row = Wait-For {
        $filter = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::DataItem)
        $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $filter)
    } 'Offene Meldung'
    $row.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Press 'Quittieren'
    $null = Wait-For { Find-Control $window 'Offene Meldungen: 0' ([Windows.Automation.ControlType]::Text) } 'Quittierung'
    Click-Tab 'Ereignisjournal'
    Close-Station
    Write-Output 'Windows-Smoke bestanden: Objekt, Verschieben, Archiv/Wiederherstellung, Bereiche, Simulation, Wiederanlauf, Quittierung.'
} finally {
    if ($proc -and -not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    $env:AMCORE_DATA_DIR = $previousData
}
