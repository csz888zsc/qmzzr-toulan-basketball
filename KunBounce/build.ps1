$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw '需要 Windows 自带的 .NET Framework 4.x C# 编译器。'
}
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'source') -Filter '*.cs' | Select-Object -ExpandProperty FullName
$destination = Join-Path $PSScriptRoot 'KunBounce.exe'
$manifest = Join-Path $PSScriptRoot 'source\app.manifest'
$icon = Join-Path $PSScriptRoot 'source\app.ico'
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/utf8output', "/out:$destination", "/win32manifest:$manifest", '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Xml.dll')
if (Test-Path -LiteralPath $icon) { $options += "/win32icon:$icon" }
$sheet = Join-Path $PSScriptRoot 'assets\chicken-sprites.png'
if (-not (Test-Path -LiteralPath $sheet)) { throw '缺少角色素材 assets\chicken-sprites.png' }
$options += "/resource:$sheet,art.chicken.png"
foreach ($audio in (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'assets\audio') -Filter '*.wav')) {
    $options += "/resource:$($audio.FullName),audio.$($audio.BaseName).wav"
}
& $compiler $options $sources
if ($LASTEXITCODE -ne 0) { throw '构建失败。' }
Write-Output "已生成：$destination"
