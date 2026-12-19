param([ValidateSet("normal","reprise","seul","petit")][string]$Epreuve='normal')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$rep=(Get-Content -Encoding utf8 -LiteralPath 'dist\verification.txt' -Raw).Trim()
if($rep -notmatch '^verification-[a-f0-9]{10}$'){throw 'Répertoire de test'}
$source=Join-Path (Resolve-Path -LiteralPath dist).Path $rep
$test=Join-Path $source $Epreuve
if(Test-Path -LiteralPath $test){throw 'Utiliser un nouveau profil de contrôle'}
New-Item -ItemType Directory -Path $test | Out-Null
Copy-Item (Join-Path $source '*.dll') -Destination $test
Copy-Item -LiteralPath (Join-Path $source 'Interface') -Destination $test -Recurse
Copy-Item -LiteralPath (Join-Path $source 'Sillage-Duo.exe') -Destination $test
$f=Join-Path $test 'Sillage-Duo.exe'
$roles=switch($Epreuve){'normal' { 'serveur','client' } 'reprise' { 'coupure','reprise' } default { $Epreuve }}
$procs=@{}
foreach($role in $roles){$procs[$role]=Start-Process -FilePath $f -WindowStyle Hidden -ArgumentList $role -WorkingDirectory $test -PassThru}
$ok=$true
foreach($role in $roles){
  $p=$procs[$role]
  if(!$p.WaitForExit(97000)){if($p.Path -eq $f){$p.Kill()};throw 'Profils de contrôle bloqués'}
  $journal=Join-Path $test ('essai-'+$role+'.log')
  if(!(Test-Path -LiteralPath $journal)){throw ('Journal manquant '+$role)}
  Get-Content -LiteralPath $journal -Encoding utf8 | Where-Object {$_ -notmatch 'Canal (latence|distant|fini)'} | Select-Object -Last 14
  if($p.ExitCode -ne 0){$ok=$false}
}
if(!$ok){throw 'Interface'}
node valider.mjs $test
if($LASTEXITCODE){throw 'Résultats'}
