# WorkLogger 技術設計文書

**更新日**: 2026-07-17  
**バージョン**: v1.4.0  
**著者**: Hexia

本文書は WorkLogger の技術設計を、実装済みの実態に基づいて記述する。
個々の設計判断の根拠は `docs/DECISIONS.md`（ADR 0001〜0039）に、実装を通じた
学びは `docs/LEARNING.md` に記録されている。本文書はそれらの判断結果としての
「システム全体を俯瞰する地図」に徹し、ADR / LEARNING と内容を重複させない。

## 目次

- 1. 概要
- 2. アーキテクチャ
- 3. データモデル
- 4. データ永続化設計
- 5. 状態機械
- 6. 主要サービス
- 7. UI 設計
- 8. スマホ連携（PWA）
- 9. 品質基盤（ログ・例外・テスト）
- 10. バックアップ / インポート
- 11. 設計原則と既知の負債

---

## 1. 概要

WorkLogger は、日々の業務稼働時間を記録し、集計・Excel 出力・Redmine 連携を行う
Windows デスクトップアプリケーション（WPF / .NET 10）である。

- **目的**: 業務稼働時間の記録を低コストで行い、Redmine の time_entries へ自動転記する
- **形態**: タスクトレイ常駐型のデスクトップアプリ + スマホ向け PWA（外出先記録）
- **永続化**: JSON Lines（JSONL）によるローカルファイル保存
- **配布**: Framework-dependent フォルダ配布（.NET 10 Desktop Runtime 前提、ADR-0028）

---

## 2. アーキテクチャ

### 2.1 全体構成

単一プロセスの WPF アプリケーションであり、外部依存は Redmine REST API のみ。
データはすべてローカルファイル（JSONL / JSON）に保存する。

```
┌─────────────────────────────────────────────┐
│              WorkLogger (WPF)                │
│                                             │
│  Views (XAML)  ──  ViewModels  ──  Services  │
│                        │             │       │
│                        │             ├─ ローカルファイル (JSONL/JSON)
│                        │             └─ Redmine REST API (HttpClient)
└─────────────────────────────────────────────┘
        ▲
        │ Teams 経由でテキスト取り込み
        │
┌───────────────┐
│ WorkLogger    │  スマホ PWA (別リポジトリ / GitHub Pages)
│ Mobile (PWA)  │  localStorage に記録 → Teams へコピー
└───────────────┘
```

### 2.2 レイヤ構成

MVVM を採用し、関心を層で分離する（ADR-0015 でコードビハインド起点、Phase 2.3 で MVVM 化）。

| レイヤ | 役割 | 例 |
|---|---|---|
| **Models** | データ構造（不変 record 中心） | `WorkEntry`, `ProjectMaster`, `AppConfig` |
| **Services** | ビジネスロジック・永続化・外部連携 | `TimeTracker`, `ProjectRepository`, `RedmineClient` |
| **ViewModels** | 画面状態とコマンド（CommunityToolkit.Mvvm） | `MainViewModel`, `ImportViewModel` |
| **Views** | XAML 画面 + 最小限のコードビハインド | `MainWindow`, `ImportWindow` |
| **Converters** | XAML 用の値変換 | `NullToBoolConverter`, `InverseBoolConverter` |

依存方向は Views → ViewModels → Services → Models の一方向。
Services は具象ではなくインターフェース（`IStorageService` 等）に依存し、
テスト時は手書き fake で差し替える。

### 2.3 依存性注入

DI コンテナは導入せず、`MainWindow.MainWindow_Loaded` で手動でサービスを組み立てて
注入する（KISS。将来 DI コンテナ導入時に移行可能）。起動シーケンスは以下の順序:

1. **設定読み込み**: `AppConfigLoader.LoadAsync()` → `AppConfig`
2. **サービス初期化**: `JsonLinesStorage`(LogsDirectory) → `ProjectRepository`(DataDirectory)
   → projects ロード → `CurrentEntryJsonStorage` → `TimeTracker` → `RecoveryService` → `SummaryService`
3. **ViewModel 生成**: `MainViewModel`(tracker, storage, projectRepo) を生成し DataContext に設定
4. **イベント購読**: ViewModel からのダイアログ表示要求（作業開始・エラー・警告）を購読
5. **起動時リカバリ**: current.json を読み、未完了エントリがあれば RecoveryDialog で選択
6. **業務日跨ぎチェック**: リカバリで復元された場合、深夜跨ぎを判定し BusinessDayDialog で選択
7. **状態同期・履歴読み込み**: ViewModel に状態を反映し、今日の履歴をロード
8. **常駐系初期化**: トレイアイコン → ホットキー → アイドルモニタ

各画面（設定・集計・Redmine・取り込み・履歴編集・バックアップ等）は、メニューの
Click ハンドラで必要なサービス・ViewModel をその都度 new して `ShowDialog()` する方式。

---

## 3. データモデル

### 3.1 WorkEntry

業務・作業の 1 エントリを表す不変 record。JSONL の 1 行に対応する。

```csharp
public record WorkEntry(
    Guid Id,
    EntryType Type,
    DateOnly BusinessDate,
    DateTimeOffset StartTime,
    DateTimeOffset? EndTime,       // null = 進行中
    string? Description,
    string? ProjectId,
    string? ActivityCategory,
    string? RedmineIssueId,
    bool SyncedToRedmine,
    bool IsBackground,             // 並行作業フラグ（Phase 8 準備、ADR-0010）
    string? Notes
);
// 計算プロパティ: Duration => EndTime - StartTime（永続化対象外）
```

### 3.2 EntryType

```csharp
public enum EntryType
{
    Work,           // 通常の作業エントリ
    BusinessStart,  // 業務開始マーク。EndTime に業務終了時刻を格納（ペア管理、ADR-0009）
    BusinessEnd,    // 未使用（ADR-0009）。互換性のため定義のみ
    Break           // 休憩。Phase 5 以降で使用予定（現状未使用）
}
```

`BusinessStart` は「業務開始〜終了」を 1 エントリで表す（`EndTime` に終了時刻）。
`BusinessEnd` は使わない（ADR-0009 の「ペア管理」判断による）。

### 3.3 ProjectMaster

```csharp
public record ProjectMaster(
    string Id,
    string DisplayName,
    string? RedmineProjectId,
    IReadOnlyList<Activity> Activities,        // 手動分類
    bool IsActive = true,                      // 論理削除フラグ（ADR-0024相当）
    IReadOnlyList<TicketNode>? Tickets = null  // Redmine チケット階層
);

public record Activity(string Name, string? RedmineIssueId);
public record TicketNode(/* Id, Subject, ParentId? */);  // チケット階層のノード
```

作業分類は「手動分類（Activity）」と「Redmine チケット（TicketNode 階層）」の
2 系統を分離保持する。チケットは親子関係を持ち、ドリルダウン選択に使う。

### 3.4 AppConfig

アプリ設定を表す不変 record。config.json に保存（exe 直下 conf/、ADR-0041。 スキーマ版数 SchemaVersion を持ち、将来のマイグレーション判定に使う）。
主な項目: `DataDirectory`, `LogsDirectory`, `BusinessDayCutoffHour`（既定 5、ADR-0008）,
ホットキー設定, アイドルリマインダー設定, `RedmineDefaultActivityId` 等。
`CreateDefault()` で全項目デフォルト値を生成（初回起動時のフォールバック）。

### 3.5 その他

- `ParsedRecord(Description, StartTime, EndTime)`: スマホ取り込みのパース結果（時刻は非 null）
- `TimeEntrySubmission`: Redmine 送信 1 件（日次×issue 合算後）
- `CurrentEntryState`: current.json のスナップショット（進行中エントリ + 保存時刻）

---

## 4. データ永続化設計

### 4.1 ファイル配置

| ファイル | 場所 | 分類 |
|---|---|---|
| `conf/config.json` | exe 直下conf/（ADR-0041） | 設定 |
| `conf/projects.json` | exe 直下conf/（ADR-0041）| 設定 |
| `data/logs/YYYY-MM.jsonl` | LogsDirectory 配下 | データ（稼働記録） |
| `data/current.json` | DataDirectory 配下 | 状態（進行中スナップショット） |
| `redmine.dat` | exe 直下 | 状態（DPAPI 暗号化、個人ごと） |
| `app-logs/app-YYYYMMDD.txt` | exe 直下 | 診断ログ（v1.3.0、ADR-0022） |

設定（conf/ 配下の config/projects）と稼働記録（data/logs）と診断ログ（app-logs）を 役割で物理フォルダに分離する（ADR-0022, 0023, 0041）。config/projects は exe 相対の conf/ に固定し（DataDirectory 設定には従わない・ブートストラップの起点のため）、 旧位置（exe 直下 config.json / DataDirectory 配下 projects.json）からは起動時に 自動移行する（Copy 昇格・旧ファイルは残置）。

### 4.2 JSONL フォーマット

- 稼働記録は月次ファイル（`YYYY-MM.jsonl`）に分割（ADR-0013）
- 1 行 1 エントリ（WorkEntry を 1 行の JSON にシリアライズ）
- 原則追記オンリー。履歴編集時のみ全書き換え（ADR-0025、書き換え前に .bak 作成）
- JSON 設定: `WriteIndented=false`（JSONL は 1 行）/ CamelCase / 日本語非エスケープ
  （`UnsafeRelaxedJsonEscaping`）/ Enum 文字列化（ADR-0019）
- 文字コード: UTF-8 BOM なし（PowerShell 等との互換性のため）

**JsonLinesStorage（IStorageService 実装）の挙動**:
- ファイルパスは業務日から決定: `logs/{yyyy-MM}.jsonl`（月次）
- `AppendAsync`: ディレクトリ存在保証 → 1 行にシリアライズ → `File.AppendAllTextAsync` で追記
- `ReadByBusinessDateAsync`: 月次ファイルを全行読み、`BusinessDate` が一致する行だけ抽出し
  `StartTime` 昇順にソートして返す（月次ファイルに複数業務日が混在するため）
- `OverwriteByBusinessDateAsync`（履歴編集用、ADR-0025）: ①`.bak` 退避 → ②既存から
  「対象業務日以外」の行を保持 → ③他日 + 編集後の対象日を結合しソート → ④全書き換え。
  月次ファイルの他業務日を消さないための「読み直して結合」方式
- Converter: `JsonStringEnumConverter`（Enum 文字列化）+ `DateTimeOffsetJsonConverter`

### 4.3 current.json のアトミック書き込み

進行中の状態（業務エントリ・作業エントリ）を `current.json` にスナップショット保存し、
起動時リカバリに使う（ADR-0012 アトミック書き込み）。`CurrentEntryJsonStorage`
（ICurrentEntryStorage 実装）が担う。

**書き込み手順（3 段階リネームでアトミック性を担保）**:
1. `current.json.tmp` に新内容を書き込む
2. 既存の `current.json` を `current.json.bak` にリネーム（退避）
3. `current.json.tmp` を `current.json` にリネーム（正式化）

**読み込み手順（フォールバック付き）**:
1. `current.json` を試す
2. 壊れている / 無ければ `current.json.bak` を試す（書き込み未完了からの復旧。Debug ログを出す）
3. どちらも無ければ `null`（初回起動 or 正常終了後）

**クリア**: 業務終了時は `ClearAsync` で `.json` / `.tmp` / `.bak` をすべて削除。
パース失敗・I/O エラーは握って `null` を返し、呼び出し側に判断を委ねる（起動を妨げない）。

---

## 5. 状態機械

### 5.1 状態と遷移

`TimeTracker`（Services）が 3 状態の状態機械を管理する。

```
        StartBusiness              StartTask
  Idle ─────────────▶ Ready ─────────────▶ Recording
   ▲                    │  ▲                    │
   │                    │  └────────────────────┘
   │      EndBusiness   │        EndTask
   └────────────────────┴──────────────
          EndBusiness（Recording からは EndTask を連鎖してから Idle へ、ADR-0021）
```

| 状態 | 意味 | 保持するエントリ |
|---|---|---|
| **Idle** | 業務未開始 | なし |
| **Ready** | 業務中・作業待機 | `CurrentBusinessEntry` |
| **Recording** | 業務中・作業中 | `CurrentBusinessEntry` + `CurrentWorkEntry` |

### 5.2 遷移メソッドと副作用

| メソッド | 遷移 | 主な副作用 |
|---|---|---|
| `StartBusinessAsync` | Idle → Ready | BusinessStart エントリ生成、current.json 保存 |
| `StartTaskAsync` | Ready → Recording | Work エントリ生成（業務日は業務エントリから継承）、current.json 保存 |
| `EndTaskAsync` | Recording → Ready | Work エントリの EndTime 確定 → JSONL 追記、current.json 保存 |
| `EndBusinessAsync` | Ready/Recording → Idle | （Recording なら EndTask 連鎖）BusinessStart の EndTime 確定 → JSONL 追記、current.json クリア |

- 各遷移メソッドは前提状態を満たさないと `InvalidOperationException` を投げる（防御的）
- 時刻取得は `Func<DateTimeOffset> _clock` 経由（テスト容易性のため注入可能）
- 業務日は業務開始時に `DateOnly.FromDateTime(now)` で確定し、作業はそれを継承

### 5.3 特殊操作（通常遷移外）

- `RestoreState(businessEntry, workEntry)`: 起動時リカバリ。current.json から読み込んだ
  状態を反映する。Idle 状態でのみ実行可。エントリの有無から状態（Idle/Ready/Recording）を決定
- `ForceReset()`: 状態チェックなしで Idle へ強制リセット。業務日跨ぎ処理で
  「前日の業務を確定させて Idle に戻す」用途

---

## 6. 主要サービス

Services 層のうち、ロジックの中核をなすもの。純粋ロジックは単体テスト対象（第 9 章）。

| サービス | 責務 | テスト |
|---|---|---|
| `TimeTracker` | 状態機械・進行中エントリ管理 | 未（将来候補） |
| `TicketHierarchy` | チケット親子ツリーの探索（GetRoots/GetChildren/HasChildren） | ✅ 純粋 |
| `ImportParser` | スマホ記録テキストのパース（`ParseResult`、不正行はスキップ） | ✅ 純粋 |
| `BusinessDayCalculator` | 業務日算出（cutoffHour 境界、深夜跨ぎ判定） | ✅ 純粋 |
| `TimeEntryAggregator` | 未同期エントリを日次×issue で合算し Redmine 送信用に整形 | ✅ fake |
| `BackupPlanner` | バックアップ判断ロジック（対象決定・分類・互換・.bak 命名） | ✅ 純粋 |
| `BackupService` | バックアップ ZIP の実 I/O（BackupPlanner に従う） | I/O |
| `SummaryService` | 期間集計（プロジェクト別・作業分類別、EndTime null はスキップ計数） | 未（将来候補） |
| `ExcelExportService` | 集計の Excel 出力（ClosedXML、3 シート） | I/O |
| `RedmineClient` | Redmine REST API 呼び出し（プロジェクト/チケット取得、time_entries 送信） | I/O |
| `ProjectRepository` | projects.json の読み書き（未存在時デフォルト生成） | I/O |
| `AppConfigLoader` | config.json の読み込み（壊れてもデフォルトで継続） | I/O |
| `JsonLinesStorage` | JSONL 永続化（IStorageService 実装） | I/O |
| `RecoveryService` | 起動時リカバリ・業務日跨ぎ処理の制御 | 未（将来候補） |
| `HotKeyManager` | グローバルホットキー（Win32 P/Invoke） | I/O |
| `IdleMonitor` | アイドル検知（記録し忘れ防止） | I/O |
| `LoggingSetup` | Serilog 初期化（v1.3.0） | 設定 |
| `ExceptionFormatter` | 例外のログ/表示整形（v1.3.0） | ✅ 純粋 |

### 6.1 インターフェースによる抽象化

永続化・リポジトリはインターフェース化され、ViewModel/Service はそれに依存する。
→IRedmineClientFactory 経由で抽象化済み (ADR-0040)

- `IStorageService`: 稼働記録の読み書き（AppendAsync / ReadByBusinessDateAsync / OverwriteByBusinessDateAsync）
- `IProjectRepository`: プロジェクトマスタの読み書き
- `ICurrentEntryStorage`: current.json の読み書き
- `IExcelExportService` / `ISummaryService`: Excel 出力 / 集計

一方 `RedmineClient` は具象を直接 new している箇所があり、抽象化は将来課題（第 11 章）。

---

## 7. UI 設計

### 7.1 画面一覧

| 画面 | 役割 |
|---|---|
| `MainWindow` | メイン。状態表示 + 操作ボタン（状態で動的切替）+ 今日の記録一覧 + メニュー |
| `TaskStartDialog` | 作業開始（作業内容・プロジェクト・作業分類の入力、ドリルダウン選択） |
| `SummaryWindow` | 月次集計表示 + Excel エクスポート |
| `ProjectMasterWindow` | プロジェクトマスタ編集（CRUD・論理削除） |
| `RedmineImportWindow` | Redmine からプロジェクト/チケット取得 |
| `RedmineSubmitWindow` | Redmine への time_entries 送信 |
| `ImportWindow` | スマホ記録の取り込み（一覧選択 + ドリルダウン編集） |
| `HistoryEditWindow` | 過去記録の編集 |
| `SettingsWindow` | 各種設定 |
| `BackupWindow` | バックアップ / インポート（v1.3.0） |
| `RecoveryDialog` / `BusinessDayDialog` | 起動時リカバリ / 業務日跨ぎ確認 |

### 7.2 MVVM とチケット階層ドリルダウン

大量チケット（1000 超）に対応するため、作業分類の選択を「階層ドリルダウン」で行う
（ADR-0033 / Phase 9）。共通部品として以下を全画面（作業開始 / 履歴編集 / スマホ取込）で使う。

- `DrillItem`: 選択肢 1 件（DisplayName / TicketId? / HasChildren / IsSelectable / 📁マーク表示）
- `DrillLevelViewModel`: 1 階層分の選択ボックス（Options + Selected、PropertyChanged で通知）
- 根直下 → 子 → 孫… と、選択に応じて動的に選択ボックスを増やす方式
- 末端判定は `DrillItem.IsSelectable`。リーフでないチケットは 📁 付きで表示

### 7.3 常駐・操作（4 経路）

タスクトレイ常駐（× で格納、明示終了）、グローバルホットキー
（Ctrl+Shift+Alt+S/E/W、ADR-0026）、トレイメニュー、アイドルリマインダー（ADR-0027）。

---

## 8. スマホ連携（PWA）

外出先記録用の別アプリ「WorkLogger Mobile」（PWA、別リポジトリ / GitHub Pages 配信）。

- **記録**: localStorage に保存（`wl_current` = 作業中、`wl_log` = 完了記録配列）
- **時刻形式**: `yyyy/MM/dd H:mm:ss JST`（PC 側 `ImportParser` と互換）
- **連携フロー**: PWA で記録 → Teams 用テキストをコピー → Teams 送信 → PC で貼り付け →
  `ImportParser` で解析 → ドリルダウンで分類 → JSONL 追記
- **データ形式**: `作業内容,開始,終了`（カンマ区切り、1 行 1 レコード。内容にカンマ不可）
- **状態機械**: 作業中の二重開始・空終了を防止（PC 版 TimeTracker の簡易再現）

詳細な利用手順は `docs/USER_MANUAL.md` 第 10 章を参照。

---

## 9. 品質基盤（ログ・例外・テスト）v1.3.0

### 9.1 単体テスト

- xUnit v3（Microsoft.Testing.Platform ランナー）。テストプロジェクトは `WorkLogger.Tests`
- 方針: 純粋ロジックを重点的にテストし、I/O・UI は手動確認とする（ADR-0034）
- 対象: `TicketHierarchy` / `ImportParser` / `BusinessDayCalculator` /
  `TimeEntryAggregator`（fake 注入）/ `BackupPlanner` / `ExceptionFormatter` 等（計 97 テスト）
- 依存ありサービスは手書き fake で差し替え（Moq 等は不採用、KISS）

### 9.2 ログ（Serilog）

- `LoggingSetup` が起動時に静的 `Log.Logger` を初期化（ADR-0022）
- 出力先 `app-logs/`（稼働記録と分離）、日次ローテーション、31 日保持
- 起動・終了・例外を記録。終了時 `CloseAndFlush`

### 9.3 例外処理

3 系統のグローバル例外ハンドラを登録（ADR-0023）。整形は純粋関数 `ExceptionFormatter`。

| 系統 | 対象 | 挙動 |
|---|---|---|
| `DispatcherUnhandledException` | UI スレッド | Fatal ログ → 通知 → `Shutdown(1)` で綺麗に終了 |
| `AppDomain.UnhandledException` | 非 UI スレッド | Fatal ログ → CloseAndFlush → プロセス終了 |
| `TaskScheduler.UnobservedTaskException` | 未観測 Task | Error ログ → `SetObserved()` で継続 |

---

## 10. バックアップ / インポート（v1.3.0）

設定・データを ZIP でバックアップし、別環境へ移行する機能（ADR-0039）。

- **判断ロジック**は純粋関数 `BackupPlanner` に集約（対象決定 / 分類 / 互換判定 / .bak 命名）
- **実 I/O・ZIP** は `BackupService`（BackupPlanner に従うだけの薄い層）
- **エクスポート**: スコープ選択式（設定 / プロジェクト / 稼働記録）→ `manifest.json` 同梱 ZIP
- **インポート**: ZIP または単体 JSON（config/projects、ファイル名で判定）。
  互換バージョンを検証し、上書き前にタイムスタンプ付き .bak を必ず作成

---

## 11. 設計原則と既知の負債

### 11.1 設計原則

- **SOLID / 関心の分離**: 永続化・ロジック・UI を層で分離
- **不変性**: データは record 中心。状態変更は with 式で新インスタンス生成
- **YAGNI / KISS**: DI コンテナ・モックライブラリを入れず、手動注入・手書き fake で足りる範囲に留める
- **テスタビリティ**: 時刻は `Func<DateTimeOffset>` 注入、判断ロジックを純粋関数に切り出す
- **意図した先送り**: 対応しない判断も ADR に明文化して放置しない

### 11.2 既知の負債（ADR で追認済み）

| 項目 | 内容 | ADR |
|---|---|---|
| リポジトリ構成 | 本体がリポジトリ直下（テストを DefaultItemExcludes で除外）。src/tests 分離は先送り | 0034 |
| オフセット | BusinessDayCalculator が壁時計時刻で判定（JST 前提の暗黙契約） | 0036 |

---

## 変更履歴

| 日付 | バージョン | 変更内容 |
|---|---|---|
| 2026-07-03 | v0.1 | 初版スケルトン作成 |
| 2026-07-17 | v1.3.0 | 全 Phase + v1.3.0 完成時点の実態を反映して全面改訂 |
| 2026-07-17 | v1.3.1 | 負債精算(バッチB): RedmineClient を IRedmineClientFactory で抽象化、3VMをテスト可能化 (ADR-0040) |
| 2026-07-17 | v1.4.0 | 負債精算(バッチC-2): config/projects を conf/ へ統一、config に SchemaVersion 付与、旧位置から起動時自動移行 (ADR-0041、ADR-0004/0023 を Supersede) |
