# WorkLogger

日々の業務稼働時間を、Excel/テキストへの手書きに比べて格段に低コストで記録するための WPF デスクトップアプリ。

将来的には Redmine の作業時間登録と連携することを目標とする。

---

## プロジェクト概要

- **開発者**: Hexia (個人プロジェクト)
- **開始日**: 2026-07-03
- **フレームワーク**: .NET 10 (LTS) + WPF
- **開発環境**: Visual Studio 2026 Community
- **プラットフォーム**: Windows 10 / 11
- **ライセンス**: 未定（個人利用のみ想定）

---

## 主要機能（Phase 1）

- 業務開始/終了マーク
- 作業開始/終了マーク（プロジェクト・作業分類・作業内容・メモを記録）
- 現在の作業の経過時間リアルタイム表示
- 今日の記録一覧表示
- JSON Lines 形式での永続化（月次ファイル）
- 業務日概念による深夜跨ぎ対応
- 未終了エントリの起動時リカバリ
- 2 重起動禁止

---

## 将来の機能（Phase 2 以降）

- MVVM へのリファクタリング
- 日次/月次集計ビュー
- JSONL → CSV 変換ツール（別プロジェクト）
- タスクトレイ常駐 & グローバルホットキー
- Redmine API 連携
- 同時進行タスク対応
- SQLite への移行検討

詳細は `docs/DECISIONS.md` の ADR 一覧および Phase 計画を参照。

---

## プロジェクト構成

```
WorkLogger/
├─ WorkLogger.csproj      プロジェクト定義
├─ App.xaml               アプリ全体定義 (XAML)
├─ App.xaml.cs            アプリ全体定義 (C#)
├─ MainWindow.xaml        メインウィンドウ (XAML)
├─ MainWindow.xaml.cs     メインウィンドウ (C#)
│
├─ Models/                データモデル
├─ Services/              ロジック層
├─ Views/                 画面
├─ ViewModels/            (Phase 1 後半で追加予定)
│
├─ data/                  実行時データ (Git 管理外)
│   ├─ projects.json
│   ├─ current.json
│   └─ logs/
│       └─ YYYY-MM.jsonl
│
├─ docs/                  ドキュメント
│   ├─ DESIGN.md          設計文書
│   ├─ DECISIONS.md       設計判断記録 (ADR)
│   ├─ LEARNING.md        学習ログ
│   └─ CHANGELOG.md       変更履歴 (将来)
│
├─ .gitignore
└─ README.md              本ファイル
```

---

## セットアップ

### 前提

- Windows 10 / 11
- Visual Studio 2026 Community 以上
- .NET 10 SDK

### ビルド & 実行

```powershell
cd WorkLogger
dotnet build
dotnet run
```

---

## データファイル

実行時、以下の場所にデータが生成される（`config.json` の `dataDirectory` で変更可能）：

- **デフォルト**: `<exe と同じフォルダ>/data/`
- 主要ファイル:
    - `projects.json` : プロジェクトマスタ（手動編集可）
    - `current.json` : 記録中エントリ（クラッシュ復旧用）
    - `logs/YYYY-MM.jsonl` : 月次稼働ログ

---

## ドキュメント

- `docs/DESIGN.md` : 技術設計文書
- `docs/DECISIONS.md` : 設計判断記録 (ADR)
- `docs/LEARNING.md` : C# / WPF 学習ログ

---

## 開発フェーズ

現在: **Phase 1 実装中**（2026-07-03 開始）

Phase 計画の詳細は `docs/DECISIONS.md` の巻末を参照。