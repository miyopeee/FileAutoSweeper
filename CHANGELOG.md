# Changelog / 変更履歴

## v1.0.0 — 2026-12-30

First public release, after three weeks of daily use of v0.2.0.
初の公開版。v0.2.0 を約3週間、日常使用で試用したうえで公開。

### Added / 追加

- `tools\make-release.ps1` builds the distribution zip and checks version numbers, author metadata and stray personal data.
  配布 zip を作る `tools\make-release.ps1`。版数・名義・個人情報の混入を検査する。

### Changed / 変更

- The ini, state and log files are now kept in the `setting_FileAutoSweeper` folder next to the exe. If the folder cannot be created, the tool says so and exits.
  ini・state・log を、exe の隣の `setting_FileAutoSweeper` フォルダにまとめた。フォルダを作れないときは、理由を出して終了する。
- README reorganized for the public release: updating, uninstalling, license of the artwork, more known limitations.
  README を公開用に整理した（更新・アンインストールの手順、絵柄のライセンス、既知の制限の追記）。

## v0.2.0 — 2026-12-09

### Added / 追加

- Dry run on/off from the tray menu; the tray icon shows the state with a dot (blue = dry run, orange = settings warning; grey = paused).
  トレイメニューで試運転を切り替えられる。トレイアイコンに状態の点を重ねる（青＝試運転中、橙＝設定に警告あり。一時停止中は灰色）。
- Exe icon (artwork by miyopeee), also used as the base of the tray icon.
  exe のアイコン（絵は miyopeee）。トレイアイコンの元にもなる。

### Changed / 変更

- The template's `Folder` is the real Downloads folder (it may not be `%USERPROFILE%\Downloads`).
  雛形の `Folder` を実際のダウンロードフォルダにした（`%USERPROFILE%\Downloads` とは限らないため）。
- Single-instance check is per exe folder, so copies in different folders can run side by side.
  二重起動の判定を exe の置き場所ごとにした。別フォルダのコピーは同時に動かせる。
- `build.ps1 -OutDir` builds somewhere other than `bin\`.
  `build.ps1 -OutDir` で `bin\` 以外にビルドできる。

### Fixed / 修正

- Quotes around `Folder` (from Explorer's "Copy as path") disabled the rule; they are now removed.
  `Folder` の前後の引用符（エクスプローラーの「パスのコピー」で付く）でルールが無効になっていた。外して読むようにした。

## v0.1.0 — 2026-11-24

試用初版。/ First trial build.

### Added / 追加

- Rules (folder + extensions + age + subfolders), Recycle Bin only, dry run, live ini reload, tray menu, autostart.
  ルール（フォルダ＋拡張子＋経過時間＋サブフォルダ）、ごみ箱のみ、試運転、ini の即時反映、トレイメニュー、自動起動。
- Start point = later of creation time and first-seen time.
  起点は作成日時と初検出時刻の遅いほう。
- Confirmation window for files that cannot go to the Recycle Bin.
  ごみ箱に入らないファイルの完全削除の確認窓。

### Development notes / 開発中の発見

- T1: `SHFileOperation` with `FOF_NOCONFIRMATION` silently deleted a file too large for the Recycle Bin, even with `FOF_WANTNUKEWARNING`. The tool does not use `FOF_NOCONFIRMATION`.
  T1：`FOF_NOCONFIRMATION` を付けた `SHFileOperation` は、`FOF_WANTNUKEWARNING` があってもごみ箱に入らないファイルを黙って完全削除した。本ツールは `FOF_NOCONFIRMATION` を使わない。
- The confirmation window originally used `TopMost = true`, which made it take focus; a key typed in another window then deleted a test file. Fixed before release: no focus stealing, no default button, delete button disabled for 1.5 s after each change.
  確認窓は当初 `TopMost = true` でフォーカスを奪い、別の窓で打ったキーで試験ファイルが消えた。初版の前に修正：フォーカスを奪わない、既定ボタンなし、一覧が変わるたびに削除ボタンを 1.5 秒押せなくする。
