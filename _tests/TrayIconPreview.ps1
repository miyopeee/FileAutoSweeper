# トレイアイコンの状態表示のプレビューを作る（UTF-8 BOM 付きで保存すること）
#   -Ico を渡すと、その ico を埋め込んだ場合の見え方。渡さなければ ico がないビルドの見え方（代わりの絵）
#   出力: _tests\tray_preview.png（左から 通常／試運転／警告／一時停止／一時停止＋警告）
param([string]$Ico, [string]$Out)
$ErrorActionPreference = 'Stop'
$t = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Split-Path -Parent $t
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $t 'TrayIconPreview.exe'
if (-not $Out) { $Out = Join-Path $t 'tray_preview.png' }

$args2 = @()
if ($Ico) { $args2 = @("/resource:$Ico,FileAutoSweeper.ico") }
& $csc /nologo /codepage:65001 /target:exe /out:$exe /r:System.Drawing.dll @args2 `
    (Join-Path $t 'TrayIconPreview.cs') (Join-Path $proj 'src\IconArt.cs') (Join-Path $proj 'src\Logger.cs')
if ($LASTEXITCODE -ne 0) { throw "ビルド失敗 (exit $LASTEXITCODE)" }
& $exe $Out
