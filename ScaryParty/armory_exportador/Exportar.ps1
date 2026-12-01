param([string]$ProjectRoot = '', [string]$Blender = '')
$ErrorActionPreference = 'Stop'
$Here = $PSScriptRoot
function IsUnityRoot([string]$p) {
    return (Test-Path -LiteralPath (Join-Path $p 'Assets\Piaaria')) -and (Test-Path -LiteralPath (Join-Path $p 'ProjectSettings\ProjectVersion.txt'))
}
function FindUnityRoot([string]$p) {
    $p = $p.Trim().Trim('"')
    if (!$p -or !(Test-Path -LiteralPath $p -PathType Container)) { return $null }
    $p = (Resolve-Path -LiteralPath $p).Path
    foreach ($candidate in @($p, (Join-Path $p 'ScaryParty'), (Join-Path $p 'ScaryParty\ScaryParty'))) {
        if (IsUnityRoot $candidate) { return $candidate }
    }
    if ((Split-Path -Leaf $p) -eq 'Assets') {
        $parent = Split-Path -Parent $p
        if (IsUnityRoot $parent) { return $parent }
    }
    return $null
}
if (!$ProjectRoot) { $ProjectRoot = Read-Host 'Cole a pasta do repositorio ScaryParty ou da Unity (Assets / ProjectSettings)' }
$Unity = FindUnityRoot $ProjectRoot
if (!$Unity) { throw 'Nao encontrei Assets\Piaaria e ProjectSettings. Informe a pasta do repositorio ou a pasta Unity interna.' }
if (!$Blender) {
    $cmd = Get-Command blender.exe -ErrorAction SilentlyContinue
    if ($cmd) { $Blender = $cmd.Source }
    else {
        $install = Join-Path $env:ProgramFiles 'Blender Foundation'
        if (Test-Path -LiteralPath $install) {
            $candidate = Get-ChildItem -LiteralPath $install -Filter blender.exe -File -Recurse -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($candidate) { $Blender = $candidate.FullName }
        }
    }
}
if (!$Blender) { $Blender = Read-Host 'Cole o caminho do blender.exe (Blender 5.x recomendado)' }
$Blender = $Blender.Trim().Trim('"')
if (!(Test-Path -LiteralPath $Blender -PathType Leaf)) { throw 'blender.exe nao localizado.' }
$Destination = Join-Path $Unity 'Assets\Piaaria\Art\Combat\Imported'
$Stage = Join-Path ([System.IO.Path]::GetTempPath()) ('Armory_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $Stage | Out-Null
try {
    Write-Host "Unity: $Unity"
    Write-Host "Blender: $Blender"
    & $Blender --background --factory-startup --python-exit-code 1 --python (Join-Path $Here 'exportar.py') -- (Join-Path $Here 'fontes') $Stage
    if ($LASTEXITCODE -ne 0) { throw "Blender falhou ($LASTEXITCODE). Nada foi copiado para a Unity." }
    $expected = @('Armory','Pistol','Shotgun','Club','Pistol_Fire','Shotgun_Fire','Club_Attack')
    foreach ($name in $expected) { if (!(Test-Path -LiteralPath (Join-Path $Stage ($name + '.fbx')))) { throw "FBX ausente: $name" } }
    New-Item -ItemType Directory -Force -Path $Destination | Out-Null
    foreach ($name in $expected) { Copy-Item -LiteralPath (Join-Path $Stage ($name + '.fbx')) -Destination $Destination -Force }
    Copy-Item -LiteralPath (Join-Path $Stage 'Armory_Export_Report.json') -Destination $Destination -Force
    Write-Host 'Exportacao concluida. Na Unity abra Tools > Scary Party > Armas > Armory Studio > Instalar / atualizar animacoes.' -ForegroundColor Green
} finally { Remove-Item -LiteralPath $Stage -Recurse -Force -ErrorAction SilentlyContinue }
