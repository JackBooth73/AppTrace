param(
    [Parameter(Mandatory = $true)][string]$AssemblyPath
)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$guard = $assembly.GetType('AppTrace.DeletionGuard', $true)
$cleaner = $assembly.GetType('AppTrace.Cleaner', $true)
$settings = $assembly.GetType('AppTrace.Settings', $true)
$flags = [Reflection.BindingFlags]'Static,Public,NonPublic'
$canDelete = $guard.GetMethod('CanDelete', $flags)
$conflicts = $guard.GetMethod('ConflictsWithProtection', $flags).CreateDelegate([Func[string, bool]])
$rules = $settings.GetField('ProtectPaths', $flags).GetValue($null)
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('AppTraceSafety-' + [guid]::NewGuid().ToString('N'))
$parent = Join-Path $fixture 'parent'
$protected = Join-Path $parent 'protected'
$other = Join-Path $fixture 'other'
New-Item -ItemType Directory -Path $protected, $other -Force | Out-Null
$protectedFile = Join-Path $protected 'keep.txt'
$testFile = Join-Path $other 'remove.txt'
[IO.File]::WriteAllText($protectedFile, 'keep')
[IO.File]::WriteAllText($testFile, 'fixture')
$rules.Clear()
$rules.Add($protected)
$script:passed = 0
function Assert-Check([bool]$condition, [string]$name) {
    if (!$condition) { throw "FAIL: $name" }
    $script:passed++
    Write-Output "PASS: $name"
}
function Invoke-CanDelete([string]$path) {
    $arguments = [object[]]@($path, '')
    return [bool]$canDelete.Invoke($null, $arguments)
}
Assert-Check ($conflicts.Invoke([string]$parent)) 'protected child blocks parent'
Assert-Check ($conflicts.Invoke([string]$protectedFile)) 'protected child blocks descendant'
Assert-Check (!$conflicts.Invoke([string]$other)) 'sibling is not protected'
Assert-Check (!(Invoke-CanDelete $parent)) 'parent deletion denied'
Assert-Check (Invoke-CanDelete $testFile) 'ordinary fixture file allowed'
Assert-Check (!(Invoke-CanDelete ([IO.Path]::GetPathRoot($fixture)))) 'drive root denied'
Assert-Check (!(Invoke-CanDelete (Join-Path $other '..\other\remove.txt'))) 'ambiguous traversal denied'
Assert-Check (!(Invoke-CanDelete (Join-Path $env:WINDIR 'System32'))) 'Windows directory denied'
$link = Join-Path $fixture 'junction'
New-Item -ItemType Junction -Path $link -Target $other | Out-Null
Assert-Check (!(Invoke-CanDelete (Join-Path $link 'remove.txt'))) 'junction ancestor denied'
Assert-Check (!(Invoke-CanDelete $fixture)) 'directory containing junction denied'
$registryRule = $cleaner.GetMethod('IsApplicationRegistryPath', $flags).CreateDelegate([Func[string, bool, bool]])
Assert-Check ($registryRule.Invoke('HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Example', $false)) 'uninstall key allowed'
Assert-Check (!$registryRule.Invoke('HKEY_LOCAL_MACHINE\Software\Microsoft', $false)) 'broad registry key denied'
Assert-Check (!$registryRule.Invoke('HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run', $false)) 'whole Run key denied'
Assert-Check ($registryRule.Invoke('HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run', $true)) 'Run value scope allowed'
$parser = $assembly.GetType('AppTrace.UninstallerCommand', $true).GetMethod('Parse', $flags).CreateDelegate([Func[string, Diagnostics.ProcessStartInfo]])
$msi = Join-Path $env:WINDIR 'System32\msiexec.exe'
$parsed = $parser.Invoke(('"' + $msi + '" /I{00000000-0000-0000-0000-000000000000}'))
Assert-Check ($parsed.FileName -eq $msi -and $parsed.Arguments.StartsWith('/x')) 'MSI command parsed without shell'
$rejected = $false
try { $null = $parser.Invoke(('"' + (Join-Path $env:WINDIR 'System32\cmd.exe') + '" /c echo test')) } catch { $rejected = $true }
Assert-Check $rejected 'command interpreter rejected'
$plan = Join-Path $fixture 'plan.txt'
$result = Join-Path $fixture 'result.txt'
[IO.File]::WriteAllLines($plan, [string[]]@(("F" + [char]9 + $parent), ("F" + [char]9 + $testFile)))
$apply = $cleaner.GetMethod('ApplyPlan', $flags).CreateDelegate([Func[string, string, bool, int]])
$code = $apply.Invoke([string]$plan, [string]$result, $false)
Assert-Check ($code -eq 0) 'fixture plan completed'
Assert-Check ([IO.File]::Exists($protectedFile)) 'protected fixture survives plan'
Assert-Check (!([IO.File]::Exists($testFile))) 'unprotected fixture removed'
$lines = [IO.File]::ReadAllLines($result)
Assert-Check (($lines[0].StartsWith("SKIP" + [char]9 + "F")) -and ($lines[1].StartsWith("OK" + [char]9 + "F"))) 'per-item results accurate'
Write-Output "Passed $script:passed checks. Isolated fixtures retained at $fixture"
