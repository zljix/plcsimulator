# Starts the packaged WinForms host on the CI desktop. Its window normally receives
# a new loopback URL on every launch. Give the test browser that same URL.
param([string] $Executable, [string] $EndpointFile)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
[System.Windows.Forms.Application]::EnableVisualStyles()

$assembly = [Reflection.Assembly]::LoadFrom($Executable)
$session = [Activator]::CreateInstance($assembly.GetType('AppSession', $true), $true)
try {
    if (!$session.GetType().GetField('IsHost', 'NonPublic,Instance').GetValue($session)) {
        throw 'A panel already owns this Windows test session.'
    }
    $panelType = $assembly.GetType('PanelHost', $true)
    $arguments = [object[]]::new(3)
    $arguments[1] = $session
    $launchType = $assembly.GetType('PanelLaunch', $true)
    $arguments[2] = [Array]::CreateInstance($launchType, 0)
    $panel = $panelType.GetConstructors()[0].Invoke($arguments)
    $origin = $panelType.GetField('origin', 'NonPublic,Instance').GetValue($panel)
    $path = $panelType.GetField('path', 'NonPublic,Instance').GetValue($panel)
    [IO.File]::WriteAllText($EndpointFile, $origin + $path)
    $timer = [System.Windows.Forms.Timer]::new()
    $timer.Interval = 200
    $timer.Add_Tick({ if ([IO.File]::Exists($EndpointFile + '.stop')) { $panel.ExitThread() } })
    $timer.Start()
    try { [System.Windows.Forms.Application]::Run($panel) }
    finally { $timer.Dispose(); $panel.Dispose() }
}
finally { $session.Dispose() }
