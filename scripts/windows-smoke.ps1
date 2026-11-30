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

function Press([string]$Name) {
    $button = Wait-For {
        $element = Find-Control $window $Name ([Windows.Automation.ControlType]::Button)
        if ($element -and $element.Current.IsEnabled) { $element }
    } $Name
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Open-Station {
    $script:logDir = Join-Path $env:AMCORE_DATA_DIR 'logs'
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
function Edit-Value([string]$Name, [string]$Value) {
    $edit = Wait-For { Find-Control $window $Name ([Windows.Automation.ControlType]::Edit) } $Name
    $edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
}

function Wait-Text([string]$Text) {
    $null = Wait-For { Find-Control $window $Text ([Windows.Automation.ControlType]::Text) } $Text
}

function Select-Alarm {
    $row = Wait-For {
        $filter = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::DataItem)
        $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $filter)
    } 'Meldung im Stapel'
    $row.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

if ($env:AMCORE_SMOKE_LICENSE) {
    $null = New-Item -ItemType Directory -Path $env:AMCORE_DATA_DIR -Force
    [IO.File]::WriteAllBytes((Join-Path $env:AMCORE_DATA_DIR 'firma.amlicense'), [Convert]::FromBase64String($env:AMCORE_SMOKE_LICENSE))
}
$testPassword = [Guid]::NewGuid().ToString()
try {
    Open-Station
    Edit-Value 'Kennwort' $testPassword
    $setup = Find-Control $window 'Konto einrichten' ([Windows.Automation.ControlType]::Group)
    $setup.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Edit-Value ('Kennwort best' + [char]0xE4 + 'tigen') $testPassword
    Press 'Kennwort festlegen'
    Wait-Text 'Kennwort eingerichtet. Jetzt anmelden.'
    Press 'Anmelden'
    Wait-Text "Angemeldet als $env:USERNAME."
    Press 'Objektverwaltung'
    Edit-Value 'Objektname' 'Pruefwerk'
    Press 'Kunde anlegen'
    Wait-Text 'Kunde angelegt: Pruefwerk'
    $node = Wait-For { Find-Control $window 'Pruefwerk' ([Windows.Automation.ControlType]::TreeItem) } 'Gespeichertes Objekt'
    $node.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Press 'Meldungsaufnahme'
    Edit-Value 'Originalmeldung' 'Telefonische Meldung aus dem CI-Pruefablauf'
    Press 'Meldung erfassen'
    Wait-Text 'Offen: 1'
    Press 'Operatormodul'
    Select-Alarm
    Press ('Bearbeitung ' + [char]0xFC + 'bernehmen')
    Wait-Text 'In Bearbeitung: 1'
    Close-Station
    Open-Station
    Wait-Text 'In Bearbeitung: 1'
    Edit-Value 'Kennwort' $testPassword
    Press 'Anmelden'
    Wait-Text "Angemeldet als $env:USERNAME."
    Select-Alarm
    if ($env:GITHUB_ACTIONS) {
        $screens = New-Item -ItemType Directory -Force 'artifacts/screens'
        & "$PSScriptRoot/capture-workspace.ps1" -Handle $proc.MainWindowHandle -Output (Join-Path $screens.FullName 'Operatormodul.png')
    }
    Edit-Value 'Notiz' 'Pruefung abgeschlossen'
    Press ('Abschlie' + [char]0xDF + 'en')
    Wait-Text 'In Bearbeitung: 0'
    Press 'Ereignisjournal'
    Close-Station
    Write-Output 'Windows-Smoke bestanden: Einrichtung, Anmeldung, Alarmuebernahme, Wiederanlauf, Abschluss.'
} catch {
    Write-Output "::error::$($_.Exception.Message) (Zeile $($_.InvocationInfo.ScriptLineNumber))"
    throw
} finally {
    if ($proc -and -not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    if (Test-Path $logDir) {
        Get-ChildItem $logDir -Filter '*.log' | ForEach-Object {
            Write-Output "--- Startprotokoll $($_.Name) ---"
            Get-Content $_.FullName -Tail 60
        }
    }
    $env:AMCORE_DATA_DIR = $previousData
}
