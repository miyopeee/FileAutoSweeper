# File AutoSweeper

A small tray tool that sends files with chosen extensions in chosen folders to the Recycle Bin after a set time.
指定したフォルダの、指定した拡張子のファイルを、一定時間後にごみ箱へ送る小さな常駐ツールです。

> **Version 1.0.0** — first public release. Please read [Known limitations](#known-limitations--既知の制限) before use.
> **v1.0.0** — 初の公開版です。使う前に [既知の制限](#known-limitations--既知の制限) を確認してください。

**Author / 作者**: miyopeee

---

## Concept / コンセプト

Download folders and work folders fill up with files you only needed for a moment. File AutoSweeper cleans them up for you, but never destroys anything silently: files go to the Recycle Bin, and a file that cannot go there is deleted only after you confirm it.
ダウンロードフォルダや作業フォルダには、一時的に使うだけのファイルがたまります。File AutoSweeper はそれを自動で片づけます。ただし黙って消すことはしません。ファイルはごみ箱へ送り、ごみ箱に入らないものはあなたが確認したときだけ完全削除します。

---

## What it does / 何ができるか

| Feature / 機能 | Description / 説明 |
| --- | --- |
| Rules / ルール | Folder + extensions + age + subfolders on/off. Any number of rules. / フォルダ＋拡張子＋経過時間＋サブフォルダの有無。いくつでも登録できる |
| Age / 経過時間 | Days, hours, minutes, seconds (e.g. `1d12h`, `45s`). / 日・時間・分・秒（例 `1d12h`、`45s`） |
| Start point / 起点 | The later of the file's creation time and the time the tool first saw it. / ファイルの作成日時と、ツールが最初に見つけた時刻の遅いほう |
| Recycle Bin only / ごみ箱のみ | Never deletes permanently without your OK. / OK しない限り完全削除しない |
| Dry run / 試運転 | Logs what would be sent, without touching files. On by default. / 何も消さず、送る予定のファイルをログに書く。初期値はオン |
| Live settings / 設定の即時反映 | Edit the ini file and save; it is reloaded immediately. / ini を保存するとすぐ反映される |
| Tray menu / トレイメニュー | Scan now, pause, dry run on/off, open settings, open log, start with Windows, exit. / 今すぐ点検・一時停止・試運転の切り替え・設定を開く・ログを開く・Windows 起動時に起動・終了 |

---

## Requirements / 動作環境

- Windows 10 / 11 (tested on Windows 11 25H2) / Windows 10・11（動作確認は Windows 11 25H2）
- .NET Framework 4.x (included in Windows) / .NET Framework 4.x（Windows に同梱）

---

## Installation / インストール

1. Extract the zip and put `FileAutoSweeper.exe` in a folder you can write to (e.g. `C:\Tools\FileAutoSweeper\`).
   zip を展開し、書き込みできるフォルダに `FileAutoSweeper.exe` を置きます（例 `C:\Tools\FileAutoSweeper\`）。
2. Run it. A tray icon appears and the folder `setting_FileAutoSweeper` is created next to the exe.
   起動します。トレイにアイコンが出て、exe の隣に `setting_FileAutoSweeper` フォルダができます。

> ⚠ **Do not put it in `Program Files`.** The settings folder is created next to the exe, and the tool does not start if it cannot create it.
> ⚠ **`Program Files` には置かないでください。** 設定フォルダを exe の隣に作ります。作れない場所では起動しません。

The exe is not code-signed, so Windows SmartScreen may warn on first launch.
exe にはコード署名がないため、初回起動時に Windows SmartScreen の警告が出ることがあります。

Files / ファイル:

| File / ファイル | Role / 役割 |
| --- | --- |
| `FileAutoSweeper.exe` | The tool / 本体 |
| `setting_FileAutoSweeper\FileAutoSweeper.ini` | Settings (you edit this) / 設定（ユーザーが編集する） |
| `setting_FileAutoSweeper\FileAutoSweeper.state` | First-seen times. Do not edit. / 初検出時刻などの記録。編集しない |
| `setting_FileAutoSweeper\FileAutoSweeper.log` | Log (rotated at 1 MB to `.log.1`) / ログ（1MB で `.log.1` へ回す） |

To back up your settings, copy the `setting_FileAutoSweeper` folder.
設定のバックアップは、`setting_FileAutoSweeper` フォルダを写すだけです。

### Updating / 更新

Exit the tool from the tray menu, overwrite `FileAutoSweeper.exe`, and start it again. Settings and records are kept as long as the `setting_FileAutoSweeper` folder stays next to the exe.
トレイメニューから終了し、`FileAutoSweeper.exe` を上書きして起動し直します。`setting_FileAutoSweeper` フォルダを exe の隣に残しておけば、設定と記録は引き継がれます。

### Uninstalling / アンインストール

Turn off **Windows 起動時に起動** (start with Windows) in the tray menu, exit, and delete the folder. Nothing else is left behind.
トレイメニューの「Windows 起動時に起動」を外してから終了し、フォルダを削除します。ほかには何も残りません。

---

## Usage / 使い方

1. Right-click the tray icon → **Open settings file**. / トレイアイコンを右クリック →「設定ファイルを開く」。
2. Edit `[Rule1]`: set `Folder`, `Extensions`, `Age`, and `Enabled=true`. Save. / `[Rule1]` の `Folder`・`Extensions`・`Age` を書き、`Enabled=true` にして保存します。
3. Keep `DryRun=true` at first and check the log (**Open log**) to see which files would be sent. / 最初は `DryRun=true` のまま、「ログを開く」で送る予定のファイルを確かめます。
4. When the list looks right, set `DryRun=false` and save. / 内容が正しければ `DryRun=false` にして保存します。

Tray icon / トレイアイコン: plain = running / そのまま＝動作中、blue dot = dry run / 右下に青い点＝試運転中、orange dot = settings warning (see log) / 右下に橙の点＝設定に警告あり（ログ参照）、grey = paused / 灰色＝一時停止中。

Dry run can also be switched from the tray menu (**Dry run**); this rewrites `DryRun` in the ini file.
試運転はトレイメニューの「試運転」でも切り替えられます（ini の `DryRun` を書き換えます）。

### Files that cannot go to the Recycle Bin / ごみ箱に入らないファイル

If a file is too large for the Recycle Bin, is on a drive without one (USB, network), or the Recycle Bin is set to delete immediately, a confirmation window lists those files.
ごみ箱の上限より大きいファイル、ごみ箱のないドライブ（USB・ネットワーク）のファイル、ごみ箱が「すぐに削除する」設定のファイルは、確認窓に一覧で出ます。

- **Delete checked items permanently / チェックしたものを完全削除**: deletes the checked files. Unchecked files are kept. / チェックしたファイルを完全削除します。チェックを外したものは残します。
- **Keep all / すべて残す** (or close the window / または窓を閉じる): keeps all of them. / すべて残します。
- Kept files are never asked about again. / 残したファイルは、以後は確認しません。
- The window does not take focus, and the delete button is disabled for 1.5 seconds after the list changes, so a stray key press cannot delete files. / 窓はフォーカスを奪いません。削除ボタンは一覧が変わってから 1.5 秒間は押せないので、うっかり押したキーで消えることはありません。

---

## Configuration / 設定項目

Time format / 時間の書き方: number + unit (`d` `h` `m` `s`), combinable (`1d12h`, `1h30m`, `45s`). / 数値＋単位（`d` `h` `m` `s`）。組み合わせ可。

`[General]`

| Key / 項目 | Default / 既定値 | Description / 説明 |
| --- | --- | --- |
| `ScanInterval` | `5m` | How often to scan. At least `1s`. / 点検の間隔。1s 以上 |
| `DryRun` | `true` | Only log, do not send. / ログに書くだけで送らない |

`[Rule1]`, `[Rule2]`, … (numbers may skip / 番号は飛んでもよい)

| Key / 項目 | Template / 雛形 | Description / 説明 |
| --- | --- | --- |
| `Name` | `ダウンロードの zip` | Shown in the log. / ログに出る名前 |
| `Enabled` | `false` | Use this rule. / このルールを使うか |
| `Folder` | your Downloads folder / 実際のダウンロードフォルダ | Target folder. Environment variables allowed. Surrounding quotes (from "Copy as path") are removed. Drive roots and system folders are refused. / 対象フォルダ。環境変数可。前後の `"`（「パスのコピー」で付くもの）は外して読む。ドライブ直下・システムフォルダは不可 |
| `Extensions` | `.zip;.7z` | Separated by `;`. Empty or `*` is refused. / `;` 区切り。空欄・`*` は不可 |
| `Age` | `1d` | Time until the file is sent. Must be more than 0. / ごみ箱へ送るまでの時間。0 より大きく |
| `Subfolders` | `false` | Also look inside subfolders (folders are never deleted). / サブフォルダの中も対象にする（フォルダは消さない） |

Invalid values never stop the tool: bad `ScanInterval` falls back to `5m`, and a rule with a bad `Age`, `Extensions` or `Folder` is disabled with a warning in the log.
不正な値でツールは止まりません。`ScanInterval` が不正なら `5m` を使い、`Age`・`Extensions`・`Folder` が不正なルールは無効にしてログに警告を書きます。

The tool rewrites the ini into its standard layout on load. Comments you add yourself are removed.
ツールは読み込むたびに ini を正規の書式に整え直します。自分で書き足したコメントは消えます。

Always excluded / 常に対象外: hidden or system files, links, files being downloaded (`.crdownload` `.part` `.partial` `.download` `.tmp` `.opdownload`), and the tool's own files. / 隠し・システム属性のファイル、リンク、ダウンロード途中のファイル、ツール自身のファイル。

---

## Known limitations / 既知の制限

- **A file is sent at the first scan after its age has passed.** With `ScanInterval=5m`, a `30s` rule can be up to 5 minutes late.
  **ごみ箱へ送るのは、期限が過ぎた後の最初の点検のとき。** `ScanInterval=5m` なら、`30s` のルールでも最大 5 分遅れます。
- **Existing files are counted from when the tool first saw them.** Old files do not disappear the moment you install the tool or enable a rule.
  **既にあるファイルは、ツールが初めて見つけた時から数えます。** 導入した瞬間やルールを有効にした瞬間に古いファイルが消えることはありません。
- **When the Recycle Bin is full, Windows permanently removes its oldest items.** This is Windows behaviour and outside this tool.
  **ごみ箱があふれると、Windows はごみ箱の古いものから完全に消します。** Windows の動作で、このツールの外のことです。
- **If "Display delete confirmation dialog" is on in the Recycle Bin properties, Windows may ask every time a file is sent** (not yet observed).
  **ごみ箱のプロパティで「削除の確認メッセージを表示する」がオンだと、送るたびに Windows の確認が出る可能性があります**（未観測）。
- **Read-only files lose their read-only flag** when sent to the Recycle Bin.
  **読み取り専用のファイルは、ごみ箱へ送るときに読み取り専用が外れます。**
- **The menu, windows, settings comments and log are in Japanese only.** The key names in the ini file are English.
  **メニュー・窓・設定ファイルの説明・ログは日本語だけです。** ini の項目名は英語です。
- **Paths longer than 260 characters are not supported.**
  **260 文字を超えるパスには対応していません。**

---

## For developers / 開発者向け仕様解説

This section describes the current design and its reasons, for people (or AI) reading the source. History is in `CHANGELOG.md`.
ソースを読む人（AI を含む）向けに、今の仕様とその理由を書きます。経緯は `CHANGELOG.md` にあります。

### Architecture / 構成

```
Program ── TrayApp (UI thread)
             ├─ AppSettings / IniFile / Duration   settings model, load, validate, rewrite
             ├─ FileSystemWatcher → 1 s debounce → reload
             ├─ Sweeper (dedicated STA thread)     scan loop → RecycleBin
             │     └─ StateStore                   first-seen times, declined files
             └─ ConfirmForm                        files that cannot be recycled
```

### Source map / ソースの地図

| File / ファイル | Role / 役割 |
| --- | --- |
| `src\AppInfo.cs` | Version, identifier, author constants; assembly attributes / 版数・識別子・名義の定数 |
| `src\Program.cs` | Entry point, single-instance mutex (per exe folder) / 起動・二重起動防止（exe の置き場所ごと） |
| `src\IconArt.cs` | Tray icon: the exe icon's 16px image with a state dot / トレイアイコン（exe の絵に状態の点を重ねる） |
| `src\TrayApp.cs` | Tray icon, menu, ini reload, confirm handling / トレイ・メニュー・再読込・確認窓の受け持ち |
| `src\AppSettings.cs` | Settings model, ini parse/write, validation, duration format / 設定モデル・ini・値の検査 |
| `src\Sweeper.cs` | Scan loop and decisions / 点検の本体 |
| `src\RecycleBin.cs` | Pre-check, `SHFileOperation`, permanent delete / 事前判定・ごみ箱送り・完全削除 |
| `src\StateStore.cs` | State file / 記録ファイル |
| `src\ConfirmForm.cs` | Permanent-delete confirmation window / 完全削除の確認窓 |
| `src\Logger.cs` | Log file / ログ |

All sources are UTF-8 without BOM, CRLF or LF; `build.ps1` is UTF-8 **with** BOM. The ini, state and log files are UTF-8 with BOM.
ソースは BOM なし UTF-8。`build.ps1` は BOM 付き UTF-8。ini・state・log は BOM 付き UTF-8。

### Data formats / 保存形式

- `FileAutoSweeper.state`: one line per file, tab-separated: `path`, first-seen time (UTC, ISO 8601 `o`), declined (`0`/`1`). Lines starting with `#` are comments. Entries for files that no longer exist are removed after each scan.
  1 行 1 ファイルのタブ区切り：パス、初検出時刻（UTC・ISO 8601）、残す指定（0/1）。実在しなくなったファイルの行は点検ごとに消す。

### Interfaces / 外部との接点

Must not change after release / 配布後に変えてはいけないもの:

- Identifier `com.miyopeee.fileautosweeper` (prefix of the mutex name, followed by a hash of the exe folder) / 識別子（ミューテックス名の頭。後ろに exe の置き場所のハッシュが付く）
- Settings folder name `setting_FileAutoSweeper` (next to the exe) and file names `FileAutoSweeper.ini` / `.state` / `.log` / 設定フォルダ名（exe の隣）とファイル名
- ini section and key names / ini のセクション名・項目名
- Autostart registry value `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\FileAutoSweeper` / 自動起動のレジストリ値

### Design decisions / 設計上の判断

- **Start point = later of creation time and first-seen time.** A file moved within the same drive keeps its old creation time; using it alone would send the file the moment it arrives.
  **起点は作成日時と初検出時刻の遅いほう。** 同じドライブ内で移動したファイルは古い作成日時を持ったまま来るため、作成日時だけだと移した瞬間に送られてしまう。
- **No `FOF_NOCONFIRMATION`.** Observed: with it, a file too large for the Recycle Bin is deleted permanently without any prompt, even with `FOF_WANTNUKEWARNING`. Without it, Windows shows its own confirmation. The pre-check is the main guard; this is the safety net.
  **`FOF_NOCONFIRMATION` を付けない。** 付けると、ごみ箱に入らないファイルは `FOF_WANTNUKEWARNING` があっても確認なしで完全削除された（観測）。外すと Windows の確認が出る。事前判定が主、これが最後の安全網。
- **Pre-check reads `HKCU\...\Explorer\BitBucket\Volume\{GUID}`** (`MaxCapacity` in MB, `NukeOnDelete`) and the drive type.
  **事前判定はレジストリのごみ箱設定とドライブの種類を読む。**
- **Scanning runs on its own STA thread** so the tray stays responsive and the Windows confirmation (safety net) can be shown.
  **点検は専用の STA スレッド**で行う。トレイの反応を止めず、Windows の確認（安全網）も出せるようにするため。
- **Invalid `Age` disables the rule** instead of falling back to a default, because starting to delete with a guessed value is dangerous.
  **`Age` が不正ならルールを無効にする。** 推測した既定値で消し始めるのは危険なため。
- **All per-user files live in one folder, `setting_FileAutoSweeper`, next to the exe.** One folder to back up, and the exe can be replaced without touching it. It stays next to the exe so that the tool remains portable.
  **利用者ごとのファイルは、exe の隣の `setting_FileAutoSweeper` 1つにまとめる。** バックアップはこのフォルダを写すだけで済み、exe の入れ替えで設定に触れない。exe の隣に置くのは、フォルダごと持ち運べるようにするため。

### Pitfalls / 落とし穴

- **WinForms `TopMost = true` defeats `ShowWithoutActivation`.** The confirm window took focus as soon as it appeared, so keys typed in another window could press its buttons (observed: a test file was deleted that way). The window sets `WS_EX_TOPMOST` through `CreateParams` instead, has no `AcceptButton`, focuses **Keep all** first, and disables the delete button for 1.5 s after each change.
  **WinForms の `TopMost = true` は `ShowWithoutActivation` を無効にする。** 確認窓が出た瞬間にフォーカスを奪い、別の窓で打ったキーでボタンが押される（試験ファイルがこれで消えたのを観測）。`CreateParams` で `WS_EX_TOPMOST` を付け、`AcceptButton` を置かず、初期フォーカスを「すべて残す」にし、一覧が変わるたびに削除ボタンを 1.5 秒押せなくしている。
- **`csc` reads BOM-less sources as CP932.** `build.ps1` passes `/codepage:65001`.
  **`csc` は BOM のないソースを CP932 で読む。** `build.ps1` で `/codepage:65001` を指定している。
- **`NotifyIcon.Text` is limited to 63 characters** on .NET Framework; longer text throws.
  **`NotifyIcon.Text` は 63 文字まで。** 超えると例外になる。

---

## Building from source / ソースからのビルド

Nothing to download. Run:
追加で用意するものはありません。次を実行します。

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Output: `bin\FileAutoSweeper.exe` (.NET Framework 4.x, built with the `csc.exe` shipped with Windows, C# 5). `-OutDir <folder>` builds elsewhere (a running exe cannot be overwritten).
出力は `bin\FileAutoSweeper.exe`（Windows 同梱の `csc.exe` でビルド、C# 5）。出力先は `-OutDir <フォルダ>` で変えられます（常駐中の exe は上書きできないため）。

The exe icon and the base of the tray icon are `Resources\FileAutoSweeper.ico`. Without it, the exe has no icon and the tray uses a built-in image.
exe のアイコンとトレイアイコンの元の絵は `Resources\FileAutoSweeper.ico` です。ico がなければ exe はアイコンなしになり、トレイは内蔵の絵を使います。

Release zip / 配布 zip: `tools\make-release.ps1` builds into `obj\release-build`, checks the result and writes `release\FileAutoSweeper_v<version>.zip`.
`tools\make-release.ps1` が `obj\release-build` にビルドし、検査してから `release\FileAutoSweeper_v<版数>.zip` を作ります。

Tests: `build.ps1 -OutDir _tests\build`, then `_tests\run_tests.ps1` runs scenarios T2–T9 in `_tests\sandbox` (never in real folders; it only stops the copy it started). `_tests\TrayIconPreview.ps1` renders the tray icon states. `_tests\T1_RecycleProbe.cs` and `_tests\T1_結果.md` record the Recycle Bin observation.
試験：`_tests\run_tests.ps1` が `_tests\sandbox` の中で T2〜T9 を行います（実フォルダは使いません）。ごみ箱の挙動の観測は `_tests\T1_RecycleProbe.cs` と `_tests\T1_結果.md` にあります。

---

## Credits / クレジット

- Planning, artwork, testing / 企画・絵柄・試用: miyopeee
- Implementation / 実装: Claude (Anthropic)

---

## License / ライセンス

The source code is released under the [MIT License](LICENSE). The MIT License applies to the source code only, not to the bundled artwork below.
ソースコードは [MIT License](LICENSE) で公開します。MIT License はソースコードにだけ及び、下の同梱物（絵柄）には及びません。

### Bundled files / 同梱物

| Name / 名前 | Source / 出どころ | License / ライセンス |
| --- | --- | --- |
| `Resources\FileAutoSweeper.ico` (also embedded in the exe / exe にも埋め込み) | miyopeee | © 2026 miyopeee. All rights reserved. May be redistributed only together with File AutoSweeper. / 著作権は miyopeee が保持。File AutoSweeper と一緒に再配布する場合に限り再配布可 |
