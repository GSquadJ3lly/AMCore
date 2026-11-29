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
    $button = Wait-For {
        $element = Find-Control $window $Name ([Windows.Automation.ControlType]::Button)
        if ($element -and $element.Current.IsEnabled) { $element }
    } $Name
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
    Press 'Systemeinstellungen'
    $systemWindow = Wait-For {
        Find-Control ([Windows.Automation.AutomationElement]::RootElement) ('AMCore ' + [char]0xB7 + ' Systemeinstellungen') ([Windows.Automation.ControlType]::Window)
    } 'Systemfenster'
    $null = Wait-For { Find-Control $systemWindow 'GitHub-Zugriffstoken' ([Windows.Automation.ControlType]::Edit) } 'GitHub-Zugang'
    $systemWindow.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close()
    Click-Tab 'Objektverwaltung'
    $edit = Wait-For { Find-Control $window 'Objektname' ([Windows.Automation.ControlType]::Edit) } 'Eingabefeld'
    $edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Pruefwerk')
    Press 'Kunde anlegen'
    $node = Wait-For { Find-Control $window 'Pruefwerk' ([Windows.Automation.ControlType]::TreeItem) } 'Gespeichertes Objekt'
    $node.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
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
    Write-Output 'Windows-Smoke bestanden: Objekt, Simulation, Wiederanlauf, Quittierung.'
} finally {
    if ($proc -and -not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    $env:AMCORE_DATA_DIR = $previousData
}
