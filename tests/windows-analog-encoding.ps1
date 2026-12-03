param([string] $Executable)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom($Executable)
$method = $assembly.GetType('Plc', $true).GetMethod('EncodeAnalog', [Reflection.BindingFlags]'Static,NonPublic')
if ($null -eq $method) { throw 'EncodeAnalog not found' }
foreach ($row in @(@{a=0;b=0;hex='00-00-00-00'}, @{a=13824;b=20736;hex='36-00-51-00'}, @{a=27648;b=27648;hex='6C-00-6C-00'})) {
    $actual = [BitConverter]::ToString([byte[]]$method.Invoke($null, [object[]]@([int]$row.a,[int]$row.b)))
    if ($actual -ne $row.hex) { throw "Encoding mismatch: $actual" }
}
foreach ($bad in @(-1,27649)) {
    $rejected = $false
    try { $null = $method.Invoke($null, [object[]]@([int]$bad,[int]0)) }
    catch {
        if ($_.Exception.InnerException -is [ArgumentOutOfRangeException] -or $_.Exception.InnerException.InnerException -is [ArgumentOutOfRangeException]) { $rejected = $true }
        else { throw }
    }
    if (!$rejected) { throw "Out-of-range value accepted: $bad" }
}
Write-Output 'Compiled C# EncodeAnalog: three byte vectors, two invalid values passed (no Siemens SDK).'
