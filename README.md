# WorkLogger

日々の業務稼働時間を記録する WPF デスクトップアプリケーション。

**開発者**: Hexia (NTTデータ東海)  
**Phase 1 完成**: 2026-07-06  
**現在のステータス**: Phase 1 完成 🎉

## 概要

業務開始から作業ごとの記録、業務終了までを簡単なUIで記録し、JSONL形式で永続化するツール。将来的にはRedmineの作業時間登録との連携を目指す。

## 主要機能 (Phase 1)

- ✅ **業務開始 → 作業開始 → 作業終了 → 業務終了**の完全フロー
- ✅ **状態表示 + ボタンの動的切り替え** (Idle / Ready / Recording)
- ✅ **経過時間のリアルタイム更新** (DispatcherTimer)
- ✅ **JSONL 永続化**（月次分割、追記オンリー、アトミック書き込み）
- ✅ **モーダルダイアログでの入力バリデーション**
- ✅ **プロジェクトマスタ + 作業分類の連動選択**
- ✅ **今日の履歴を JSONL から読み込んで表示**
- ✅ **起動時リカバリ機構** (4 択、× ブロック、判断強制 UI)
- ✅ **深夜跨ぎ検出** (3 択、cutoffHour 対応)
- ✅ **2 重起動禁止** (Global Mutex)
- ✅ **タイムゾーン継承** (DateTimeOffset 一貫性)

## 実装状況

- ✅ **Phase 1**: 動くツール完成 (状態機械、JSONL 永続化、リカバリ、深夜跨ぎ、2重起動禁止)
- ✅ **Phase 2**: UX 改善 + 集計/Excel + MVVM リファクタ
    - Phase 2.1: アイコン刷新、バリデーション UI
    - Phase 2.2: 集計ビュー、Excel エクスポート (3 シート)
    - Phase 2.3: 全 View を MVVM 化 (CommunityToolkit.Mvvm)
- ⬜ Phase 3-5: データ管理 GUI / 常駐化 / 自動化
- ⬜ Phase 6-7: Redmine 連携 (最終ゴール)

## 技術スタック

- **フレームワーク**: .NET 10.0 (Windows Desktop)
- **UI**: WPF (XAML + コードビハインド、Phase 2 で MVVM に移行予定)
- **永続化**: JSON Lines 形式
- **設計**: SOLID 原則、依存性注入、関心の分離、Open-Closed 原則

## プロジェクト構造

```
WorkLogger/
├── Models/                  # データモデル (record 型)
│   ├── WorkEntry.cs
│   ├── EntryType.cs
│   ├── TrackerState.cs
│   ├── AppConfig.cs
│   ├── ProjectMaster.cs
│   ├── CurrentEntryState.cs
│   ├── RecoveryChoice.cs
│   ├── BusinessDayChoice.cs
│   └── DateTimeOffsetJsonConverter.cs
│
├── Services/                # ビジネスロジック層
│   ├── IStorageService.cs
│   ├── JsonLinesStorage.cs
│   ├── ICurrentEntryStorage.cs
│   ├── CurrentEntryJsonStorage.cs
│   ├── IProjectRepository.cs
│   ├── ProjectRepository.cs
│   ├── AppConfigLoader.cs
│   ├── TimeTracker.cs
│   ├── RecoveryService.cs
│   └── BusinessDayCalculator.cs
│
├── MainWindow.xaml(.cs)     # メインウィンドウ
├── TaskStartDialog.xaml(.cs)      # 作業開始ダイアログ
├── RecoveryDialog.xaml(.cs)       # 起動時リカバリダイアログ
├── BusinessDayDialog.xaml(.cs)    # 深夜跨ぎダイアログ
├── App.xaml(.cs)            # アプリケーションエントリポイント (Mutex)
│
└── docs/                    # 設計ドキュメント
    ├── DECISIONS.md         # ADR (Architecture Decision Records)
    ├── DESIGN.md            # 全体設計文書
    └── LEARNING.md          # 学習ログ (Day 1〜9)
```

## ロードマップ

### Phase 1 (完成 🎉)
"動くツール" の完成。全機能が JSONL 永続化と連動して動作。

### Phase 2 (次期)
- C: UX 改善（アイコン刷新、バリデーション UI）
- B: 集計ビュー + Excel エクスポート
- A: MVVM リファクタリング

### Phase 3-5
- Phase 3: データ管理 GUI (履歴編集、設定画面)
- Phase 4: 常駐化 + ホットキー
- Phase 5: 自動化機能 (アイドル検出は ON/OFF フラグ)

### Phase 6-7 (最終ゴール)
- Phase 6: Redmine 読み取り連携
- Phase 7: Redmine 書き込み連携 🎯

### Phase 8
- 高度な機能 (同時進行タスク、SQLite 移行検討)

## 開発ログ

**24 コミット達成** (Phase 1 完成時点)。詳細は `docs/LEARNING.md` を参照。

## ライセンス

個人開発プロジェクト。ライセンスは未定。


## 依存関係

### 実行時依存
- **.NET 10 SDK**

### NuGet パッケージ
- **ClosedXML** (0.105.x): Excel ファイル生成
