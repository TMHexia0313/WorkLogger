# WorkLogger ビルド・配布手順

## 開発ビルド

```powershell
dotnet build
```

## テスト実行

```powershell
dotnet test
```
xUnit v3 / Microsoft.Testing.Platform ランナーで実行。全テスト green を確認する。

## 配布用ビルド (Framework-dependent フォルダ配布)

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

出力: `bin\Release\net10.0-windows\win-x64\publish\`
- WorkLogger.exe + 各種 DLL (軽量、数 MB〜数十 MB)
- .NET 10 Desktop Runtime が別途必要

## 配布先の前提: .NET 10 Desktop Runtime

配布先 PC に .NET 10 Desktop Runtime のインストールが必要。
- Microsoft 公式からダウンロード
- ファイル例: windowsdesktop-runtime-10.x.x-win-x64.exe
- サイレントインストール: `windowsdesktop-runtime-*.exe /install /quiet /norestart`
- 社内展開は GPO / 配布ツールでも可

## 配布フォルダ構成

```
WorkLogger配布/
├── (publish フォルダの中身すべて: WorkLogger.exe + DLL 群)
├── config.json       ← 事前設定 (任意)
└── data/
    └── projects.json ← 事前設定 (任意)
```

**配布に含めないもの**:
- ❌ redmine.dat (API キー、DPAPI 暗号化、各自が設定画面で入力)
- ❌ WorkLogger.pdb (デバッグ用、配布不要)
- ❌ app-logs/ (診断ログ、実行時に生成、配布不要)

## 設定ファイルの扱い

- config.json / projects.json は実行時に「なければ生成、あれば読むだけ」
- ビルド/publish では touch しない (.csproj の Content に含めない)
- EXE の隣に config / data が生成される

## Single-file を採用しない理由 (2026-07-10、重要)

Single-file self-contained EXE は以下の問題があり不採用:

1. WPF ネイティブ DLL の分離
   - IncludeNativeLibrariesForSelfExtract=true で対処可能

2. **OpenFolderDialog (フォルダ参照) のクラッシュ (致命的)**
   - 設定画面の「参照」ボタンで OpenFolderDialog を開くとクラッシュ
   - Debug ビルド / 通常 Release では再現せず、Single-file のみで発生
   - 原因: 一時フォルダ展開環境とシェル COM ダイアログの相性問題

→ Framework-dependent フォルダ配布なら上記は発生しない。
→ 社内配布では .NET 10 Desktop Runtime を共通インストールする方針。

⚠️ 将来 Single-file に戻す場合、OpenFolderDialog の代替
(WinForms FolderBrowserDialog 等) が必要。

## 動作確認済み (2026-07-10)

- Framework-dependent 配布で全機能動作
- 設定画面の参照ボタン (OpenFolderDialog) 正常動作
- Redmine 連携 (取得・送信) 動作