# Publica una version nueva en GitHub:  .\publicar.ps1 1.0.1 'Que cambio'
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,[Parameter(Mandatory)][string]$Notas,[switch]$SinSubir)
$ErrorActionPreference='Stop'; $r=$PSScriptRoot; $utf=New-Object Text.UTF8Encoding($false); Set-Location $r
if(git tag -l "v$Version"){ throw "La version $Version ya existe" }
$t=[IO.File]::ReadAllText("$r\RadioAuto.cs"); $n=[regex]::Replace($t,'(const string Version = ")[^"]+',('${1}'+$Version))
[IO.File]::WriteAllText("$r\RadioAuto.cs",$n,$utf)
& "$r\compilar.ps1"; & "$r\empaquetar.ps1"
New-Item -ItemType Directory -Force "$r\descarga" | Out-Null; Copy-Item "$r\RadioSnowRunner.zip" "$r\descarga" -Force
$j=@{version=$Version;notas=$Notas;sha256=(Get-FileHash "$r\descarga\RadioSnowRunner.zip").Hash.ToLower()} | ConvertTo-Json
[IO.File]::WriteAllText("$r\descarga\version.json",$j,$utf)
git add -A; git commit -q -m "Version ${Version}: $Notas"; if($LASTEXITCODE){ throw 'No se pudo guardar' }
git tag "v$Version"
if(-not $SinSubir){ git push -q --atomic origin main "v$Version"; if($LASTEXITCODE){ throw 'No se pudo subir' } }
"Version $Version lista"
