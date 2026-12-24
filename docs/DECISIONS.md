# WorkLogger 設計判断記録 (Architecture Decision Records)

本ドキュメントは、WorkLogger プロジェクトにおける重要な設計判断を、ADR
(Architecture Decision Record) 形式で記録するものである。

各判断について「文脈 (Context)」「決定 (Decision)」「結果 (Consequences)」
「代替案 (Alternatives)」を記録する。将来の自分が判断を見直す際、または
過去の判断根拠を辿る際の一次情報として機能させる。

- **プロジェクト**: WorkLogger (個人開発)
- **開始日**: 2026-07-03
- **著者**: Hexia
- **Phase 1 設計確定日**: 2026-07-03

---

## ADR インデックス

| # | タイトル | Status |
|---|---|---|
| ADR-0001 | フレームワークに .NET 10 + WPF を採用 | Accepted |
| ADR-0002 | C# のモダン機能 (record / file-scoped namespace / nullable) を全面採用 | Accepted |
| ADR-0003 | データ永続化フォーマットに JSON Lines を採用 | Accepted |
| ADR-0004 | データ保存先を exe 同梱の `./data` とし、config.json で変更可能にする | Accepted |
| ADR-0005 | JSON シリアライザに System.Text.Json を採用 | Accepted |
| ADR-0006 | 時刻型に DateTimeOffset を採用 | Accepted |
| ADR-0007 | 業務日概念を導入し BusinessDate フィールドとして持つ | Accepted |
| ADR-0008 | 業務日切り替わり時刻を businessDayCutoffHour として設定可能にする | Accepted |
| ADR-0009 | BusinessStart/End をペア管理 (1 エントリ) とする | Accepted |
| ADR-0010 | 単一タスクモデルを採用しつつ IsBackground フィールドを準備する | Accepted |
| ADR-0011 | 一時停止機能は実装せず、割り込み記録方式とする | Accepted |
| ADR-0012 | current.json はアトミック書き込みとする | Accepted |
| ADR-0013 | 稼働ログは月次ファイルに分割する | Accepted |
| ADR-0014 | 2 重起動禁止を Mutex 方式で実装する | Accepted |
| ADR-0015 | 初期実装はコードビハインドで進め、後段で MVVM に移行する | Accepted |
| ADR-0016 | Phase 1 ではプロジェクトマスタは手動編集の JSON とする | Accepted |
| ADR-0017 | 起動時リカバリは 4 選択肢のダイアログ方式とする | Accepted |
| ADR-0018 | 業務再開時に同日判定ダイアログを表示する | Accepted |
| ADR-0019 | Enum は文字列シリアライズし、日本語エスケープを行わない | Accepted |
| ADR-0020 | JSONL→CSV 変換ツールは別プロジェクトとして開発する | Accepted |
| ADR-0021 | Recording 状態での業務終了イベント発生時の挙動 | Accepted |
| ADR-0022 | 絵文字はモノクロ表示のまま維持し、Phase 2 で自前アイコンに移行 | Accepted |
| ADR-0023 | ファイルの 3 分類と LogsDirectory 分離 (Phase 3-A) | ✅ Accepted |
| ADR-0024 | プロジェクトの論理削除と UI 設計 (Phase 3-B) | ✅ Accepted |
| ADR-0025 | 履歴編集と JSONL 書き換え (Phase 3-C) | ✅ Accepted |
| ADR-0026 | グローバルホットキーと設定 UI (Phase 4) | ✅ Accepted |
| ADR-0027 | アイドルリマインダー (記録し忘れ防止、Phase 5) | ✅ Accepted |
| ADR-0028 | 配布形態と設定ファイルの保護 (2026-07-10) | ✅ Accepted |
| ADR-0029 | Redmine プロジェクト取得 (Phase 6-D) | ✅ Accepted |
| ADR-0030 | Activity 構造化 (作業分類＝チケット、Phase 6.5) | ✅ Accepted |
| ADR-0031 | time_entries 書き込み (Phase 7、最終ゴール) | ✅ Accepted |
| ADR-0032 | スマホ記録の取り込み (Phase 8、実験) — 設計 | ✅ Accepted |
| ADR-0033 | スマホ取り込み画面の作業分類をドリルダウン化 (方針C) | ✅ Accepted |
| ADR-0034 | xUnit v3 テストプロジェクト導入、本体はリポジトリ直下のまま暫定運用 | ✅ Accepted |
| ADR-0035 | 時刻の逆転 (start > end) を検証しない (現状仕様の追認) | ✅ Accepted (現状追認) |
| ADR-0036 | BusinessDayCalculator は壁時計時刻で判定する (オフセット暗黙契約の追認) | ✅ Accepted (現状追認) |
| ADR-0037 | TimeEntryAggregator は IsBackground を集計除外しない (現状仕様の追認) | ✅ Accepted (現状追認) |
| ADR-0038 | 集計時間の丸めは Math.Round 既定 (銀行丸め / ToEven) を採用 | ✅ Accepted (現状追認) |
| ADR-0039 | 設定/データのバックアップ・インポート機能を追加 | ✅ Accepted |
| ADR-0040 | RedmineClient をファクトリ経由で抽象化する | ✅ Accepted |
| ADR-0041 | config.json の Version 付与と保存場所の conf/ 配下統一 | ✅ Accepted |
| ADR-0042 | Redmine URL を config へ分離（APIキーのみ暗号化）| ✅ Accepted |
| ADR-0043 | 集計拡張 — 週次ビュー（月曜始まり・第N週）と前月比（総計＋プロジェクト別）| ✅ Accepted |
| ADR-0044 | 履歴編集の同期状態と Redmine 送信結果の照合 | ✅ Accepted |

---

## ADR-0001: フレームワークに .NET 10 + WPF を採用

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
Hexia の稼働記録ツールを実装するにあたり、以下の要件がある。

- Windows 環境で動作すること (会社 PC・自宅 PC いずれも Windows)
- GUI を持つデスクトップアプリであること
- 開発者本人 (Hexia) が C# 学習中であり、教材が豊富であること
- 長期サポートが受けられること (個人ツールとして長く使いたい)

### Decision
**フレームワークは .NET 10 (LTS) を採用し、UI フレームワークとして WPF を選択する。**

- `<TargetFramework>net10.0-windows</TargetFramework>`
- `<UseWPF>true</UseWPF>`

### Consequences

**Positive**
- .NET 10 は LTS で 2028 年 11 月までサポートされる
- WPF は情報量が豊富で、Microsoft Learn の公式チュートリアルが整っている
- XAML によるデータバインディング/MVVM の学習が可能 (将来の資産)
- Visual Studio 2026 Community で無料開発できる

**Negative**
- WPF は Windows 専用のため、macOS/Linux では動かない
- 将来クロスプラットフォーム化する場合は Avalonia UI か .NET MAUI への移行が必要

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| WinForms | 学習資産としての価値が低い。データバインディング等のモダンな仕組みが弱い |
| .NET MAUI | クロスプラットフォームの利点があるが、WPF より情報が少なく学習コストが高い |
| Avalonia UI | クロスプラットフォームだが、日本語情報が乏しい |
| Electron | 個人ツールとしてはオーバーキル。JavaScript 学習の意欲もない |

---

## ADR-0002: C# のモダン機能 (record / file-scoped namespace / nullable) を全面採用

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
C# は年次バージョンアップでモダン機能が頻繁に追加されている。
Phase 1 のデータモデルは不変オブジェクト中心で、null 安全性も担保したい。

### Decision
以下の C# モダン機能を全面採用する。

- **`record` 型**: データクラス (WorkEntry, ProjectMaster, AppConfig 等)
- **ファイルスコープ namespace**: `namespace WorkLogger.Models;` の形式
- **Nullable 参照型**: `<Nullable>enable</Nullable>` を維持、`string?` を明示
- **`ImplicitUsings`**: 有効化 (よく使う `using` を暗黙化)
- **プライマリコンストラクタ**: `public record WorkEntry(Guid Id, ...)` の形式

### Consequences

**Positive**
- コード量が減り、意図が明確になる
- Null 安全性がコンパイル時に担保される
- 値等価性・イミュータブル性が自動で得られる (record)

**Negative**
- 古い C# 情報 (2020 年以前の書き方) との差異が大きい
- AI (Copilot 等) が古い書き方を提案してくる場合がある → その都度モダン化する

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 従来の class + プロパティ | 冗長。record の恩恵を捨てる理由がない |
| Nullable 無効化 | Null 安全性を捨てるのは近年の C# の思想に反する |

---

## ADR-0003: データ永続化フォーマットに JSON Lines を採用

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0013, ADR-0020

### Context
稼働記録は 1 日数エントリ〜数十エントリが発生し、月次で数百エントリ規模となる。
以下を満たすフォーマットが必要:

- 追記オンリーで信頼性が高い
- クラッシュ時にファイル全体が破損しない
- PowerShell 7 から読み書きしやすい (Hexia の主力ツール)
- 人間が直接見て理解できる (エディタで開ける)
- 将来の集計処理でストリーム処理しやすい

### Decision
**JSON Lines 形式 (`.jsonl`) を採用する。** 1 行 1 エントリ、改行区切り、UTF-8 (BOM なし)。

例:
```jsonl
{"id":"...","type":"Work","startTime":"2026-07-03T09:00:00+09:00",...}
{"id":"...","type":"Work","startTime":"2026-07-03T10:30:00+09:00",...}
```

### Consequences

**Positive**
- 追記だけで書き込みが完了 (`File.AppendAllTextAsync`)
- 最終行が壊れても他の行は生存
- `Get-Content *.jsonl | ForEach-Object { $_ | ConvertFrom-Json }` で PS7 集計可能
- `git diff` で差分が行単位で見える (バックアップ管理時)
- ストリーム処理が容易

**Negative**
- 標準 JSON の配列構造ではないため、JSON パーサに直接食わせられない
- ファイル末尾に改行がないと最終行が読めないツールがある → 必ず改行付きで追記

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 通常の JSON 配列 (`[...]`) | 追記時に閉じカッコを一度削って書き直す必要があり、破損リスクが高い |
| CSV | 人間可読だが構造データ (nullable, ネスト) の表現が苦しい |
| SQLite | 高機能だが Phase 1 では過剰。将来遊ぶ用に取っておく |
| XML | 冗長、扱いにくい |

---

## ADR-0004: データ保存先を exe 同梱の `./data` とし、config.json で変更可能にする

- **Status**: 🔄 Superseded by ADR-0041 (config 配置部分)
- **Date**: 2026-07-03

### Context
Hexia の要望として以下があった:

- 記録ファイルには直接アクセスしたい (エディタで開いて確認したい)
- `%APPDATA%` は隠れフォルダで探しづらい
- できれば自由に設定できる方が理想的

一方、Windows 標準の慣習に従うなら `%APPDATA%\WorkLogger\` である。

### Decision
**exe 同梱の `./data` フォルダをデフォルトの保存先とする。** `config.json` の
`dataDirectory` フィールドで変更可能とする。

```
<exeフォルダ>/
├─ WorkLogger.exe
├─ config.json               ← dataDirectory を指定
└─ data/                     ← デフォルトの保存先
    ├─ projects.json
    ├─ current.json
    └─ logs/
        └─ 2026-07.jsonl
```

`dataDirectory` は絶対パスも相対パスも受け付ける (相対の場合は exe フォルダ基準)。

### Consequences

**Positive**
- ポータブル動作 (exe フォルダ丸ごとコピーで移動可能)
- Hexia がエクスプローラで直接たどり着ける
- `C:\WorkLog\` などのわかりやすい場所にも変更可能
- OneDrive 同期の有無を任意に選べる

**Negative**
- Windows 慣習 (`%APPDATA%`) からは外れる
- exe を Program Files 等の書き込み権限のない場所に置くと `./data` に書けない
  → 対策: 起動時に書き込み可否をチェックし、失敗時は警告

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| `%APPDATA%\WorkLogger\` | 標準的だが「たどり着きにくい」という Hexia 要件に反する |
| `%LOCALAPPDATA%\WorkLogger\` | 同上。OneDrive 同期対象外の利点はあるが優先度低 |
| `C:\WorkLog\` 固定 | 固定は柔軟性がなく却下。ただし config で指定可能 |
| ユーザーのドキュメントフォルダ | OneDrive 同期の影響を受けやすい |

#### 更新 (v1.4.0 / 2026-07-17): config の配置を conf/ 配下へ移動
本 ADR の「config.json を exe 直下に置く」判断のうち **配置部分を ADR-0041 で Supersede** する。
config.json は exe 直下 conf/ フォルダへ移し、projects.json と
同居させる (移行は起動時フォールバック + Copy 昇格、旧ファイルは残置)。
なお dataDirectory を config で変更可能とする点、exe フォルダ基準でポータブルに
動作させる思想自体は維持する (conf/ も exe 相対で固定)。

---

## ADR-0005: JSON シリアライザに System.Text.Json を採用

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0019

### Context
.NET には JSON シリアライザとして 2 大選択肢がある:

- `System.Text.Json`: .NET 標準、高速、モダンな設計
- `Newtonsoft.Json`: 長年のデファクト、機能豊富、参考情報が多い

### Decision
**`System.Text.Json` を採用する。** 追加パッケージなし、標準ライブラリのみで完結させる。

`DateOnly` は独自 `JsonConverter` を実装する。

### Consequences

**Positive**
- NuGet パッケージ依存が減る (バージョン管理の負担軽減)
- パフォーマンスが良い
- 最新の C# 機能 (record, source generator 等) との親和性が高い
- Microsoft の標準路線に乗れる

**Negative**
- `DateOnly` 対応が標準では弱く、カスタムコンバータが必要
- 一部の柔軟性 (dynamic 型対応等) は Newtonsoft.Json より劣る

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| Newtonsoft.Json | Phase 1 で必要な機能は System.Text.Json で足りる。パッケージ依存を増やす理由がない |
| Utf8Json 等サードパーティ | メンテナンス性リスク |

---

## ADR-0006: 時刻型に DateTimeOffset を採用

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
時刻を保存する型として C# には以下の選択肢がある:

- `DateTime`: タイムゾーン情報なし (Kind で区別するが曖昧)
- `DateTimeOffset`: UTC からのオフセット情報を保持
- `DateOnly` / `TimeOnly`: 日付のみ / 時刻のみ (.NET 6 以降)

将来の海外拠点勤務、サマータイム跨ぎ、タイムゾーン変更等を考慮すると、
時刻はタイムゾーン情報とセットで保存すべき。

### Decision
- **時刻の保存**: `DateTimeOffset` を使用
- **業務日の保存**: `DateOnly` を使用 (時刻情報を持たせない意図を型で表現)
- **経過時間**: `TimeSpan` を使用

### Consequences

**Positive**
- タイムゾーン情報の欠落が起きない
- ISO 8601 形式 (`2026-07-03T09:00:00+09:00`) で自然にシリアライズされる
- サマータイム跨ぎでも計算が正しい
- 業務日は `DateOnly` で意図が明確

**Negative**
- `DateTime` を期待する外部ライブラリと組み合わせる際に変換が必要
- `DateOnly` は `System.Text.Json` の標準対応が弱く、カスタムコンバータが必要

### 実装時の発見 (2026-07-06)

Phase 1 実装中に以下を発見した。設計時の想定を修正する。

#### 発見 1: `DateOnly` は `System.Text.Json` の標準対応済み

.NET 8 以降 (本プロジェクトは .NET 10) では、`System.Text.Json` が `DateOnly` を
標準サポートしており、カスタムコンバータは不要だった。

- 出力形式: `"2026-07-06"` (ISO 8601 準拠、意図通り)
- **判断**: `DateOnlyJsonConverter` の実装は不要と判断し、実装しない

#### 発見 2: `DateTimeOffset` の精度が過剰

標準シリアライザは `DateTimeOffset` をマイクロ秒精度 (7桁) で出力する。

- 標準出力例: `"2026-07-06T09:49:55.3072535+09:00"`
- 稼働時間記録用途では**秒精度で十分**であり、以下の理由から秒精度に丸める:
    - 人間可読性の維持 (ログ目視時)
    - 集計時の秒未満誤差回避
    - JSONL ファイルの可読性向上

- **判断**: `DateTimeOffsetJsonConverter` を新規実装し、秒精度に丸める
- 出力形式: `"2026-07-06T09:54:05+09:00"`

#### 修正されたコンバータ実装方針

| 型 | 当初計画 | 実装後 |
|---|---|---|
| `DateOnly` | カスタムコンバータ実装 | 標準対応で不要 |
| `DateTimeOffset` | 標準対応で対応不要 | **カスタムコンバータ実装** (精度制御のため) |

**ADR-0006 の Negative 項目 "`DateOnly` は `System.Text.Json` の標準対応が弱く、
カスタムコンバータが必要" は誤りだった。** ただし ADR は履歴として保持し、
本セクションで訂正する運用とする。

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| `DateTime` (Local) | タイムゾーン情報が失われる |
| `DateTime` (UTC) + 別途 TZ | 冗長。DateTimeOffset で一体管理できる |
| Unix タイムスタンプ | 人間可読性が失われる |

---

## ADR-0007: 業務日概念を導入し BusinessDate フィールドとして持つ

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0008, ADR-0009

### Context
以下のようなケースを自然に扱いたい:

- 22:00 に業務終了 → 通常
- 25:00 (翌 01:00) に業務終了 → 「昨日の業務」として扱いたい
- 集計時は「暦の日付」ではなく「業務としての 1 日」で集計したい

### Decision
**`WorkEntry.BusinessDate` フィールド (`DateOnly` 型) を追加し、業務日を明示的に保持する。**

- 業務開始 (`BusinessStart`) の日付を業務日とする
- 業務日を跨ぐエントリも、業務開始時の日付として記録される
- 集計 (Phase 3) では `BusinessDate` を軸にする

### Consequences

**Positive**
- 深夜業務が自然に「その日の業務」として集計される
- ユーザーの直感 (「昨日仕事した」= 昨日の業務日) と一致
- 型で意図が表現される (`DateOnly`)

**Negative**
- `BusinessDate` を導出値ではなく永続フィールドとして持つため、生成ロジックが必要
- 業務再開時 (ADR-0018) の判定ロジックがやや複雑になる

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 業務日を持たず、`StartTime.Date` で代用 | 深夜跨ぎで破綻する |
| 業務日を毎回計算で導出 | 導出ルールが複雑化し、集計時のパフォーマンス問題も懸念 |

---

## ADR-0008: 業務日切り替わり時刻を businessDayCutoffHour として設定可能にする

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0007

### Context
「業務日」の切り替わりをどう定義するか。単純に 00:00 を境にすると、
25:00 まで働いた場合が翌日扱いになり、直感と合わない。

一方、「業務終了マークが押されるまで昨日」だと、押し忘れた場合に永久に
昨日が続くリスクがある。

### Decision
**`config.json` に `businessDayCutoffHour` (デフォルト 5) を追加し、
その時刻を境に業務日を判定する。**

- 現在時刻が cutoff 未満で、前日の業務が未終了 → **警告なしで前日として継続**
- 現在時刻が cutoff 以上で、前日の業務が未終了 → **締め忘れ警告ダイアログ**

### Consequences

**Positive**
- 深夜 4 時までの残業は自然に「前日の業務」
- 朝 5 時以降に前日の未終了が残っていれば締め忘れと判定できる
- Hexia の勤務スタイルに合わせて調整可能

**Negative**
- cutoff 直前の切り替わりが体感とズレる可能性 (境界問題)
- 徹夜勤務では cutoff を跨ぐため、必ずダイアログが出る

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 00:00 固定 | 深夜業務が翌日扱いになり不自然 |
| 業務終了マークのみで判定 | 押し忘れ耐性がない |
| 就寝時間ベース (前回操作からの経過時間) | 実装複雑、ユーザー体験の予測性が悪い |

---

## ADR-0009: BusinessStart/End をペア管理 (1 エントリ) とする

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0007

### Context
業務開始と業務終了を、どうデータモデルで表現するか。

- 案 A: 独立した 2 つのエントリ (`BusinessStart` と `BusinessEnd`)
- 案 B: 1 つのエントリで start/end を持つ (ペア管理)

### Decision
**案 B (ペア管理) を採用する。** `WorkEntry` (Type = `BusinessStart`) 1 件で
業務全体を表現し、`StartTime` に業務開始時刻、`EndTime` に業務終了時刻を格納する。

`EntryType.BusinessEnd` は使用しない (Enum 定義には残すが Phase 1 では未使用)。

### Consequences

**Positive**
- 「1 業務日 = 1 BusinessStart エントリ」で構造が明快
- 業務時間の計算が `EndTime - StartTime` で一発
- 集計ロジックがシンプル

**Negative**
- 業務中は `EndTime = null` の状態が存在する (`current.json` で管理)
- 業務再開 (ADR-0018) 時は新規 BusinessStart エントリを追加する必要がある

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 独立マーク (案 A) | 集計時に開始と終了をペアリングする処理が必要で冗長 |

---

## ADR-0010: 単一タスクモデルを採用しつつ IsBackground フィールドを準備する

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0011

### Context
「会議中に裏で作業」のような同時並行タスクをどう扱うか。3 案を検討した:

- α: 単一タスクモデル (同時に 1 つの作業しか記録できない)
- β: フラグ付き並行 (`IsBackground` フィールドで背景タスクを表現)
- γ: 完全並行 (複数エントリを時刻重複で持つ)

### Decision
**Phase 1 は単一タスクモデル (α) で実装する。ただしデータモデルには
`IsBackground` フィールドを追加しておき、将来 β へ移行できる余地を残す。**

- Phase 1: `IsBackground` は常に `false` で書き込む。UI にも出さない
- Phase 8 以降: `IsBackground = true` のエントリを許可する UI を追加

### Consequences

**Positive**
- Phase 1 の状態機械がシンプル
- 将来の拡張時にデータマイグレーションが不要 (フィールドが既に存在)
- Redmine 工数登録との親和性 (時刻重複がない前提の Redmine 標準運用に合う)

**Negative**
- Phase 1 では並行作業を厳密には記録できない (メモ欄で補完する運用)

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| α のみ (フィールドも準備しない) | 将来 β へ移行する際にデータマイグレーションが必要 |
| β を Phase 1 から実装 | 状態機械が複雑化し学習コストが増す |
| γ (完全並行) | UI/状態管理の複雑度が桁違い。個人ツールとして過剰 |

---

## ADR-0011: 一時停止機能は実装せず、割り込み記録方式とする

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0010

### Context
作業中に突発の会議が入った場合、どう記録するか。

- 案 A: 一時停止機能 (作業を pause → 会議記録 → 元の作業を resume)
- 案 B: 割り込み記録 (作業終了 → 会議開始 → 会議終了 → 新規に作業再開)
- 案 C: タスクスタック (作業を push → 会議 → pop で復帰)

### Decision
**案 B (割り込み記録) を採用する。** 一時停止機能は Phase 1 では実装しない。

- 割り込み時は現在の作業を終了し、新規エントリとして次の作業を開始する
- 「連続していた作業」情報が必要になれば、Phase 2 以降で
  `ContinuedFromId` フィールドの追加を検討する

### Consequences

**Positive**
- 状態機械が単純 (`Ready` / `Recording` の 2 状態のみ)
- 記録されるデータは Redmine 連携時にそのまま使える
- 実装コストが低い

**Negative**
- 「同じ作業を分断した」情報がデータに残らない
- Phase 2 以降で「直前の作業をワンクリック再開」機能で緩和予定

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 案 A (一時停止) | 状態機械が複雑化、pause 中の扱いが特殊ケースになる |
| 案 C (タスクスタック) | UI が複雑、個人ツールとして過剰 |

---

## ADR-0012: current.json はアトミック書き込みとする

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
`current.json` は記録中エントリを保持するファイルで、アプリのクラッシュ時
に唯一の情報源となる。書き込み中にクラッシュした場合、ファイル自体が破損
すると Phase 1 のリカバリ機構が機能しない。

### Decision
**`current.json` の書き込みは以下のアトミック手順で行う:**

1. `current.json.tmp` に新しい内容を書き込む
2. 既存の `current.json` を `current.json.bak` にリネーム
3. `current.json.tmp` を `current.json` にリネーム
4. `current.json.bak` を削除

読み込み時にステップ 2-3 の中間状態を検出したら、`.bak` からロールバックする。

### Consequences

**Positive**
- 書き込み中クラッシュでも `current.json` が壊れない
- 書き込み前後のいずれかの状態が必ず取得できる

**Negative**
- 書き込みコストが約 3 倍になる (ただし数 KB のファイルなので実害なし)
- リカバリロジックが `.bak` の存在チェックを含む

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 直接上書き | 書き込み中クラッシュで破損リスク |
| ジャーナルファイル方式 | 過剰 (SQLite 相当の実装コスト) |

---

## ADR-0013: 稼働ログは月次ファイルに分割する

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0003

### Context
稼働ログを 1 ファイルにまとめると、長期利用でファイルサイズが肥大化する。
一方、日次ファイルは細かすぎてファイル数が爆発する。

### Decision
**月次ファイル `logs/YYYY-MM.jsonl` に分割する。**

- 業務日 (`BusinessDate`) の年月でファイルを決定する
- 深夜跨ぎエントリも業務日ベースで格納される (暦日ではない)

### Consequences

**Positive**
- 月次単位で扱いやすい (月次工数報告と自然に一致)
- 1 ファイルあたり数百 KB 程度に収まる想定
- 過去月ファイルは基本的に追記されず、バックアップが容易

**Negative**
- 月替わりのタイミングで新規ファイル作成処理が必要
- 稀に月跨ぎの深夜業務が発生した場合、業務日ベースで前月ファイルに書き込む
  必要がある (実装時に注意)

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 単一ファイル | 長期利用でファイルサイズ肥大化 |
| 日次ファイル | ファイル数が過多。集計時にファイル横断処理が煩雑 |
| 年次ファイル | 1 ファイルが大きくなりすぎる |

---

## ADR-0014: 2 重起動禁止を Mutex 方式で実装する

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
アプリを 2 重起動されると、以下の問題が発生する:

- `current.json` への同時書き込みで競合
- 状態機械が 2 つ独立して動く
- ユーザーが「どちらのウィンドウで作業したか」わからなくなる

### Decision
**アプリ起動時にグローバル Mutex を取得する方式で 2 重起動を防止する。**

```csharp
_appMutex = new Mutex(true, "Global\\WorkLogger_SingleInstance", out bool isFirst);
if (!isFirst)
{
    MessageBox.Show("WorkLogger は既に起動しています。");
    Shutdown();
    return;
}
```

### Consequences

**Positive**
- 同時実行問題を根本的に防げる
- 実装が数行で済む

**Negative**
- 2 重起動時に「起動中」のウィンドウを前面に持ってくる処理は別途必要 (Phase 2)
- Mutex がリークすると次回起動できない (通常は OS がクリーンアップ)

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| ファイルロック方式 | Mutex より脆弱 (ロックファイルの残留リスク) |
| プロセス列挙で検出 | Mutex より低レベルで扱いが煩雑 |
| 2 重起動を許容 | 上記の競合問題を許容できない |

---

## ADR-0015: 初期実装はコードビハインドで進め、後段で MVVM に移行する

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
WPF の実装スタイルは大きく 2 択:

- コードビハインド: `MainWindow.xaml.cs` に直接ロジックを書く
- MVVM (Model-View-ViewModel): データバインディング経由でロジックを分離

MVVM は実務標準だが、`INotifyPropertyChanged`、`ICommand`、
`DependencyProperty` 等の概念を最初から学ぶのは負担が大きい。

### Decision
**Phase 1 前半はコードビハインドで進める。Phase 1 後半 or Phase 2 で
MVVM へリファクタリングする。**

- まず動くものを作り、WPF/XAML の基礎感覚を掴む
- リファクタとして MVVM に移行することで、両パターンの差異を実感できる
- MVVM 移行時にサービス層とロジック層の分離が自然に整理される

### Consequences

**Positive**
- 学習カーブが緩やか
- 動くものが早期に得られ、モチベーション維持に寄与
- 「なぜ MVVM が必要か」を体感してから移行できる (深い理解)

**Negative**
- 一度書いたコードを書き直す手間がある
- MVVM 移行時にビュー/ロジック分離を意識しないと、コードビハインドのまま
  肥大化するリスク → 意識的にリファクタする

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 最初から MVVM | 学習コストが高く、Phase 1 完了が遠のく |
| コードビハインドのまま | 中規模化した際に保守性が破綻する |

---

## ADR-0016: Phase 1 ではプロジェクトマスタは手動編集の JSON とする

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
プロジェクト・作業分類マスタをどう管理するか。GUI で編集できると理想的
だが、Phase 1 のスコープが膨らむ。

### Decision
**Phase 1 では `projects.json` を手動編集する運用とする。** GUI での編集
機能は Phase 3 以降で追加する。

- アプリはマスタを読み込むのみ (書き込まない)
- マスタ変更後はアプリ再起動で反映
- 初回起動時、`projects.json` が存在しなければサンプルデータで自動生成

### Consequences

**Positive**
- Phase 1 の実装コストを抑えられる
- Hexia は JSON 直接編集に慣れている (Bash/PS7 使い)
- 将来の Redmine 連携時、マスタ自動生成に置き換えやすい

**Negative**
- マスタ変更時にアプリ再起動が必要
- JSON 編集ミスでアプリ起動不能になるリスク → バリデーション実装で緩和

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| GUI 編集を Phase 1 で実装 | Phase 1 スコープ超過 |
| ハードコード | 案件が変わるたびに再ビルド必要 |

---

## ADR-0017: 起動時リカバリは 4 選択肢のダイアログ方式とする

- **Status**: Accepted
- **Date**: 2026-07-03

### Context
アプリが `current.json` を残したまま終了 (クラッシュや強制終了) した場合、
次回起動時に未終了エントリをどう扱うか。

### Decision
**起動時に `current.json` を検出したら、以下 4 択のダイアログを表示する:**

1. 前回の推定時刻 (最終保存時刻など) で終了扱いにする
2. 現在時刻で終了扱いにする
3. そのまま続行する (今も作業中扱い)
4. 破棄する (今回の記録は削除)

### Consequences

**Positive**
- ユーザー判断で柔軟に対処可能
- 「間違いなく破棄したい」ケースも「そのまま続けたい」ケースも対応

**Negative**
- ダイアログ実装コストがそれなりにかかる
- 「推定時刻」の算出ロジックが必要 (`current.json` の最終更新時刻を使う想定)

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 自動リカバリ (ダイアログなし) | ユーザーの意図と合わない結果になるリスク |
| 常に破棄 | 実務で使えない (数時間の記録が消える可能性) |
| 常に継続 | 「クラッシュ後 8 時間放置」等で膨大な誤記録が発生 |

---

## ADR-0018: 業務再開時に同日判定ダイアログを表示する

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0007, ADR-0009

### Context
「業務終了マークを押した後、やっぱりもう少し作業する」ケースがある。
このとき、同日の業務として続きに記録するのか、別業務日として扱うのかを
決める必要がある。

### Decision
**業務再開時 (業務終了後の再度の業務開始) に、同日判定ダイアログを表示する:**

- 選択肢 1: 同じ業務日として追加記録する (今日の合計に加算)
- 選択肢 2: 別業務日として開始する (推奨しない旨を明記)

デフォルト選択は「同じ業務日」。

### Consequences

**Positive**
- Hexia の実運用 (「締めたけどやっぱやる」) に自然に対応
- 業務日概念 (ADR-0007) と整合的

**Negative**
- ダイアログ実装コスト
- 「別業務日」を選択したケースの集計ロジックが特殊化する

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| ダイアログなし (常に同日) | 別日にしたいケース (深夜跨ぎで実際は翌日等) に対応できない |
| ダイアログなし (常に別日) | 短時間の追加作業でも別日扱いになり集計が汚れる |

---

## ADR-0019: Enum は文字列シリアライズし、日本語エスケープを行わない

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0005

### Context
`System.Text.Json` のデフォルト設定では以下の挙動となる:

- Enum は数値でシリアライズされる (`0`, `1`, `2` 等)
- 非 ASCII 文字 (日本語) は Unicode エスケープされる (`\u5341\u516d...`)

これらは人間可読性を著しく損なう。

### Decision
以下のシリアライザ設定を採用する:

```csharp
JsonSerializerOptions options = new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    Converters = { new JsonStringEnumConverter() },
    // ... DateOnly コンバータ等
};
```

- **Enum は文字列**: `"type": "Work"` の形式
- **日本語はエスケープなし**: `"description": "顧客様"` そのまま

### Consequences

**Positive**
- JSONL ファイルを開いて意味がわかる
- 将来 Enum の値順序を変更してもデータと整合する
- PS7 で `ConvertFrom-Json` した際にそのまま日本語が扱える

**Negative**
- `UnsafeRelaxedJsonEscaping` は名前が示す通り「Unsafe」なコンテキストがある
  (HTML 埋め込み等) → 本アプリではファイル保存のみなので問題なし

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| デフォルト (数値 Enum + エスケープ) | 可読性が著しく損なわれる |
| Enum を int 型で持ってプロパティで文字列化 | データモデルが冗長化 |

---

## ADR-0020: JSONL→CSV 変換ツールは別プロジェクトとして開発する

- **Status**: Accepted
- **Date**: 2026-07-03
- **関連**: ADR-0003

### Context
Excel で稼働記録を確認したいニーズがある (Redmine 連携が Phase 6-7 まで
実装されないため、当面は Excel が主要な閲覧手段)。

このロジックを本体 WPF アプリに組み込むと、UI と関心が混ざる。

### Decision
**JSONL→CSV 変換ツールは、本体とは別の CLI プロジェクトとして開発する。**

将来的なソリューション構成:
```
WorkLogger.sln
├─ WorkLogger/             ← WPF 本体
├─ WorkLogger.Core/        ← 共有ロジック (Models 等)
├─ WorkLogger.Exporter/    ← CLI ツール (新規)
└─ WorkLogger.Tests/       ← 単体テスト (将来)
```

Phase 1 では `WorkLogger.Core` の分離はまだ行わず、単一プロジェクトで進める。
名前空間 (`WorkLogger.Models` 等) を綺麗に切っておき、将来分離しやすくする。

### Consequences

**Positive**
- 本体の関心が UI と業務ロジックに集中する
- CLI ツール実装で C# のコンソールアプリ開発を学習できる (WPF と別ジャンル)
- PS7 スクリプトから変換ツールを呼び出す運用が可能
- 将来 SQLite 移行時にも、変換ツールが独立していれば影響が小さい

**Negative**
- ソリューション構成が複雑化 (ただし将来の話)
- 共有ロジックを Core プロジェクトに切り出す作業が必要 (Phase 3 頃)

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| 本体に組み込む | 関心の分離が壊れる |
| PowerShell スクリプトで実装 | C# 学習の題材を捨てるのはもったいない |
| Excel マクロで JSONL 読み込み | Hexia の管轄外の技術。学習コストが無駄 |

---

## ADR-0021: Recording 状態での業務終了イベント発生時の挙動

- **Status**: Accepted
- **Date**: 2026-07-06
- **関連**: ADR-0009, ADR-0015, ADR-0018

### Context

DECISIONS.md ADR-0009 で BusinessStart/End のペア管理を決定した際、
Recording 状態 (作業記録中) でユーザーが「業務終了」を選択した場合の
詳細挙動は未定義だった。実装フェーズ (S4 座学中) に Hexia が発見。

Recording 状態で業務終了イベントが発火した場合、以下の挙動が考えられる:

- **A**: EndTask → EndBusiness の連鎖遷移を自動実行 (確認なし)
- **B**: 確認ダイアログでユーザー選択 (作業だけ終了 / 業務まで終了 / キャンセル)
- **C**: 例外として拒否 (先に EndTask を要求)

Hexia の実務感覚として、**破壊的操作 (作業中エントリの強制終了) は
ユーザー確認を挟むべき** という設計思想が提示された。これは ADR-0018
(業務再開時の同日判定ダイアログ) と同じ思想であり、実運用上の誤操作リスク
を緩和する。

### Decision

**Phase 1: A (連鎖遷移、確認なし) で実装する。**

**Phase 2 以降: B (確認ダイアログ) への拡張を検討する。**

#### Phase 1 で B を実装しない理由

- Phase 1 スコープの膨張を避ける (ADR-0015 の「動く汚いコード」方針)
- 確認ダイアログの実装は S9 (起動時リカバリ) と類似構造のため、
  Phase 2 でまとめて実装した方が効率的
- Phase 1 は個人検証フェーズであり、誤操作の影響が限定的

#### Phase 2 で B を実装すべき理由

- 誤操作による作業中エントリの強制終了リスクを緩和
- ADR-0018 と同じ「破壊的操作前の確認」思想との整合
- 実運用での UX 品質向上

### Consequences

**Positive (Phase 1)**
- TimeTracker の状態遷移ロジックがシンプル
- UI イベントハンドラも単純化

**Negative (Phase 1)**
- 誤操作で作業中エントリが強制終了される可能性
- 実運用時の軽微なストレス

**Mitigation**
- Phase 1 中は「業務終了ボタン押下前に確認する」運用でカバー
- Phase 2 で確認ダイアログを実装し恒久対処

### Alternatives Considered

| 候補 | 却下理由 |
|---|---|
| **B (Phase 1 から確認ダイアログ)** | Phase 1 スコープ膨張。S9 と重複実装になる |
| **C (例外拒否)** | ユーザー操作の意図を汲めない。「押したのに動かない」ストレス |
| **A + ボタン制御 (Recording 中は業務終了ボタン無効化)** | 業務終了不能な状態が発生し実運用で混乱 |
## ADR-0022: 絵文字はモノクロ表示のまま維持し、Phase 2 で自前アイコンに移行

- **Status**: Accepted
- **Date**: 2026-07-06
- **関連**: ADR-0015

### Context

Phase 1 の UI 実装 (S5) 中、状態表示・操作ボタンで絵文字 (💤, 🌅 等) を採用したが、
WPF ではカラー絵文字がレンダリングされずモノクロ表示となる問題が発覚。

WPF は DirectWrite の色付きフォント (COLR/CPAL 形式) を活用しない設計であり、
これは 2014 年から現在まで変わらない既知の仕様。UWP/WinUI の
`TextBox.IsColorFontEnabled` に相当する機能が WPF には存在しない。

考えられる対策:
- A: モノクロで割り切る (現状維持)
- B: サードパーティ製 `Emoji.Wpf` NuGet パッケージ導入
- C: Segoe MDL2 Assets 等の Windows 標準フォントアイコンで代替
- D: Phase 2 で自前 PNG/SVG アイコンを Resources/ に配置

### Decision

**Phase 1 は A (モノクロで割り切る) で維持する。**

**Phase 2 以降で D または C への移行を検討する。**

#### Phase 1 で A を選ぶ理由

- 個人ツールとして機能は損なわれない
- NuGet 依存を最小化する方針 (保守性優先)
- ADR-0015 「動く汚いコード」思想と整合
- Phase 1 のゴールは「動く記録ツール」であり見た目の完成度は Phase 2 以降で対応

#### Phase 2 での方針候補

- **候補 1**: Segoe MDL2 Assets フォント (Windows 標準、依存ゼロ、モダンデザイン)
- **候補 2**: 自前 PNG/SVG アイコンを Resources/ に配置 (完全制御可能)

いずれも Phase 2 の UI ブラッシュアップフェーズで詳細検討する。

### Consequences

**Positive (Phase 1)**
- 依存追加ゼロ、実装コスト最小
- WPF の既知制約を正しく認識した上での意思決定

**Negative (Phase 1)**
- 見た目の華やかさが控えめ
- ユーザー体験としてモダン感が劣る

**Mitigation**
- 個人ツールなので機能優先で許容
- Phase 2 でアイコン戦略を刷新

### Alternatives Considered

| 候補 | 却下理由 (Phase 1 時点) |
|---|---|
| **B (Emoji.Wpf)** | サードパーティ依存追加、保守性リスク。Phase 1 スコープでは過剰 |
| **C (Segoe MDL2 Assets)** | 良候補だが、Phase 2 の UI 全面ブラッシュアップと合わせて検討する方が効率的 |
| **D (自前アイコン)** | 同上、Phase 2 で一括対応 |

---
## ADR-0023: ファイルの 3 分類と LogsDirectory 分離 (Phase 3-A)

### 状況
設定画面 (Phase 3-A) で保存先変更を実装するにあたり、
どのファイルの場所を変更可能にするか検討した。

### 決定: ファイルの 3 分類

Hexia の設計思想 (Linux FHS 的な整理):

| 分類 | ファイル | 性質 | 場所 |
|---|---|---|---|
| 設定 | config.json, projects.json | 変更少 | exe 同居 |
| データ | data/logs/*.jsonl | ユーザーの資産 | 変更可 |
| 状態 | current.json | 常に変動 | data 配下 (割り切り) |

### Phase 3-A の実装

- AppConfig に LogsDirectory を追加 (デフォルト ./data/logs、後方互換)
- JsonLinesStorage のみ LogsDirectory を使用
- 設定画面で LogsDirectory 変更可能
- config/projects/current は現状維持

### データ移行 (LogsMigrationService)

- 移動 (Move) ではなくコピー (Copy)
    - 理由: 元ファイル保持、失敗時のデータロス回避 (Hexia の判断)
- overwrite: false (既存ファイルはスキップ)
- MigrationResult で コピー数/スキップ数/エラー を返す

### 状態ファイル (current.json) について

理想は AppData 配置 (隠しフォルダで誤削除防止) だが、
個人用途のため data 配下で割り切り。将来 Phase 4 等で再検討可能。

### 完全な 3 分類 (config/current の移動) は将来課題

Phase 3-A では logs のみ分離。config/projects の exe 同居化、
current の AppData 移行は段階的に実装する。

#### 更新 (v1.4.0 / 2026-07-17): config/projects を conf/ へ集約 (ADR-0041)
本 ADR で「将来課題」とした config/projects の exe 同居化を ADR-0041 で実施した。
exe 直下 conf/ フォルダに config.json / projects.json を集約し、
data/ (稼働記録・ current.json) と役割で物理分離する(FHS 的整理の完成)。
projects.json の旧位置 (DataDirectory 配下) からは起動時に Copy 昇格で移行する。

---
## ADR-0024: プロジェクトの論理削除と UI 設計 (Phase 3-B)

### 状況
プロジェクトマスタの GUI 編集 (CRUD) を実装するにあたり、
削除の扱いと編集 UI を検討した。

### 決定 1: 論理削除 (IsActive フラグ)

物理削除ではなく IsActive=false で論理削除する。

**理由 (Hexia の判断)**:
- 過去エントリの ProjectId から DisplayName を解決可能に保つ
- トレーサビリティ (監査時に「どのプロジェクトだったか」が分かる)
- 「過去データを見る時に消えてるとわけわからん」

**影響**:
- ProjectMaster に IsActive 追加 (デフォルト true、後方互換)
- 新規作業開始 ComboBox は IsActive=true のみ (TaskStartViewModel でフィルタ)
- プロジェクトマスタ編集画面は全件表示 (無効も管理)
- DisplayName 解決は IsActive 問わず全件から

### 決定 2: record の編集は可変 ViewModel でラップ

ProjectMaster (record、不変) を直接 Binding 編集できないため、
ProjectItemViewModel (可変) でラップ。保存時に ToModel() で record に戻す。

Phase 2.3-8 の HistoryItemViewModel と同じ発想。

### 決定 3: 有効/無効は CheckBox に一本化 (UI 冗長排除)

当初は一覧側にトグルボタン (無効化/有効化) を設けたが、
編集フォームの「有効」CheckBox と機能重複するため削除。

**Hexia の判断**: 「編集側にチェックボックスがあるなら、
一覧側の無効化ボタンいらなくね?」

**結果**:
- 一覧側は「追加」ボタンのみ
- 有効/無効は編集フォームの CheckBox で切り替え
- 一覧の DataTrigger でグレー表示 (論理削除の視覚化)
- 「1 操作 = 1 UI」の原則

### 決定 4: Activities は改行区切りテキスト編集

作業分類 (Activities) はネストした DataGrid ではなく、
改行区切りの複数行 TextBox で編集 (実装の簡潔さ優先)。

### 実装時の学び

- DataContext 切り替えの落とし穴 (IsEnabled が親プロパティを見失う)
    → IsEnabled を親要素 (GroupBox) に移動して解決
- 計算プロパティ vs DataTrigger (ネストプロパティの監視は DataTrigger が確実)
    → 最終的に CheckBox 一本化で計算プロパティ自体が不要に

---
## ADR-0025: 履歴編集と JSONL 書き換え (Phase 3-C)

### 状況
過去の稼働記録を GUI で編集/追加/削除したい。
しかし JSONL は追記オンリー設計 (ADR-0003, 0013)。

### 決定 1: 全書き換え + バックアップ

追記オンリーの例外として、履歴編集時は全書き換え。
書き換え前に .bak バックアップを作成 (元データ保護)。

**理由 (Hexia の判断)**:
- 使い方は「入力ミス訂正 + 気軽に」→ 監査証跡は過剰
- 全書き換えのシンプルさ + バックアップの安全性で十分

### 決定 2: 月次ファイルの他業務日を保護

月次ファイルには複数業務日が混在。
対象日を書き換える際、他業務日のエントリは読み込んで保持。

### 決定 3: ComboBox 連動 (手入力の危険排除)

プロジェクト/作業分類はテキスト直接入力でなく ComboBox 連動。

**Hexia の指摘**: 「プロジェクトマスタから引っ張ってこないと危険」
- 存在しない ProjectId を防ぐ
- 有効プロジェクトのみ選択可 (IsActive フィルタ)
- 既存が無効プロジェクトなら元値保持 (データ保護、判断 A)

### 決定 4: BusinessStart は編集対象外

編集画面には Work エントリのみ表示。BusinessStart は除外。

**Hexia の指摘**: 「BusinessStart は日跨ぎ判断にしか使わない。
作業内容や Project を設定できるのはおかしい」
- Work と BusinessStart の性質の違い (S1 の役割分担)
- 保存時は BusinessStart を保持して書き戻す

### 決定 5: 時刻入力は HH/MM 分離 + ハイブリッド

時刻は "HH:mm" 単一入力でなく、HH と MM を別 IsEditable ComboBox。

**Hexia の判断**: 「: を扱うから面倒。HH/MM 分離すれば入力チェックが楽」
- IsEditable ComboBox でハイブリッド (選択 + キー入力)
- 2 段防御: PreviewTextInput (数字のみ) + 保存時範囲チェック (0-23, 0-59)
- : は表示のみ (入力対象外)

### 削除の扱い

物理削除 (全書き換えなので Entries から除けば消える)。
バックアップ (.bak) で復元可能なため安全。
(プロジェクトの論理削除 ADR-0024 とは異なる: 履歴はトランザクション、
プロジェクトはマスタ)
## ADR-0026: グローバルホットキーと設定 UI (Phase 4)

### 決定 1: Win32 RegisterHotKey (P/Invoke)

グローバルホットキーは Win32 API を P/Invoke で使用。
デフォルト Ctrl+Shift+Alt+S/E/W (3 修飾、競合稀)。

### 決定 2: config でカスタマイズ + 個別 ON/OFF

- ホットキーを config でカスタマイズ可能
- 各機能ごとに有効/無効フラグ (Hexia の提案)
    - 競合時に該当キーだけ無効化できる
    - 不要な機能を切れる

### 決定 3: 設定 UI でキーキャプチャ

- PreviewKeyDown で押されたキーを検出
- "Ctrl+Shift+Alt+S" 形式で保存 (人間可読)
- 修飾キー必須 (グローバルホットキーの制約)
- 対応キー: A-Z, 0-9

### 決定 4: デフォルト復元ボタン (Hexia の提案)

キャプチャで変な値になった場合の救済。
CreateDefault() から値を取得 (デフォルト定義は 1 箇所)。

### 決定 5: 競合検出

RegisterHotKey が false → 登録失敗リストを返す。
起動時に失敗があればバルーン通知で警告。

### 操作の 3 経路

作業開始/終了が 3 経路 (全て MainViewModel の Command 再利用):
- ウィンドウのボタン
- グローバルホットキー
- トレイメニュー

## ADR-0027: アイドルリマインダー (記録し忘れ防止、Phase 5)

### 状況
作業に集中して業務開始/作業開始を押し忘れることがある。
記録し忘れを防止したい。

### 決定 1: 状態滞留検出 (Win32 不要)

Hexia の設計: PC 操作のアイドル (GetLastInputInfo) ではなく、
「状態が Idle/Ready のまま N 分経過」を検出する。

理由:
- 記録中 (Recording) のアイドルは問題なし (会議・集中作業)
- 検出したいのは「開始し忘れて放置」
- DispatcherTimer だけで実装可能 (Win32 不要)

### 決定 2: 段階的エスカレーション

- N 分ごとにバルーン通知 (繰り返し)
- MaxCount 回で確認ダイアログ
- config で有効/間隔/回数をカスタマイズ

### 決定 3: 通知クリックで記録開始

- Idle 通知クリック → 業務開始 (即) + 完了バルーン
- Ready 通知クリック → 作業開始ダイアログ
- ホットキーと同じ「見えない操作にフィードバック」

### 決定 4: 確認ダイアログ No → アプリ終了

N 回通知しても記録しない = 使っていない → 終了 (Hexia の判断)。

### 検出対象

| 状態 | 検出 | 通知 |
|---|---|---|
| Idle | ○ | 業務開始し忘れ |
| Ready | ○ | 作業開始し忘れ |
| Recording | × | (会議・集中作業 OK) |

---
## ADR-0028: 配布形態と設定ファイルの保護 (2026-07-10)

### 状況
Phase 6-7 (Redmine 連携) の前に、配布可能な EXE を整備したい。
設定済み config.json / projects.json を同梱して配布したい。

### 決定 1: Single-file Self-contained EXE

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

- .NET ランタイム同梱 (未インストール PC でも動作)
- 単一 EXE (約 175MB)
- 配布の確実性を優先 (サイズより動作保証)

### 決定 2: 設定ファイルはビルドで touch しない

- config.json / projects.json を .csproj の Content に含めない
- 実行時「なければデフォルト生成、あれば読むだけ」
- → 手動配置した設定ファイルは上書きされない
- ビルドのたびに設定が消える心配なし (Hexia の懸念に対応)

### 決定 3: 設定済み配布

配布フォルダに EXE + 設定済み config/projects を同梱。
エンドユーザーは起動するだけで設定済み状態で使える。

### 検証結果 (2026-07-10)

- publish フォルダ、別フォルダの両方で EXE の隣に config/data 生成
- カレントディレクトリ問題なし (ダブルクリック起動)

### 保留事項

- ショートカット起動時の作業フォルダ問題は現状未対応
- 必要になれば AppContext.BaseDirectory / Environment.ProcessPath 対応
- Single-file 化しても Directory.GetCurrentDirectory() で問題なし
  (一時展開先でなく起動場所を参照)

### 更新 (2026-07-10): Single-file → Framework-dependent

当初 Single-file Self-contained を採用したが、以下の問題で
Framework-dependent フォルダ配布に変更:

**問題**: Single-file EXE で OpenFolderDialog (設定画面の参照ボタン) が
クラッシュ。Debug/通常 Release では再現せず、Single-file のみで発生。
一時展開環境とシェル COM ダイアログの相性問題。

**判断 (Hexia)**: 「そもそも .NET を入れてもらえば Single-file 不要では?」
→ 社内配布では .NET 10 Desktop Runtime を共通インストール。
→ Framework-dependent フォルダ配布に変更。

**結果**:
- OpenFolderDialog 問題が根本解決
- 配布物が軽量化 (175MB → 数 MB〜数十 MB)
- ビルドがシンプル化

「複雑さの原因 (全部詰め込む Single-file) を消す」本質的判断。
---
## ADR-0029: Redmine プロジェクト取得 (Phase 6-D)

### 決定 1: 専用取得画面 (判断 3 = A)

RedmineImportWindow で 224 件を取得 → チェックボックス選択 →
projects.json にマージ。細かい調整はプロジェクトマスタ編集 (Phase 3-B)。

### 決定 2: マージ保存 (判断 2 = C)

Id で照合し、既存は更新・新規は追加。
- 手動プロジェクト (社内業務等) は保持
- Redmine 取得分を追加/更新
- 同じプロジェクトの 2 回取り込みでも重複しない (動作確認済み)

### 決定 3: RedmineProjectId 紐付け

Redmine の数値 ID を ProjectMaster.RedmineProjectId に設定。
Phase 7 (time_entries) への布石。

### 決定 4: 検索フィルタ

224 件の大量プロジェクトを検索 (Name/Identifier 部分一致) で絞り込み。

### 運用イメージ (Hexia)

- 基本: Redmine から取得
- 手動: Redmine 管理外の雑務 (社内業務等)
- 手動と Redmine を無理に統合しない (共存)

### トラッカー情報 (Phase 6.5 で使用)

- タスク: tracker_id=4
- 作業: tracker_id=5
- (会議・打合せ=8, 課題管理=14, バグ=18 は対象外)

---
## ADR-0030: Activity 構造化 (作業分類＝チケット、Phase 6.5)

### 状況
Redmine のチケット (タスク/作業) を WorkLogger の作業分類として扱いたい。
チケット番号を作業記録に紐付け、Phase 7 の time_entries に使う。

### 決定 1: Activity レコード導入

作業分類を string から Activity オブジェクトに:
```csharp
public record Activity(string Name, string? RedmineIssueId);
```

---
## ADR-0031: time_entries 書き込み (Phase 7、最終ゴール)

### 決定
WorkLogger の作業記録を Redmine の time_entries に送信。

- activity_id: 送信画面で行ごと選択 + config デフォルト
- 送信単位: 日次 × issue_id 合算
- comments: 複数 Description を "; " 結合
- 再送信防止: SyncedToRedmine で除外
- 同期更新: OverwriteByBusinessDate (Phase 3-C 活用)
- 本番書き込み: 送信前に確認ダイアログ (デフォルト No)

### マッピング
- RedmineIssueId → issue_id
- Duration(合算) → hours
- BusinessDate → spent_on
- Description(結合) → comments

### 短時間作業の扱い
- 20 秒未満で作業終了 → 警告 (記録は残す)
- 0 時間 (0.00h) は送信対象から除外 (Redmine が 422 で弾く)
- WorkLogger の 2 桁丸めで約 18 秒が送信可能な最小

### 送信画面の表示 (改善 1)
チケット ID だけでは分かりにくいため、
プロジェクト名 + 作業内容 (チケット名) を表示。

### 履歴編集の IssueId 自動 (改善 2)
TaskStart と同様、Activity 選択で RedmineIssueId 自動反映。

### トレイメニューの MessageBox 競合 (バグ修正)
ContextMenu の閉じる処理と MessageBox が競合し、
警告が一瞬で消える問題。Task.Delay(200) で
メニュー閉じる処理完了を待ってから実行して解決。
(Dispatcher.BeginInvoke ApplicationIdle では不十分だった)

### テスト検証
テストプロジェクトで time_entry 送信成功を確認。

---
## ADR-0032: スマホ記録の取り込み (Phase 8、実験) — 設計

### 経緯
外出先でもスマホで作業記録し、PC の WorkLogger に取り込む構想。
当初 QR 方式を試作したが、Teams テキスト送信に方針転換。

### スマホ側 (iOS ショートカット) — 実装済み

4 つのショートカットを「WorkLogger」フォルダにまとめて配置:

| ショートカット | 動作 |
|---|---|
| 業務開始 | ログメモ (WorkLogger) を日付名で作成 |
| 作業開始 | 作業内容を入力 → 一時メモ (WorkLogger_tmp) に "内容,開始時刻" |
| 作業終了 | 一時メモ読取 → ログメモに "内容,開始,終了" 追記 → 一時メモ削除 |
| 送信準備 | ログメモを Teams でテキスト送信 |

**状態機械**: 一時メモ (WorkLogger_tmp) の有無 = Recording 状態。
- 開始時に一時メモ作成、終了時に削除
- WorkLogger 本体 (Phase 1 TimeTracker) の状態機械を iOS で再現
- メモ存在判定でエラーハンドリング (開始→開始、未開始→終了 を防止)

### データ形式

```
作業内容,yyyy/MM/dd HH:mm:ss JST,yyyy/MM/dd HH:mm:ss JST
```

1 行 1 レコード、複数行 = 複数作業。

### PC 側 (WorkLogger) — 設計 (未実装)

「スマホ記録の取り込み」画面:
1. Teams で受け取ったテキストを TextBox に貼り付け
2. 「解析」で行分割 → パース (", " 区切り、日付 " JST" 除去)
3. DataGrid で一覧表示 (作業内容・開始・終了は確定)
4. 各行にプロジェクト・作業分類 (Activity) を手動紐付け (ComboBox 連動)
   - Activity 選択で RedmineIssueId 自動 (Phase 6.5 と同じ)
5. 「取り込み」で JSONL に追加 (BusinessDate は開始時刻から算出)

**実装は Phase 6.5 (Activity 連動) + Phase 7 (DataGrid+ComboBox) のパターン流用。**

パース時の割り切り:
- 作業内容に "," 含む → 列数不一致 → スキップ
- 空行・不完全な行 → スキップ

### QR を採用しなかった理由

当初 QR 方式 (iOS ショートカットで QR 生成 → PC カメラで読取) を試作し、
実際に QR 生成まで動作した。しかし:

- 会社携帯に Teams が標準装備 → テキスト直接送信が最も簡単
- QR 読取 (カメラ API + ZXing.Net) の実装コストを回避できる

Hexia の判断「Teams でテキスト送ればよくね?」。
「複雑な手段の前に、既にあるインフラを見る」本質思考。

QR 試作は無駄ではなく、iOS ショートカットの状態機械実装という
学び・財産を残した。

### 位置づけ: Phase 8 (エコシステム拡張)

WorkLogger 本体は Phase 7 で完成。
本機能はスマホ (iOS) + PC (WPF) の連携拡張。
外出先記録 → Teams → PC 取り込みのワークフロー。

---
## ADR-0033: スマホ取り込み画面の作業分類をドリルダウン化 (方針C)

- **Status**: ✅ Accepted
- **Date**: 2026-07-15
- **Version**: v1.2.1

### 文脈 (Context)
Phase 8 のスマホ取り込み画面 (ImportWindow) は、DataGrid の各行に
プロジェクト/作業分類 ComboBox を持つ「行内編集」方式だった。
v1.2.0 で作業開始・履歴編集はチケット階層ドリルダウンに対応済みだが、
この画面だけ旧 Activity 方式のままで、1000 超チケットの案件では
作業分類の選択が事実上機能しなかった。

### 決定 (Decision)
取り込み画面を「一覧で行選択 → 下の編集エリアでドリルダウン」方式 (パターンB)
に作り直した。DataGrid は読み取り専用の一覧に降格し、選択行を
ImportViewModel.SelectedItem 経由で編集エリアに連動させる。
ドリルダウン一式は HistoryEditItemViewModel から移植し、
各 ImportItemViewModel が自前で DrillLevels を保持する (論点1=A)。

### 結果 (Consequences)
- 1000 超チケットでも根→子→孫と辿って末端まで選択可能に。
- 履歴編集と UI パターンが統一され、学習コスト・保守コストが低下。
- 新規レコードのため「選び直し方式 (_original 維持)」は撤廃 (論点2)。
- 未選択=未確定=取り込み対象外とし、末端未確定行は取り込みガードで弾く (論点5)。
- 表示系 (DateDisplay/TimeRange/IsDuplicate 等) と重複検出ロジックは温存。

### 代替案 (Alternatives)
- A案: DataGrid の各行に直接ドリルダウンを埋め込む
  → 行ごとに可変数の ComboBox を展開する必要があり複雑すぎる。却下。
- B案: 親 ViewModel が DrillLevels を1個持ち選択行で再構築
  → 行切り替えのたびに選択状態の退避/復元が必要でかえって複雑。却下。

---
## ADR-0034: xUnit v3 テストプロジェクト導入、本体はリポジトリ直下のまま暫定運用

- **Status**: ✅ Accepted
- **Date**: 2026-07-17
- **Version**: v1.3.0

### 文脈 (Context)
v1.3.0 の品質向上パックとして単体テストを導入する。本体 csproj が
リポジトリ直下 (C:\csharp\WorkLogger\WorkLogger.csproj) にあるため、
SDK 形式のビルドが兄弟フォルダ WorkLogger.Tests\ を本体のコンパイル対象に
巻き込み、CS0579 (属性重複) が多発した。加えて VS2026 + .NET10 では
xunit.runner.visualstudio(3.1.5) が Catastrophic failure を起こし
TestExplorer からテストが実行できない既知問題がある。

### 決定 (Decision)
- テストは xUnit v3 (3.2.2) を採用。VSTest アダプタは入れず、
  MTP ランナー (global.json の runner 指定 + UseMicrosoftTestingPlatformRunner)
  で実行する。
- 本体 csproj に DefaultItemExcludes で WorkLogger.Tests\** を除外し、
  巻き込みを回避する。
- 理想の src/ tests/ 分離は本コミットでは行わず、独立リファクタとして先送り。
- 依存ありサービスのテストは Moq 等を入れず手書き fake で行う (KISS)。

### 結果 (Consequences)
- net10.0-windows で本体を参照するテストがビルド・実行可能に (計60本 green)。
- VS2026 の TestExplorer 不具合を回避。dotnet test / dotnet run は確実に動作。
- 「本体がリポジトリ直下」という構造負債は残存。将来 src/tests 分離を
  検討 (git 履歴・全パス・IDE 設定に影響するため単独で実施)。

### 代替案 (Alternatives)
- xunit.runner.visualstudio を入れて従来どおり VSTest で動かす
  → VS2026+.NET10 で Catastrophic failure。却下。
- テストを別リポジトリに分離
  → 本体参照・同時ビルドが煩雑。オーバーキル。却下。
- 今すぐ src/ tests/ 構成へ移行
  → 全パス・git 履歴・IDE 設定が動き事故リスク大。テスト導入とは分離。先送り。

  #### 更新 (v1.4.1 / 2026-07-17): src/ tests/ 構成へ分離を実施
  本 ADR で「先送り」とした src/tests 分離を v1.4.1 (バッチC-1) で実施した。
  本体を src/WorkLogger/、テストを tests/WorkLogger.Tests/ へ git mv で移動 (履歴維持)。
  物理分離により DefaultItemExcludes (WorkLogger.Tests\** 除外) が不要となり削除。
  .slnx のプロジェクトパスと Tests.csproj の ProjectReference を新構成へ更新。
  ルートの global.json (MTPランナー指定) は据え置きで src/tests 両方に効くことを確認 (121本green)。

---
## ADR-0035: 時刻の逆転 (start > end) を検証しない (現状仕様の追認)

- **Status**: 🔄 Superseded by v1.3.1 (検証を実装)
- **Date**: 2026-07-17
- **Version**: v1.3.0

### 文脈 (Context)
ImportParser は開始・終了時刻がパースできれば時系列の妥当性を問わず
レコード化する。TimeEntryAggregator も負の Duration をそのまま合算し、
グループ合計が 0 以下になると Hours > 0 フィルタでグループごと消える。
テスト作成時にこの挙動を発見した。

### 決定 (Decision)
現時点ではバリデーションを追加しない。単体テストで現状挙動を
「現状仕様」として固定する (負値がそのまま通る/消えることを assert)。
将来バリデーションを入れる場合は「どの層の責務か」
(Parser / ViewModel / Aggregator) を先に決めてから実装する。

### 結果 (Consequences)
- 異常データ (開始>終了) が静かに通過、または合計相殺で消える可能性が残る。
- テストが存在するため、将来仕様を変える際に挙動変化が即検知できる。
- 実データで問題が顕在化した時点で再検討する。

### 代替案 (Alternatives)
- ImportParser で弾く → 取り込み時点で気づけるが、Parser の責務が肥大。保留。
- Aggregator で弾く → 集計直前で防げるが、原因データが残り続ける。保留。

### 更新 (v1.3.1 / 2026-07-17): 検証を実装
現状追認を撤回し、start > end を2層で弾く。
- **ImportParser (境界防御)**: 逆転行は不正入力としてスキップ (SkippedLines へ)。
- **WorkEntry 生成時 (不変条件)**: EndTime < StartTime なら ArgumentException。
- **TimeEntryAggregator**: 検証しない (上流で潰すため到達不能)。
- **限界**: record の with 式 (コピーコンストラクタ) は生成時初期化子をバイパスする。
  new 経路 / ImportParser / 履歴編集VM の三重で防ぐ設計とする。
- **帰結**: 旧「現状仕様_負Durationが混じると...」テストは到達不能となり削除し、
  検証責務を WorkEntryTests へ移管。「現状仕様_開始が終了より後でも通る」テストは
  「Parse_開始が終了より後の行はスキップされる」に置換。

---
## ADR-0036: BusinessDayCalculator は壁時計時刻で判定する (オフセット暗黙契約の追認)

- **Status**: ✅ Accepted (現状追認)
- **Date**: 2026-07-17
- **Version**: v1.3.0

### 文脈 (Context)
CalcCurrentBusinessDate は now.Hour < cutoffHour で業務日を判定するが、
DateTimeOffset のオフセットを考慮しない。このため同一の瞬間でも、
渡す DateTimeOffset のオフセットが異なると業務日が変わる
(例: 同一瞬間の +09:00 と UTC で結果が食い違う)。呼び出し側が
常に JST(+09:00) で渡すという暗黙契約に依存している。

### 決定 (Decision)
現状維持。実運用では常に JST で時刻を生成・受け渡すため実害はない。
単体テストで暗黙契約と現状挙動を固定する。将来、関数内で .ToOffset(JST)
を噛ませる、または引数型を見直して契約を型で明示する余地を残す。

### 結果 (Consequences)
- 契約が型シグネチャに現れない気持ち悪さは残るが、実害なし。
- テストがあるため、将来オフセット考慮に変更した際の影響を検知できる。

### 代替案 (Alternatives)
- 関数内で now.ToOffset(JST) に正規化 → 契約は明示化されるが、
  UTC で運用したい将来ケースを縛る。今は不要 (YAGNI)。保留。

---
## ADR-0037: TimeEntryAggregator は IsBackground を集計除外しない (現状仕様の追認)

- **Status**: ✅ Accepted (v1.3.1 で確定仕様に格上げ)
- **Date**: 2026-07-17
- **Version**: v1.3.0

### 文脈 (Context)
AggregateAsync の対象絞り込み条件は Type==Work / EndTime あり /
RedmineIssueId あり / 未同期 の4つで、IsBackground (並行作業フラグ) を
条件にしていない。このため背景タスクも条件を満たせば合算され、
同一時間帯の並行作業が Redmine 投入時間として二重計上され得る。

### 決定 (Decision)
現状維持。単体テストで「背景タスクも合算対象になる」ことを現状仕様として
固定する。除外すべきか否かは「背景タスクを Redmine に載せる運用か」に
依存するため、運用ルール確定後に判断する。

### 結果 (Consequences)
- 並行作業を本格運用し始めると、投入工数が実作業時間を超えて膨らむリスク。
- 運用ルールと合わせて要監視。除外に切り替える場合は Where 条件へ1行追加で済む。

### 代替案 (Alternatives)
- 今すぐ IsBackground を除外条件に追加 → 運用が未確定なため時期尚早。保留。
- 背景タスクを別 ActivityId で送る → 運用設計が必要。将来検討。

### 更新 (v1.3.1 / 2026-07-17): 確定仕様に格上げ
運用判断の結果、「除外しない」を確定仕様とする (現状追認からの格上げ)。
- **根拠**: 二重計上が不要なケースは、ユーザが履歴編集で該当エントリを
  削除できるため、集計側で一律除外する必要はない (運用でカバー)。
- **帰結**: 負債ではなく意図した設計判断。テストを
  「現状仕様_IsBackgroundの背景タスクも合算対象になる」から
  「仕様_IsBackgroundの背景タスクも合算対象になる_除外しない」へ改名。
- 実装 (Where 条件) は変更なし。

---
## ADR-0038: 集計時間の丸めは Math.Round 既定 (銀行丸め / ToEven) を採用

- **Status**: 🔄 Superseded by v1.3.1 (AwayFromZero に変更)
- **Date**: 2026-07-17
- **Version**: v1.3.0

### 文脈 (Context)
Hours は Math.Round(Σ Duration.TotalHours, 2) で算出する。.NET の
Math.Round 既定は MidpointRounding.ToEven (銀行丸め) のため、
midpoint (例: 0.125h) が偶数側 (0.12) に丸まり、直感的な四捨五入
(0.13) と食い違う。テスト作成時に確認した。

### 決定 (Decision)
現状維持。金額ではなく作業時間の丸めであり、Redmine 側でも丸めが
入るため実害は軽微。単体テストで銀行丸めの挙動を固定する。
必要になれば MidpointRounding.AwayFromZero に変更する。

### 結果 (Consequences)
- 端数がわずかに直感とズレ得るが、実務上は許容範囲。
- 変更が必要になっても Math.Round に第3引数を足すだけで対応可能。

### 代替案 (Alternatives)
- AwayFromZero (一般的な四捨五入) を採用 → より直感的だが、現状で
  実害がなく変更理由が弱い。必要時に切替。保留。

### 更新 (v1.3.1 / 2026-07-17): AwayFromZero に変更
銀行丸めを撤回し、四捨五入 (MidpointRounding.AwayFromZero) を採用。
- **根拠**: 工数記帳では 0.125h→0.13 の直感が自然。ToEven は
  「なぜ 0.5 が切り捨てられるのか」という混乱を生む。
- **実装**: TimeEntryAggregator の Hours 計算に第3引数
  MidpointRounding.AwayFromZero を指定。
- **帰結**: テストを「現状仕様_Roundは銀行丸め_偶数側に丸む」から
  「Hours_中間値は四捨五入される_AwayFromZero」へ置換 (0.125h→0.13)。

---
## ADR-0039: 設定/データのバックアップ・インポート機能を追加

- **Status**: ✅ Accepted
- **Date**: 2026-07-17
- **Version**: v1.3.0

### 文脈 (Context)
PC 入れ替えや設定退避のため、config.json / projects.json / 稼働記録を
バックアップ・移行する手段が必要。config.json は exe 直下、projects.json と
稼働記録は DataDirectory 配下と保存場所が非対称。config.json には Version
フィールドが無い (projects.json は ProjectsFileWrapper.Version=1 を持つ)。

### 決定 (Decision)
- バックアップ形式は単一 ZIP。manifest.json (formatVersion/createdAt/
  appVersion/scope) を同梱し、インポート時に互換検証する。
- エクスポート対象はスコープ選択式 (設定 / プロジェクト / 稼働記録)。
- インポートは ZIP と単体 JSON (config.json / projects.json) の両対応。
  単体はファイル名で種別判定する。
- インポートは全上書き。上書き前にタイムスタンプ付き .bak を必ず作成する。
- 判断ロジック (エントリ構築 / 分類 / 互換判定 / .bak 命名) は純粋関数
  BackupPlanner に集約し単体テスト対象とする。実 I/O・ZIP は BackupService。
- 個別ファイルの Version 非対称 (config に Version 無し) は今回対応せず、
  バックアップ全体の manifest.formatVersion で互換管理する。

### 結果 (Consequences)
- 設定/データを1ファイルで持ち運べ、PC 移行が容易に。
- 上書き前に必ず .bak が残るため誤インポートから復帰可能。
- BackupPlanner のテストで判断ロジックが保護される (計97本)。
- config.json の Version 欠如は将来課題として残る (data/ 集約含め要検討)。

### 代替案 (Alternatives)
- フォルダにファイルを個別コピー → 持ち運びに不便。ZIP を採用。却下。
- インポート時マージ → プロジェクトマスタのマージが複雑。全上書き+.bak を採用。却下。
- config を data/ に移して場所を統一 → 既存動作を壊すリスク。今回スコープ外。保留。

---
## ADR-0040: RedmineClient をファクトリ経由で抽象化する

- **Status**: ✅ Accepted
- **Date**: 2026-07-17
- **Version**: v1.3.1

### 文脈 (Context)
RedmineImport / RedmineSubmit / Settings の3VMが RedmineClient を
`using var client = new RedmineClient(url, key)` で直接 new しており、
テスト時に差し替えできなかった (v1.3.0 の既知負債)。加えて3VMは
RedmineCredentialStore (DPAPI具象) にも直接依存し、SettingsViewModel は
コンストラクタから async void で認証情報を読み込んでいたため、
new した時点で実 I/O が走りテスト不能だった。

### 決定 (Decision)
- IRedmineClient を抽出 (RedmineClient が実装)。
- IRedmineClientFactory.Create(baseUrl, apiKey) 方式を採用。
  using による都度生成・破棄と、呼び出しごとに異なる認証情報の保持を
  維持するため、単一 IRedmineClient 注入ではなくファクトリとする。
- IRedmineCredentialStore を抽出し、3VMはインターフェースに依存。
- SettingsViewModel の認証読み込みを async void → public async Task 化し、
  コンストラクタから外して View の Loaded から呼ぶ (副作用排除)。

### 結果 (Consequences)
- 3VMが手書き fake で単体テスト可能に (Import/Submit/Settings 計11本追加)。
- Moq 等は不採用のまま (KISS、手書き fake で足りる)。
- MainWindow は RedmineClientFactory を1個生成して使い回す (ステートレス)。
- TimeEntryAggregator は具象注入のまま (実インスタンス+fake storageで
  テスト可能なため抽象化不要、YAGNI)。
- SettingsWindow の Loaded 競合 (ApiKey反映タイミング) も副次的に解消。

### 代替案 (Alternatives)
- 単一 IRedmineClient を注入 → using の都度生成モデルと認証保持を壊す。不採用。
- DI コンテナ導入 → 手動注入で足りる。YAGNI で不採用。
---
### ADR-0041: config.json の Version 付与と保存場所の conf/ 配下統一
- **Status**: ✅ Accepted
- **Date**: 2026-07-17
- **Version**: v1.4.0 (バッチC-2)
- **関連**: ADR-0004 を Supersede (config 配置部分) / ADR-0023 の将来課題を回収 /
  ADR-0039 の結果欄で挙げた「config 非対称・Version 欠如」を解消 /
  LogsMigrationService (ADR-0023) の Copy 移行哲学を継承

#### 文脈 (Context)
v1.3.1 時点で config.json は exe 直下 (ADR-0004)、projects.json は DataDirectory
配下と保存場所が非対称だった。加えて config.json には Version フィールドが無く
(projects.json は ProjectsFileWrapper.Version=1 を持つ)、将来スキーマ変更時の
マイグレーション判定ができない。この非対称と Version 欠如は ADR-0039 の結果欄で
「将来課題」として明記されていた。v1.4.0 (バッチC-2) で回収する。バッチC-1
(src/tests 分離) とは独立して実施する (パス・ビルド設定に影響しないため)。

なお当初は「config を DataDirectory 配下へ移す」案を検討したが、AppConfig 自身が
DataDirectory を保持するため、config を DataDirectory 配下に置くと「config を読む
前に DataDirectory を知る必要がある」という自己参照 (鶏と卵) に陥る。config は
ブートストラップの起点であり、その配置は「設定」ではなく「規約」とすべきと判断した。

#### 決定 (Decision)

##### 決定1: exe 直下 conf/ フォルダへ設定ファイルを集約 (ADR-0004 を Supersede)
- config.json / projects.json を exe 直下の conf/ フォルダへ集約する。
- conf/ は exe 相対で固定し、DataDirectory 設定には従わない (ブートストラップの起点)。
- data/ (稼働記録・current.json) と役割で物理フォルダ分離する (FHS 的整理、ADR-0023 完成)。
- redmine.dat は exe 直下のまま維持 (DPAPI 暗号化・個人ごとのシークレット。
  data/ や conf/ に移すとバックアップに巻き込むリスクがあるため線引き)。

##### 決定2: 移行方式 = 起動時フォールバック + Copy 昇格 (旧ファイルは残す)
LogsMigrationService の哲学 (Move ではなく Copy・元ファイル保持・「元が無い＝移行
不要」を成功扱い・例外を握って起動を止めない) を継承する。
- 読み込み先の判断は純粋関数 ConfigMigrationPlanner.DecideSource(newExists, oldExists)
  に集約: 新位置あり→UseNew / 旧位置のみ→MigrateFromOld / どちらも無し→CreateDefault。
- config: 旧位置 (exe 直下) を読む → スキーマ更新 → 新位置 (conf/) へ書く → 旧は残置。
  (単純 Copy ではなく「読→版数更新→書」とし、移行と同時にスキーマを 0→1 へ引き上げる)
- projects: 旧位置 (DataDirectory 配下) から新位置 (conf/) へ Copy 昇格 → 旧は残置。
  (projects は ProjectsFileWrapper.Version=1 を既に持つためスキーマ変換は不要)
- 旧ファイル残置による「旧位置を編集しても効かない」混乱は Serilog ログで担保する。
- 移行は冪等 (2 回目以降は新位置が存在するため UseNew となり再移行しない)。

##### 決定3: Version は整数スキーマ番号
- AppConfig に int SchemaVersion を追加。現行 AppConfig.CurrentSchema = 1。
- semver 文字列は採用しない (アプリ版数と混同・比較が煩雑)。
- 現行 config には本フィールドが無く、デシリアライズ時に既定値 0 になる。これを
  「フィールド欠如＝スキーマ0 (旧)」の自動判定に利用する。
- 判定は純粋関数 ConfigMigrationPlanner.DecideSchemaAction(configSchema, currentSchema):
  < → Migrate / == → UpToDate / > → Downgrade (新版で作られた config、警告ログ)。

#### 結果 (Consequences)
- config/projects/稼働記録の配置が「conf/ (設定) と data/ (可変データ)」に整理され、
  ADR-0039 で指摘した非対称が解消。ADR-0023 の FHS 的整理も完成した。
- SchemaVersion により将来のスキーマ変更をマイグレーションで吸収する下地ができた。
- 旧 exe ロールバック時も旧 config/projects が残るため復帰可能。
- 判断ロジックを純粋関数 ConfigMigrationPlanner に切り出し単体テスト (計 9 本追加、
  総 121 本 green)。実 I/O (Copy 昇格・移行) は手動確認とした (ADR-0034 準拠)。
- バックアップの ZIP 内パスは data/projects.json のまま維持し (BackupPlanner 不変)、
  展開先だけ conf/ へマッピングする。これにより v1.3.0 で作成した旧 ZIP も
  conf/ へ正しく復元でき、formatVersion を上げずに互換を維持できる。
- ⚠️ 将来 config のスキーマを変える際は CurrentSchema をインクリメントし、
  MigrateSchema に 0→1 以降の変換を追加する必要がある。

#### 代替案 (Alternatives)
- config を DataDirectory 配下へ移す → AppConfig が DataDirectory を保持するため
  自己参照 (鶏と卵) に陥る。破綻するため却下。
- config を exe 直下のまま維持し Version だけ追加 → 非対称の負債が残る。C-2 の動機
  (非対称解消) を半分しか満たさないため却下。
- Copy 後に旧を削除 (Move 相当) → LogsMigrationService の Copy＋保持哲学との一貫性と
  ロールバック余地を優先して却下。旧残置の混乱は Serilog ログで担保する。
- Version を semver 文字列に → アプリ版数との混同・比較実装の煩雑さから却下。
- ZIP 内パスも conf/ へ変更 → 旧バックアップとの互換が崩れ formatVersion を上げる
  必要が生じる。展開先マッピングのみで足りるため却下。

---
## ADR-0042: Redmine URL を config へ分離（APIキーのみ暗号化）

- **状態**: Accepted
- **日付**: 2026-07-23
- **関連**: ADR-0040 (IRedmineCredentialStore 抽出), ADR-0041 (conf/統一・SchemaVersion 付与)
- **対象バージョン**: v1.5.0 (バッチD1)

### 背景 / 課題
- 現状 `redmine.dat` は **URL + APIキー** を一緒に DPAPI 暗号化して保存している（ADR-0040）。
- しかし URL は秘密情報ではない（社内 Lychee の URL）。にもかかわらず暗号化ファイル内に
  閉じ込められているため、**配布時に URL を事前設定（config へ刻む）できない**。
- 結果、エンドユーザーは URL と APIキーの両方を手入力する必要があり、配布体験が悪い。

### 決定
1. **責務分離**:
   - `RedmineUrl` … `conf/config.json` に **平文**で保持。
   - APIキー … 従来どおり `redmine.dat` に **DPAPI 暗号化**で保持。
   - `IRedmineCredentialStore`（ADR-0040 で抽出）の責務を「**APIキーのみ**」へ縮小する。
2. **既存ユーザー移行（方式B: 起動時ワンショット移行）**:
   - `SchemaVersion` を **1 → 2** へ引き上げる（`CURRENT_SCHEMA = 2`）。
   - 起動時 `MigrateSchema` の「1→2」変換で:
     - `redmine.dat` から URL を吸い出し → `config.RedmineUrl` へ移す。
     - `redmine.dat` は **APIキーのみ**に書き直す。
   - 移行後は「URL は config、キーは dat」で**状態が一意**になる（二重の真実を作らない）。
3. **配布シナリオ**:
   - URL を config に刻んだ状態で配布 → エンドユーザーは **APIキーだけ入力**すれば接続可。

### 却下した代替案
- **方式A（dat 据え置き・config 優先読み）**: 実装は軽いが、dat 内に URL が残り続け
  「config と dat のどちらが真か」が曖昧になる。将来の負債化を避けるため却下。

### 影響範囲
- `Models/AppConfig.cs` … `RedmineUrl` 追加、`CURRENT_SCHEMA = 2`
- `Services/AppConfigLoader.cs` … `MigrateSchema` に 1→2 変換（dat→config 吸出）を追加
- `Services/RedmineCredentialStore.cs` / `IRedmineCredentialStore.cs` … APIキーのみに縮小
- `ViewModels/SettingsViewModel.cs` … URL→config、APIキー→store に振り分け
- `SettingsWindow` … URL 入力→config 保存、APIキー入力→dat 保存
- `MainWindow.xaml.cs` … `RedmineClientFactory` 生成時の URL 取得元を config に変更

### 再利用資産
- ADR-0041 の `ConfigMigrationPlanner.DecideSchemaAction` を 1→2 判定にそのまま使用。
  変換ロジックを `MigrateSchema` に1本足すだけ。
- 手書き fake `FakeCredentialStore`（tests/…/Fakes/RedmineFakes.cs）を流用してキーのみ化を検証。

### テスト方針
- `ConfigMigrationPlannerTests` に **1→2 判定**ケースを追加。
- 1→2 変換で「dat の URL が config へ移り、dat がキーのみになる」ことをテスト
  （I/O 境界は fake で分離し、判断部分を純粋関数側で検証）。
- 手動確認: 旧 dat（URL+キー）を持つ環境で起動 → 移行後に接続できること。
---
## ADR-0043: 集計拡張 — 週次ビュー（月曜始まり・第N週）と前月比（総計＋プロジェクト別）

- **状態**: Accepted
- **日付**: 2026-07-23
- **関連**: Phase 2.2 集計基盤 (SummaryService / SummaryResult)、ADR-0034 (純粋ロジックを重点テスト)
- **対象バージョン**: v1.5.0 (バッチD2)

### 背景 / 課題
- 現状の集計は「月次の総計＋プロジェクト別＋作業分類別」のみ (SummarizeAsync)。
- 実運用で「週ごとの稼働の増減」「先月と比べてどう変わったか」を把握したいという
  ニーズがある。月次の一枚集計だけでは傾向 (トレンド) が読めない。
- **狙い**: 既存の月次集計を壊さずに、①週次ビュー ②前月比 の 2 つの見方を追加する。

### 決定

#### 1. 週次ビュー
- **週の区切り**: 月曜始まり (ISO 8601 / `DayOfWeek.Monday`)。論点1=A。
- **表示粒度**: その月の「第 N 週」(1 始まり)。論点3=A。
  - 月初を含む週を第1週とし、以降の月曜ごとに +1。
  - 月初が週の途中 (火〜日) の場合、その週の月曜は前月に食い込むが、第1週として扱う。
- **集計値**: 週内の Work エントリの作業時間合計 (分) とエントリ数。EndTime null はスキップ。
- **判断ロジックの隔離**: 「第 N 週」「週の月曜日」の算出を純粋関数
  `WeekOfMonthCalculator` に切り出す (ADR-0034 の方針)。

#### 2. 前月比
- **比較対象**: 暦月比較。表示中の月とその前月 (例: 7月表示 → 6月と比較)。
- **粒度**: 総稼働に加え、プロジェクト別も算出する。論点2=プロジェクト別も。
- **指標**: 差分 (時間) と 比率 (%) の両方を持つ。
- **ゼロ除算 / 揃わないプロジェクトの扱い**:
  | ケース | 扱い |
  |---|---|
  | 両月にある | 差分・比率とも算出 |
  | 当月のみ (前月0) | 比率は null (UI で「新規」/「—」表示)、差分は当月分プラス |
  | 前月のみ (当月0) | 差分マイナス・比率 -100%、行は**残す** (消滅が見える) |
  - 比率は前月0のとき `null` を返す (ゼロ除算回避)。
- **並び順**: プロジェクト別は差分の降順 (増えた順)。
- **判断ロジックの隔離**: 当月・前月の SummaryResult を突合する純粋関数
  `MonthComparisonBuilder` に切り出す。

### 却下した代替案
- **週区切りを業務日ベース (cutoffHour 考慮)**: 週次は傾向把握が目的で厳密性は不要。
  複雑化に見合わないため却下。業務日の厳密さは日次集計側で担保済み。
- **前月比をローリング (直近30日 vs その前30日)**: 月単位の振り返りという用途に対し
  暦月比較の方が直感的。却下。
- **消滅プロジェクトを非表示**: 「先月やっていた作業が今月消えた」ことは運用上有用な
  情報のため、行として残す方針を採用。

### 影響範囲
- `Models/WeeklySummary.cs` (新規)
- `Models/MonthComparison.cs` / `Models/MonthComparisonResult.cs` (新規)
- `Services/WeekOfMonthCalculator.cs` (新規・純粋)
- `Services/MonthComparisonBuilder.cs` (新規・純粋)
- `Services/ISummaryService.cs` / `Services/SummaryService.cs`
  (SummarizeWeeklyAsync / CompareWithPreviousMonthAsync を追加。既存 SummarizeAsync は無変更)
- `ViewModels/SummaryViewModel.cs` (週次・前月比のコレクション追加)
- `SummaryWindow` (週次ビュー / 前月比の表示を追加)

### テスト方針
- `WeekOfMonthCalculatorTests` (新規): 月曜算出、第N週、月またぎ、週境界。
- `SummaryServiceTests` (既存に追加): 週次集計 (同週合算・週境界)、
  前月比 (両月/新規/消滅/ゼロ除算/総計/並び順)。
- 既存 SummarizeAsync のテスト群が回帰の安全網 (バッチB)。

### 備考
- 既存の月次集計 (SummarizeAsync) は一切変更しない。前月比は SummarizeAsync を
  当月・前月の 2 回呼ぶ薄いオーケストレーションで実装する (再利用)。
---
## ADR-0044: 履歴編集の同期状態と Redmine 送信結果の照合

- **状態**: Accepted
- **関連**: ADR-0003、0012、0025、0031、0034、0040、0042

### 背景

履歴の再構築で送信済みフラグが消え、日付変更中の保存では別日の作業が失われた。
また Redmine 登録と月次ファイルの更新は単一のトランザクションで確定できない。

### 決定

WorkLogger の目的は日々の作業の記録であり、稼働清算の台帳としての制約は設けない。
送信済みでもローカルでは自由に編集・削除できる。同期済みは過去に送信したことを示す。
編集時は元の ID、同期状態、背景フラグ、未変更の日時を維持し、変更後は
`editedAfterSync` を表示する。削除前にも Redmine 側に登録が残ることを通知する。
新規作業は未送信から始める。既存の Redmine 工数への更新・削除は行わない。

履歴の読み込みには世代番号を付け、選択日と読み込み成功日が一致する間だけ保存を許可する。
月次 JSONL はプロセス内で追記と置換を直列化し、対象日の読み込み時点との差分や別日の混入が
あれば置換を中止する。空の置換は対象日の全削除を表す。編集対象外の行は画面側で保持する。
同じディレクトリの一時ファイルをディスクにフラッシュして置換し、直前の内容を .bak に残す。

送信予定を各元行の任意項目 `pendingSubmission` に埋め込む。元行の ID と共通の試行 ID で
日次・チケット単位の送信を識別し、日付、チケット、時間、分類、コメント、準備日時を保持する。
これにより別ファイルのジャーナルとの二重更新を避ける。API キーは記録しない。
既存行で追加項目が欠けていれば変更なし・保留なしとして読む。

1. 送信対象の現在値を再確認し、予定の保存が成功した場合だけ POST する。
2. 成功時は同期済みへの変更と予定解除を同時に保存する。明確な拒否なら予定だけを解除し、次の手動送信を待つ。
3. 結果不明や保存失敗では予定が残り、再起動後も通常集計から外れる。対象日を集計して Redmine と照合し、
   登録済みなら同期を確定、未登録なら確認操作で候補へ戻す。照合操作自体では POST しない。

### 影響と限界

POST 直前に停止した場合も確認が必要になる。月次置換とコメントの重複保存により書き込み量が増える。
要確認の元行をすべて削除すると照合情報も消える。外部プロセスからの書き換えや古いバックアップの
復元は保護範囲外。試行 ID はローカル専用で、Redmine 側での重複排除は保証できない。
旧版は保留情報を認識しないため、照合完了とデータ退避を済ませてから戻す。

---
## 変更履歴

| 日付 | 変更内容 | 著者 |
|---|---|---|
| 2026-07-03 | 初版作成。ADR-0001 〜 ADR-0020 を確定 | Hexia |
| 2026-07-06 | ADR-0021・ADR-0022 を追加 | Hexia |
| 2026-07-08 | ADR-0023〜0027 を追加 (Phase 3-A〜5) | Hexia |
| 2026-07-10 | ADR-0028 を追加 (配布形態) | Hexia |
| 2026-07-13 | ADR-0029〜0032 を追加 (Phase 6-D〜8) | Hexia |
| 2026-07-15 | ADR-0033 を追加 (v1.2.1 スマホ取り込みドリルダウン化) | Hexia |
| 2026-07-17 | ADR-0034〜0039 を追加 (v1.3.0)。旧採番の重複 (0016〜0021, 0024 の二重採番) を 0033〜0039 に是正し、インデックス・書式を整理 | Hexia |
| 2026-07-17 | ADR-0040～0041 を追加 (v1.4.0 バッチC-2)。config/projects を conf/ へ統一し config に SchemaVersion 付与。ADR-0004 (config配置) と ADR-0023 (projects配置将来課題) を Supersede | Hexia |
| 2026-07-17 | ADR-0034 に src/tests 分離の実施を追記 (v1.4.1)。DefaultItemExcludes 除去 | Hexia |

---

## 今後の ADR 追加予定

将来以下の判断が発生する可能性がある。判断時にこの文書に追記する:

- SQLite 移行時のデータマイグレーション方式
- WorkLogger.Core 分離のタイミングと構成---

