# File AutoSweeper ビルドスクリプト（UTF-8 BOM 付きで保存すること）
# Windows 同梱の csc（.NET Framework 4.x）で FileAutoSweeper.exe を作る
#   既定の出力先は bin\。常駐中の exe は上書きできないので、試験用には -OutDir で別の場所へ出す
#   exe のアイコンは Resources\FileAutoSweeper.ico
param([string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = if ($OutDir) { $OutDir } else { 'bin' }
# 相対パスはプロジェクト直下から数える（csc は PowerShell の現在位置ではなくプロセスの作業フォルダで解決するため、絶対パスにして渡す）
if (-not [IO.Path]::IsPathRooted($out)) { $out = Join-Path $root $out }
New-Item -ItemType Directory -Force $out | Out-Null

$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$exe = Join-Path $out 'FileAutoSweeper.exe'
$ico = Join-Path $root 'Resources\FileAutoSweeper.ico'
$iconArgs = @()
# /win32icon は exe のアイコン、/resource はトレイの元の絵（IconArt が 16px を読み出す）
if (Test-Path $ico) { $iconArgs = @("/win32icon:$ico", "/resource:$ico,FileAutoSweeper.ico") }
else { Write-Warning "アイコンがないので、アイコンなしでビルドする: $ico" }

# ソースは BOM なし UTF-8 なので /codepage:65001 を必ず付ける（付けないと CP932 で読まれて日本語が化ける）
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /out:$exe @iconArgs /r:System.Windows.Forms.dll /r:System.Drawing.dll $src
if ($LASTEXITCODE -ne 0) { throw "ビルド失敗 (exit $LASTEXITCODE)" }
Write-Output "ビルド成功: $exe"
