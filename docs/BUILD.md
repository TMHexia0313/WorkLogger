# WorkLogger ビルド・配布手順

## 開発ビルド

```powershell
dotnet build
```

## 配布用 EXE の作成 (Single-file Self-contained)

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

**出力**: `bin\Release\net10.0-windows\win-x64\publish\WorkLogger.exe`

- サイズ: 約 175MB (.NET 10 ランタイム同梱)
- .NET 未インストール PC でも単体で動作
- WorkLogger.pdb はデバッグ用に同梱 (任意、除外可)

## 配布フォルダ構成

```
WorkLogger配布/
├── WorkLogger.exe       ← publish 成果物
├── config.json          ← 事前設定 (保存先、境界時刻、ホットキー等)
└── data/
    └── projects.json    ← 事前設定 (プロジェクトマスタ)
```

## 設定ファイルの扱い (ADR-0028)

- config.json / projects.json は実行時に「なければデフォルト生成」
- ビルド/publish では設定ファイルを touch しない
  (.csproj に Content 設定を含めていない)
- **手動配置した設定ファイルは上書きされない**
- EXE の隣に config / data が作られる
  (Directory.GetCurrentDirectory() = EXE の場所)

## 設定済み配布の手順

1. `dotnet publish` で EXE を作成
2. publish フォルダの WorkLogger.exe を配布フォルダにコピー
3. 事前に設定した config.json を EXE の隣に配置
4. 事前に設定した data/projects.json を配置
5. 配布フォルダごと配布 (USB、共有フォルダ等)

エンドユーザーは WorkLogger.exe を起動するだけ
(設定済みの状態で使い始められる)

## 動作確認済み (2026-07-10)

- publish フォルダ、別フォルダ (デスクトップ) の両方で
  EXE の隣に config / data が生成されることを確認
- カレントディレクトリ問題なし (ダブルクリック/直接起動)

## 注意事項

- ショートカット経由で起動する場合、ショートカットの「作業フォルダ」が
  EXE の場所と異なると config の場所がずれる可能性あり
  (通常はショートカット作成時に自動設定されるため問題なし)
- 将来問題が出た場合、AppContext.BaseDirectory or
  Environment.ProcessPath への変更を検討
