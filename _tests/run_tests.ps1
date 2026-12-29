# File AutoSweeper 試験スクリプト（T2〜T9）。UTF-8 BOM 付きで保存すること
# すべて _tests\sandbox の中で行う。実フォルダ（Downloads 等）は対象にしない。
# 試験ファイルの一部は 実行した人のごみ箱へ入る（名前は FAS_ で始まる）。
# -Source に試験する exe を渡す（既定は _tests\build\FileAutoSweeper.exe。build.ps1 -OutDir _tests\build で作る）。
# 止めるのは _tests\run から起動した exe だけ。常駐中の本番（bin\）には触れない。
param([string]$Source)
$ErrorActionPreference = 'Stop'
$t       = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj    = Split-Path -Parent $t
$run     = Join-Path $t 'run'
$sb      = Join-Path $t 'sandbox'
$exe     = Join-Path $run 'FileAutoSweeper.exe'
$set     = Join-Path $run 'setting_FileAutoSweeper'
$ini     = Join-Path $set 'FileAutoSweeper.ini'
$log     = Join-Path $set 'FileAutoSweeper.log'
if (-not $Source) { $Source = Join-Path $t 'build\FileAutoSweeper.exe' }
$results = New-Object System.Collections.Generic.List[string]

function TestProc {
    # 試験用に _tests\run から起動したものだけを返す（本番の常駐を止めないため）
    Get-Process FileAutoSweeper -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
}
$utf8bom = New-Object System.Text.UTF8Encoding($true)

function Check($name, $ok, $detail) {
    $s = if ($ok) { 'PASS' } else { 'FAIL' }
    $line = "[$s] $name" + $(if ($detail) { " -- $detail" } else { '' })
    $results.Add($line); Write-Output $line
}
function LogText { if (Test-Path $log) { [IO.File]::ReadAllText($log, [Text.Encoding]::UTF8) } else { '' } }
function NewFile($path, [int]$kb = 1) {
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    [IO.File]::WriteAllBytes($path, (New-Object byte[] ($kb * 1024)))
}
function NewSparse($path, [long]$mb) {
    # 実際のディスク消費ほぼ 0 の大きなファイル（fsutil は管理者不要の操作だけ使う）
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    $fs = [IO.File]::Create($path); $fs.Close()
    fsutil sparse setflag "$path" | Out-Null
    $fs = [IO.File]::Open($path, 'Open', 'ReadWrite'); $fs.SetLength($mb * 1MB); $fs.Close()
}
function WriteIni($text) { [IO.File]::WriteAllText($ini, $text.Replace("`n", "`r`n"), $utf8bom) }
function InRecycleBin($name) {
    $rb = (New-Object -ComObject Shell.Application).NameSpace(10)
    foreach ($i in $rb.Items()) { if ($i.Name -eq $name) { return $true } }
    return $false
}
function AppWindows {
    $p = TestProc | Select-Object -First 1
    if (-not $p) { return @() }
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $cond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty, $p.Id)
    return [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children, $cond)
}
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class U32 { [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); }
'@
function ClickButton($window, $label) {
    # WinForms のボタンは UI オートメーションで Pane としか見えず Invoke できないので、BM_CLICK を直接送る
    $cond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, $label)
    $btn = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $cond)
    [U32]::SendMessage([IntPtr]$btn.Current.NativeWindowHandle, 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
}
function ConfirmWindow {
    return @(AppWindows) | Where-Object { $_.Current.Name -like '*完全削除の確認*' } | Select-Object -First 1
}

# ---------- 準備 ----------
TestProc | Stop-Process -Force
Start-Sleep -Milliseconds 500
if (Test-Path $run) { Remove-Item $run -Recurse -Force }
if (Test-Path $sb)  { Remove-Item $sb  -Recurse -Force }
New-Item -ItemType Directory -Force $run, $sb | Out-Null
Copy-Item $Source $exe

# ---------- 雛形の作成 ----------
Start-Process $exe; Start-Sleep -Seconds 3
$iniText = [IO.File]::ReadAllText($ini, [Text.Encoding]::UTF8)
Check 'T7a 初回起動で ini の雛形ができる' ((Test-Path $ini) -and $iniText -match 'Enabled=false' -and $iniText -match 'DryRun=true') ''
$dl = (New-Object -ComObject Shell.Application).NameSpace('shell:Downloads').Self.Path
Check 'C 雛形の Folder は実際のダウンロードフォルダ' ($iniText.Contains("Folder=$dl`r`n")) "期待値 $dl"
TestProc | Stop-Process -Force; Start-Sleep -Milliseconds 500

# ---------- 試験用の設定とファイル ----------
$a = Join-Path $sb 'a'; $b = Join-Path $sb 'b'
$cfg = @"
[General]
ScanInterval=2s
DryRun=true

[Rule1]
Name=a-zip
Enabled=true
Folder=$a
Extensions=.zip;txt
Age=8s
Subfolders=false

[Rule2]
Name=b-bin
Enabled=true
Folder="$b"
Extensions=.bin
Age=5s
Subfolders=true

[Rule3]
Name=bad-wildcard
Enabled=true
Folder=$a
Extensions=*
Age=1s
Subfolders=false
"@
WriteIni $cfg

NewFile (Join-Path $a 'FAS_x.zip')
NewFile (Join-Path $a 'FAS_note.txt')
NewFile (Join-Path $a 'FAS_y.png')
NewFile (Join-Path $a 'FAS_z.zip.crdownload')
NewFile (Join-Path $a 'FAS_z.crdownload')
NewFile (Join-Path $a 'FAS_hidden.zip'); (Get-Item (Join-Path $a 'FAS_hidden.zip')).Attributes = 'Hidden'
NewFile (Join-Path $a 'sub\FAS_s.zip')
NewFile (Join-Path $b 'sub\FAS_deep.bin')
NewFile (Join-Path $a 'FAS_old.zip')
(Get-Item (Join-Path $a 'FAS_old.zip')).CreationTime = (Get-Date).AddDays(-30)

$t0 = Get-Date
Start-Process $exe
Start-Sleep -Seconds 4

# T3: 30 日前の作成日時でも、初検出から 8 秒たつまでは対象にならない
$l = LogText
Check 'T3 移動ファイル（古い作成日時）は初検出から数える' (-not ($l -match 'FAS_old\.zip')) '起動 4 秒後に FAS_old.zip の記録なし'
Check 'T7b 不正なルール（*）は無効化され警告が出る' ($l -match 'Rule3.*無効') ''

Start-Sleep -Seconds 8
$l = LogText
Check 'T8 試運転：ログに「送る予定」が出る' ($l -match '\[試運転\].*FAS_x\.zip' -and $l -match '\[試運転\].*FAS_old\.zip') ''
Check 'T8 試運転：ファイルは消えない' ((Test-Path (Join-Path $a 'FAS_x.zip')) -and (Test-Path (Join-Path $b 'sub\FAS_deep.bin'))) ''

# ---------- T5 の準備：使用中のファイル ----------
NewFile (Join-Path $a 'FAS_locked.zip')
$lock = [IO.File]::Open((Join-Path $a 'FAS_locked.zip'), 'Open', 'ReadWrite', 'None')

# ---------- 本番へ切り替え（T7：再読込） ----------
WriteIni ($cfg -replace 'DryRun=true', 'DryRun=false')
Start-Sleep -Seconds 5
$l = LogText
Check 'T7c ini の書き換えがすぐ反映される' ($l -match '試運転 false') ''

Check 'T2 期限切れの .zip はごみ箱へ' ((-not (Test-Path (Join-Path $a 'FAS_x.zip'))) -and (InRecycleBin 'FAS_x.zip')) ''
Check 'T2 複数拡張子（txt）もごみ箱へ' (-not (Test-Path (Join-Path $a 'FAS_note.txt'))) ''
Check 'T2 拡張子違いは残る' (Test-Path (Join-Path $a 'FAS_y.png')) ''
Check 'T2 ダウンロード途中は残る' ((Test-Path (Join-Path $a 'FAS_z.zip.crdownload')) -and (Test-Path (Join-Path $a 'FAS_z.crdownload'))) ''
Check 'T2 隠しファイルは残る' (Test-Path (Join-Path $a 'FAS_hidden.zip')) ''
Check 'T4 サブフォルダ OFF：中のファイルは残る' (Test-Path (Join-Path $a 'sub\FAS_s.zip')) ''
Check 'T4 サブフォルダ ON：中のファイルはごみ箱へ、フォルダは残る' ((-not (Test-Path (Join-Path $b 'sub\FAS_deep.bin'))) -and (Test-Path (Join-Path $b 'sub'))) ''
# Rule2 の Folder は "..." と引用符付きで書いてある。上の T4 が通れば読めている
$iniText = [IO.File]::ReadAllText($ini, [Text.Encoding]::UTF8)
Check 'A 引用符付きの Folder が読め、ini の記述も直る' ($iniText.Contains("Folder=$b`r`n")) ''
Check 'T3 移動ファイルも初検出から 8 秒後にはごみ箱へ' (-not (Test-Path (Join-Path $a 'FAS_old.zip'))) ''

# ---------- T5：使用中 ----------
Start-Sleep -Seconds 6
$wins = @(AppWindows)
Check 'T5 使用中のファイルは残り、ダイアログも出ない' ((Test-Path (Join-Path $a 'FAS_locked.zip')) -and $wins.Count -eq 0) "窓の数 $($wins.Count)"
$lock.Close()
Start-Sleep -Seconds 5
Check 'T5 閉じた後の点検でごみ箱へ' (-not (Test-Path (Join-Path $a 'FAS_locked.zip'))) ''
$l = LogText
Check 'T5 失敗ログは 1 回だけ' (([regex]::Matches($l, '送れなかった.*FAS_locked')).Count -eq 1) ''

# ---------- T6：ごみ箱に入らないファイル ----------
# 1 回目：「すべて残す」→ 残り、以後は聞かれない
NewSparse (Join-Path $a 'FAS_huge1.zip') 60000
Start-Sleep -Seconds 13
$w1 = ConfirmWindow
Check 'T6 確認窓が出る（黙って消さない）' (($w1 -ne $null) -and (Test-Path (Join-Path $a 'FAS_huge1.zip'))) ''
if ($w1) {
    # 2026-11-24 に、確認窓がフォーカスを奪い、他の窓で打ったキーで完全削除される事故を観測した。その回帰試験
    $fg = [U32]::GetForegroundWindow()
    Check 'T6 確認窓はフォーカスを奪わない' ($fg -ne [IntPtr]$w1.Current.NativeWindowHandle) ''
    ClickButton $w1 'すべて残す'
    Start-Sleep -Seconds 6
    Check 'T6 「すべて残す」で残る' (Test-Path (Join-Path $a 'FAS_huge1.zip')) ''
    Check 'T6 残したものは以後聞かない' ((ConfirmWindow) -eq $null) ''
}

# 2 回目：「チェックしたものを完全削除」→ 完全削除される
NewSparse (Join-Path $a 'FAS_huge2.zip') 60000
Start-Sleep -Seconds 13
$w2 = ConfirmWindow
if ($w2) {
    ClickButton $w2 'チェックしたものを完全削除'
    Start-Sleep -Seconds 2
}
$h2exists = Test-Path (Join-Path $a 'FAS_huge2.zip')
$h2inbin = InRecycleBin 'FAS_huge2.zip'
Check 'T6 OK：完全削除される（ごみ箱にも入らない）' (($w2 -ne $null) -and -not $h2exists -and -not $h2inbin) "窓=$($w2 -ne $null) 残存=$h2exists ごみ箱=$h2inbin"
Check 'T6 OK のとき huge1 は巻き込まれない' (Test-Path (Join-Path $a 'FAS_huge1.zip')) ''

# ---------- T7：不正な値で止まらない ----------
WriteIni ($cfg -replace 'ScanInterval=2s', 'ScanInterval=abc' -replace 'DryRun=true', 'DryRun=maybe')
Start-Sleep -Seconds 4
$l = LogText
$alive = [bool](TestProc)
Check 'T7d 不正な値でも止まらず既定値を使う' ($alive -and $l -match 'ScanInterval の値 "abc"' -and $l -match 'DryRun の値 "maybe"') ''
$iniText = [IO.File]::ReadAllText($ini, [Text.Encoding]::UTF8)
Check 'T7e ini が正規の書式に整えられる（コメント付き）' ($iniText -match '; ---------- ルール ----------') ''

# ---------- T9：設定フォルダ ----------
$inSet = @(Get-ChildItem $set -File | ForEach-Object { $_.Name })
Check 'T9 ini・state・log は設定フォルダの中にできる' (($inSet -contains 'FileAutoSweeper.ini') -and ($inSet -contains 'FileAutoSweeper.state') -and ($inSet -contains 'FileAutoSweeper.log')) ''
$beside = @(Get-ChildItem $run | ForEach-Object { $_.Name } | Sort-Object)
Check 'T9 exe の隣には exe と設定フォルダだけ' (($beside -join ',') -eq 'FileAutoSweeper.exe,setting_FileAutoSweeper') ($beside -join ', ')

# ---------- 後始末 ----------
TestProc | Stop-Process -Force
Remove-Item (Join-Path $a 'FAS_huge1.zip') -Force -ErrorAction SilentlyContinue

$fail = @($results | Where-Object { $_.StartsWith('[FAIL]') }).Count   # -like だと [ ] が文字クラス扱いになる
Write-Output ''
Write-Output "結果: $($results.Count - $fail) / $($results.Count) PASS"
[IO.File]::WriteAllLines((Join-Path $t 'run_tests_result.txt'), $results, $utf8bom)
