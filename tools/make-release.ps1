<#
.SYNOPSIS
  File AutoSweeper の配布 zip（FileAutoSweeper_v<版数>.zip）を作る。

.DESCRIPTION
  汎用ツール開発規則 §2（版数）・§4.4（配布物）に沿って、以下を順に行う。
  どれか1つでも満たさなければ、zip を作らずに止める。

    1. src\AppInfo.cs の AppInfo.Version から版数を読む（版数の唯一の置き場）
    2. README.md の版数の囲みと、CHANGELOG.md の先頭の版が、その版数と一致するか検査
    3. 配布用の exe を build.ps1 で obj\release-build\ にビルドする。
       bin\ の exe（常駐中のことがある）には一切触れない
    4. 個人情報の混入チェック
       - exe：ユーザー名・ユーザープロファイル・プロジェクトの絶対パス・.pdb への参照
       - 同梱する文章と公開するソース：上記に加え、綴り違いの名義（公開名義と綴りの違うもの）
       - どちらも、tools\release-forbidden.local.txt（公開しない）に書いた開発機に固有の語
    5. exe の版数・名義・著作権表示、LICENSE の改行（CRLF）と著作権の行を検査
    6. zip を作る（README.md は README_FileAutoSweeper.md に改名）

  このスクリプトは BOM 付き UTF-8 で保存すること（Windows PowerShell 5.1 は BOM の無い
  ファイルを CP932 として読み、日本語が化ける）。

.PARAMETER OutDir
  zip の出力先。省略時はプロジェクト直下の release\。

.PARAMETER Force
  同じ名前の zip が既にあれば上書きする。省略時は止める。

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-release.ps1
#>
[CmdletBinding()]
param(
    [string]$OutDir,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2

$root = Split-Path -Parent $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $root 'release' }
$author = 'miyopeee'

function Fail([string]$msg) {
    Write-Host "[ERROR] $msg" -ForegroundColor Red
    exit 1
}
function Step([string]$msg) { Write-Host "- $msg" }
function ReadUtf8([string]$path) { [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8) }

# ---------------------------------------------------------------
# 1. 版数（AppInfo.Version が唯一の正）
# ---------------------------------------------------------------
$cs = Join-Path $root 'src\AppInfo.cs'
if (-not (Test-Path $cs)) { Fail "src\AppInfo.cs が見つかりません: $cs" }
$m = [regex]::Match((ReadUtf8 $cs), 'public\s+const\s+string\s+Version\s*=\s*"(\d+\.\d+\.\d+)"')
if (-not $m.Success) { Fail 'src\AppInfo.cs から Version（"X.Y.Z"）を読めません' }
$ver = $m.Groups[1].Value
$fileVer = "$ver.0"
Step "版数: $ver（ファイル版数 $fileVer）"

# ---------------------------------------------------------------
# 2. 手書きの版数の照合（README の版数の囲み / CHANGELOG の先頭の版）
# ---------------------------------------------------------------
$readme = Join-Path $root 'README.md'
if (-not (Test-Path $readme)) { Fail 'README.md が見つかりません' }
$boxes = [regex]::Matches((ReadUtf8 $readme), '(?m)^>\s*\*\*(?:Version\s+|v)(\d+(?:\.\d+){2,3})')
if ($boxes.Count -lt 2) { Fail 'README.md に版数の囲み（英日2行: "> **Version X.Y.Z" と "> **vX.Y.Z"）が見つかりません' }
foreach ($b in $boxes) {
    if ($b.Groups[1].Value -ne $ver) { Fail "README.md の版数 $($b.Groups[1].Value) がソースの版数 $ver と一致しません" }
}
Step 'README.md の版数の囲み: 一致'

$changelog = Join-Path $root 'CHANGELOG.md'
if (-not (Test-Path $changelog)) { Fail 'CHANGELOG.md が見つかりません' }
# 見出しの書式: "## vX.Y.Z — YYYY-MM-DD"（— は U+2014）。新しい版が一番上
$first = [regex]::Match((ReadUtf8 $changelog), "(?m)^##\s+v(\d+(?:\.\d+){2,3})\s+\u2014\s+\d{4}-\d{2}-\d{2}")
if (-not $first.Success) { Fail 'CHANGELOG.md に "## vX.Y.Z — YYYY-MM-DD" 形式の見出しがありません' }
if ($first.Groups[1].Value -ne $ver) { Fail "CHANGELOG.md の先頭の版 v$($first.Groups[1].Value) が v$ver ではありません（新しい版を一番上に書く）" }
Step 'CHANGELOG.md の先頭の版: 一致'

$zipPath = Join-Path $OutDir "FileAutoSweeper_v$ver.zip"
if ((Test-Path $zipPath) -and -not $Force) { Fail "既に存在します: $zipPath（上書きするなら -Force）" }

# ---------------------------------------------------------------
# 3. 配布用ビルド（build.ps1 を使う。出力は obj\release-build\ に分ける）
# ---------------------------------------------------------------
$buildDir = Join-Path $root 'obj\release-build'
if (Test-Path $buildDir) { Remove-Item $buildDir -Recurse -Force }
$ico = Join-Path $root 'Resources\FileAutoSweeper.ico'
if (-not (Test-Path $ico)) { Fail "アイコンがありません（なくてもビルドは通るが、配布物には必ず入れる）: $ico" }

Step 'ビルド中（build.ps1）'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'build.ps1') -OutDir $buildDir
if ($LASTEXITCODE -ne 0) { Fail "ビルドに失敗しました（終了コード $LASTEXITCODE）" }
$exe = Join-Path $buildDir 'FileAutoSweeper.exe'
if (-not (Test-Path $exe)) { Fail "ビルド出力に FileAutoSweeper.exe がありません: $exe" }
if (Get-ChildItem $buildDir -Filter *.pdb) { Fail 'ビルド出力に .pdb ができています' }

# ---------------------------------------------------------------
# 同梱するファイル（左: zip 内のパス、区切りは / / 右: 元ファイル）
# ---------------------------------------------------------------
$entries = [ordered]@{
    'FileAutoSweeper.exe'        = $exe
    'README_FileAutoSweeper.md'  = $readme
    'CHANGELOG.md'               = $changelog
    'LICENSE'                    = Join-Path $root 'LICENSE'
}
foreach ($k in $entries.Keys) {
    if (-not (Test-Path $entries[$k])) { Fail "同梱ファイルがありません: $k（$($entries[$k])）" }
}

# ---------------------------------------------------------------
# 4. 個人情報の混入チェック
# ---------------------------------------------------------------
# 検査語（大文字小文字を区別しない）。公開名義と同じ語は正当に入っているので外す。
# 短すぎる語は無関係なバイト列に偶然一致しうるので4文字以上のときだけ調べる。
$forbidden = New-Object System.Collections.Generic.List[string]
$forbidden.Add($root)
$names = @()
if ($env:USERPROFILE) { $forbidden.Add($env:USERPROFILE); $names += (Split-Path -Leaf $env:USERPROFILE) }
if ($env:USERNAME)    { $names += $env:USERNAME }
foreach ($n in ($names | Select-Object -Unique)) {
    if ($n.Length -ge 4 -and $n -ine $author) { $forbidden.Add($n) }
}
# 開発機に固有の語は、公開しない別ファイル tools\release-forbidden.local.txt に1行1語で書く
# （このスクリプト自体は公開するので、検査語をここに直書きすると、それが個人環境の情報になる）。
# 空行と # で始まる行は読み飛ばす。ファイルが無ければ警告だけ出して続ける
$localWords = Join-Path $PSScriptRoot 'release-forbidden.local.txt'
if (Test-Path $localWords) {
    foreach ($line in [IO.File]::ReadAllLines($localWords, [Text.Encoding]::UTF8)) {
        $w = $line.Trim()
        if ($w -and -not $w.StartsWith('#')) { $forbidden.Add($w) }
    }
} else {
    Write-Host "[WARN] $localWords がありません（開発機に固有の語の検査を省略）" -ForegroundColor Yellow
}

function Test-Forbidden([string]$hay, [string]$label) {
    foreach ($s in $forbidden) {
        if ($hay.IndexOf($s, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
            Fail "$label に配布してはいけない文字列が含まれています（$($s.Length) 文字の検査語。ユーザー名・個人のパスのいずれか）"
        }
    }
}

# exe：1バイト単位と UTF-16LE（偶数・奇数境界）の3通りで探す
$bytes = [IO.File]::ReadAllBytes($exe)
$hays = @(
    [Text.Encoding]::GetEncoding(28591).GetString($bytes),
    [Text.Encoding]::Unicode.GetString($bytes),
    [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)
)
foreach ($h in $hays) {
    Test-Forbidden $h 'exe'
    if ($h.IndexOf('.pdb', [StringComparison]::OrdinalIgnoreCase) -ge 0) { Fail 'exe に .pdb への参照が残っています' }
}

# 文章とソース：上に加え、公開名義（miyopeee）と綴りの違う名義（e の数が違うもの等）を探す
$texts = @($readme, $changelog, (Join-Path $root 'LICENSE'), (Join-Path $root 'build.ps1'), $PSCommandPath)
$texts += Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$texts += Get-ChildItem (Join-Path $root '_tests') -File | Where-Object { '.cs', '.ps1', '.md' -contains $_.Extension } | ForEach-Object { $_.FullName }
foreach ($p in $texts) {
    $k = Split-Path -Leaf $p
    $t = ReadUtf8 $p
    Test-Forbidden $t $k
    # このスクリプト自身は検査用の正規表現を含むので、綴りの検査からは外す
    if ($p -eq $PSCommandPath) { continue }
    $bad = [regex]::Match($t, '(?i)miyope(?!ee\b)\w*')
    if ($bad.Success) { Fail "$k に公開名義 $author と綴りの違う名義があります: '$($bad.Value)'" }
}
Step "個人情報の混入チェック: なし（検査語 $($forbidden.Count) 件＋名義の綴り）"

# ---------------------------------------------------------------
# 5. exe のメタデータ / LICENSE
# ---------------------------------------------------------------
$vi = (Get-Item $exe).VersionInfo
if ($vi.FileVersion -ne $fileVer) { Fail "exe の FileVersion $($vi.FileVersion) が $fileVer ではありません" }
if ($vi.CompanyName -ne $author) { Fail "exe の CompanyName が $author ではありません: $($vi.CompanyName)" }
if ($vi.LegalCopyright -notmatch "^Copyright \(c\) \d{4} $author$") { Fail "exe の著作権表示が想定と違います: $($vi.LegalCopyright)" }
Step "exe のメタデータ: 版数 $($vi.FileVersion) / 名義 $($vi.CompanyName) / $($vi.LegalCopyright)"

$licBytes = [IO.File]::ReadAllBytes($entries['LICENSE'])
$lic = [Text.Encoding]::UTF8.GetString($licBytes)
if ($lic -notmatch '^MIT License') { Fail 'LICENSE が MIT License の全文になっていません' }
if ($lic -notmatch "Copyright \(c\) \d{4} $author") { Fail "LICENSE の著作権の行が Copyright (c) <年> $author になっていません" }
if ([regex]::IsMatch($lic, "(?<!`r)`n")) { Fail 'LICENSE の改行が CRLF になっていません' }
Step 'LICENSE: MIT・CRLF・著作権の行 OK'

# ---------------------------------------------------------------
# 6. zip 作成
# ---------------------------------------------------------------
New-Item -ItemType Directory -Force $OutDir | Out-Null
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }  # ここに来るのは -Force 指定時のみ

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$fs  = [IO.File]::Open($zipPath, [IO.FileMode]::CreateNew)
$zip = New-Object IO.Compression.ZipArchive($fs, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($k in $entries.Keys) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip, $entries[$k], $k, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally {
    $zip.Dispose()
    $fs.Dispose()
}

$hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash
$size = (Get-Item $zipPath).Length
Write-Host ''
Write-Host "完成: $zipPath"
Write-Host ("  サイズ {0:N0} バイト / SHA256 {1}" -f $size, $hash)
foreach ($k in $entries.Keys) { Write-Host "  $k" }
