# WorkLogger 学習ログ

C# / .NET / WPF の学習中に理解したこと・詰まったこと・調べたことを記録する。

3 ヶ月後の自分が「あれ、これどう書くんだっけ？」となった時の一次資料として機能させる。

---

## 記録ルール

- **日付ごとに追記**（新しい日付を上に）
- **理解したこと**は簡潔に、コード例つきで
- **詰まったこと**は「症状 → 原因 → 対処」の形式で
- **参考リンク**は必ず一次情報を優先

---

## 2026-07-03 (Day 1: 実装開始準備)

### 学習ゴール

C# / .NET / WPF の環境を整え、プロジェクトを Git 管理下で開発できる状態にする。

### 理解したこと

#### C# の Nullable 参照型（`string?` など）

**本質**: プログラマがヌルポになる可能性に気付けない可能性があるから、それをコンパイル前にロジックとして気づかせてあげるための仕組み。

**Nullable 有効時 (`<Nullable>enable</Nullable>`) の動作**:
- `?` を付けた型 (`string?`) は null 許容
- `?` を付けない型 (`string`) は null 非許容
- コンパイラが null チェック忘れを警告してくれる

**PS7 との対比**:

| 言語 | 発想 | 結果 |
|---|---|---|
| PS7 | 動的、気にせず書ける | 実行時にぬるぽ |
| C# nullable 有効 | null 可能性を型で表現 | コンパイル時に気づける |

**`?` を付ける判断基準**:

- ✅ **付ける** (nullable):
    - 進行中で値が確定していない (`WorkEntry.EndTime`)
    - 任意項目 (`Notes`, `RedmineIssueId`)
    - 検索結果が見つからない可能性
- ❌ **付けない** (non-nullable):
    - 必須項目 (`Id`, `StartTime`)
    - 列挙型 (`Type`)
    - bool / 数値（0 や false は「null ではない値」）

**便利な演算子**:

```csharp
string? name = null;

// null 条件演算子: null なら評価しない
int? len = name?.Length;

// null 合体演算子: null なら代替値
string display = name ?? "名無し";

// パターンマッチング: null チェック + 変数取り出しを一発
if (entry.EndTime is DateTimeOffset endTime)
{
    Console.WriteLine(endTime);
}
```

**参考**:
- Microsoft Learn: https://learn.microsoft.com/ja-jp/dotnet/csharp/nullable-references

#### Git

- **`.gitignore` が効くのは Untracked ファイルのみ**  
  → すでに追跡中のファイルは `.gitignore` に書いても除外されない
  → 「まず `.gitignore` を作ってから `git init`」の順序が正しい

- **`.gitignore` の動作確認方法**  
  ```powershell
  git status --ignored          # 除外されているファイルを明示的にリスト
  git check-ignore -v <path>    # 特定ファイルが除外されるか確認
  ```

- **`dotnet new gitignore`**  
  → .NET プロジェクト用の充実した .gitignore を自動生成できる。標準テンプレなので情報量が多い。

#### Conventional Commits

- コミットメッセージに `type:` プレフィックスを付ける規約
- 主要 type: `feat`, `fix`, `docs`, `refactor`, `test`, `chore`, `style`
- 将来の CHANGELOG 自動生成や履歴の可読性向上に寄与

### 詰まったこと

（現時点で特になし）

### 参考リンク

- [.tps://git-scm.com/docs/gitignore
- [Conventional Commitsnalcommits.org/ja/v1.0.0/

---

---

## 2026-07-06 (Day 2: Models 実装 + JSON シリアライズ実験)

### 学習ゴール

`Models` フォルダに `WorkEntry` / `EntryType` / `DateTimeOffsetJsonConverter` を実装し、
JSON シリアライズが期待通りに動作することを確認する。

### 理解したこと

#### `record` 型

- **プロパティ定義 + コンストラクタ + Equals + GetHashCode + ToString** が自動生成される
- **値等価性** (Value Equality): 参照ではなく値で比較される
- **イミュータブル** (不変) が基本

```csharp
public record WorkEntry(
    Guid Id,
    EntryType Type,
    // ...
);

// with 式で複製+一部変更
var b = a with { Description = "変更" };
```

#### Expression-bodied members

```csharp
public TimeSpan? Duration => EndTime - StartTime;
```

- アロー `=>` で 1 行にプロパティを圧縮
- ラムダ式の `=>` とは**文脈で意味が異なる**（プロパティ定義 vs 引数→式）

#### `is null` / `is not null`

- パターンマッチングによる null 判定
- `== null` より安全（演算子オーバーロードの影響を受けない）
- **モダンな C# では `is null` が推奨**

#### `[JsonIgnore]` 属性

- プロパティを JSON シリアライズから除外する
- 計算プロパティ（`Duration` など）は永続化不要 → `[JsonIgnore]` を付与

```csharp
[JsonIgnore]
public bool IsInProgress => EndTime is null;
```

**属性 (Attribute) の思想**: メタデータでライブラリの振る舞いを制御する
（PS7 の `[Parameter(Mandatory=$true)]` と同じ発想）

#### カスタム `JsonConverter<T>`

- `System.Text.Json` のシリアライズを型ごとにカスタマイズできる
- **`Read()` と `Write()` を override** する
- **`ref Utf8JsonReader reader`**: JSON 読み込み位置を保持するリーダー
- **`Utf8JsonWriter writer`**: JSON 書き込み用ライター

```csharp
public class DateTimeOffsetJsonConverter : JsonConverter<DateTimeOffset>
{
    private const string Format = "yyyy-MM-ddTHH:mm:sszzz";

    public override DateTimeOffset Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var value = reader.GetString();
        return DateTimeOffset.Parse(value!, CultureInfo.InvariantCulture);
    }

    public override void Write(
        Utf8JsonWriter writer,
        DateTimeOffset value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
    }
}
```

#### `CultureInfo.InvariantCulture`

- **カルチャ非依存**で文字列パース/フォーマットを行う
- 日付・数値の書式は地域設定で変わりうる → **ISO 8601 は必ず `InvariantCulture` 指定**
- **これを忘れると地域設定によって挙動が変わる隠れバグになる**

#### 日付フォーマット文字列

| 記号 | 意味 | 例 |
|---|---|---|
| `yyyy` | 4桁年 | `2026` |
| `MM` | 2桁月 | `07` |
| `dd` | 2桁日 | `06` |
| `HH` | 2桁時 (24h) | `09` |
| `mm` | 2桁分 | `49` |
| `ss` | 2桁秒 | `55` |
| `fff` | ミリ秒 | `307` |
| `zzz` | タイムゾーン (±HH:mm) | `+09:00` |

**注意**: `MM` (月) と `mm` (分) は大文字小文字で意味が違う ← 典型的なバグ源

#### `const` vs `static readonly`

- `const`: コンパイル時定数 (プリミティブ型と string のみ)
- `static readonly`: 実行時初期化可能 (クラス、複雑な計算結果)

### 詰まったこと

#### 予想外の成功: `DateOnly` が標準対応済みだった

**症状**: `DateOnlyJsonConverter` を実装せず JSON シリアライズしたところ、
エラーが出ずに `"2026-07-06"` として正常出力された。

**原因**: .NET 8 以降、`System.Text.Json` が `DateOnly` を標準サポートするようになった。
設計時 (ADR-0006 作成時) の想定が古かった。

**対処**:
- `DateOnlyJsonConverter` の実装は不要と判断し、実装せず
- 代わりに `DateTimeOffset` の精度過剰問題 (マイクロ秒 7桁) を発見し、
  `DateTimeOffsetJsonConverter` を新規実装
- ADR-0006 に「実装時の発見」セクションを追記して履歴として残した

**学び**:
- **設計は完璧じゃない、実装で発見がある**
- ADR は上書きではなく追記で履歴を残す (責任追及ではなく学びの記録)

### 参考リンク

- Microsoft Learn: [レコps://learn.microsoft.com/ja-jp/dotnet/csharp/language-reference/builtin-types/record
- Microsoft Learn: [JsonConverter&lt;T&gt;](https://learn.microsoft.com/ja-jp/dotnet/apization.jsonconverter-1
- Microsoft Learn: [System.Text.Json の DateOnly サポート](https://learn.microsoft.com/em-text-json-support
- Microsoft Learn: [カスタム書式指定文字列](https://learn.microsoft.com/tandard/base-types/custom-date-and-time-format-strings

---
---

## 2026-07-06 (Day 3: Services 層と async/await 実践)

### 学習ゴール

`Services/JsonLinesStorage.cs` を実装し、`WorkEntry` の JSONL ファイル永続化 (追記・読み込み) が動作することを確認する。
併せて `async/await` の本質的理解を得る。

### 理解したこと

#### インターフェース (`interface`)

- **実装を持たない契約** を定義する
- 命名慣習: `I` プレフィックス (`IStorageService`)
- **多重実装可能** (クラスの単一継承と対照的)
- 実装は `class ClassName : IInterface` と書く

```csharp
public interface IStorageService
{
    Task AppendAsync(WorkEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(DateOnly date, CancellationToken ct = default);
}

public class JsonLinesStorage : IStorageService { /* 実装 */ }
```

**設計上の意義**:*抽象に依存させることで、将来 SQLite 実装に差し替え*能 (ADR-0020)。

#### `async` / `awa*t`

**本質**: **`await` は「そこで待つ」ではなく「一時停止して呼び出し元に戻る」**

**タイムラインの理解**:
```
Console.WriteLine("A");   *    → A 出力
await SomeI*OperationAsync();  → ここでメソッド一時停止、呼*出し元に制御が*る
                                *I/O 完了後にメソッド再開)
Console.WriteLine(*B");        → B 出力
```*
**ルール**:
- `async` メソッドの戻り値は `Tas*` または `Task<T>`
- `async` メソッド*でのみ `await` 使用可
- **`async void` は*則避*る** (イベントハンドラのみ例外)
- 例外処*は同期と同じく `try-catch` で OK

***り値の使い分け**:

| 戻り値 | 用途 |
|---|---|*| `void` (* async) | 通常の同期メソッド |
| `async voi*` | イベントハンドラ専用 |
| `async Task` | *り*なしの非同期 (呼び出し元が完了を待てる) |
| `async*Task<T>` | T 型の結果を返す非同期 |

#### 「a*ait 忘れ」の危険性

```cs*arp
// ❌ バグ: 完了を待たずに次に*む
_storage.AppendAsync(entry);
Hid*Message();  // 書き込み前*呼ばれる可能性

// ✅ 正解* 完了を待つ
await _storage.AppendAsync(*ntry);
HideMessage();
```

コンパイラは *CS4*14` 警告を出すが、`_ = ...` で*図的に破棄する場合は抑制可能。

#### 「async は*染する」

非同期メソッドを `await` するには、呼び出し元も*`async` である必要がある。*非同期化を始めると、その連鎖が上位に伝わる。

#### `*` (Discard) の意図的な破棄

```csharp
_ =*RunSt*rageExperimentAsync();
```

- **戻り*の `Task` を意図的に無視する意*表示**
- `CS4014` 警告を抑制
- 「投げっぱ*しにします」の宣言
- **本番コード*は避けるべき** (例外を捕捉できない、完了を追跡できない)

##*# `readonly` フィールド

```csharp
priv*te readonly string _dataDirectory;*```

- **コンストラクタでしか代入できない**
- 不変性 *immutability) を担保
- スレッドセーフの土台
- 慣*: private フィールドは `_` プレフィックス

####*非同期ファイル I/O

```csharp
await File.*ppendAllTextAsync(
    filePath,
 *  text,
    new UTF8Encoding(encod*rShouldEmitUTF8Identifier: false),* // BOM なし
    cancellationToken);*
string[] lines = await File.ReadA*lLinesAsync(filePath, cancellation*oken);
```

- **UTF-8 BOM なし**: Po*erShell 等の他*ールとの互換性のため
- **`Encoding.UTF8` は B*M 付き** なので明示的に `UTF8Encoding(*alse)` を使う

#### `Path.Combine` の重*性

```csharp
Path.Combine(_dataDir*ctory, "*ogs")  // OS 依存の区切り文字を自動処理
```

- *indows: `\`*Linux: `/`
- 余分な区切り文字を自動整理
- **文字列*結は*対避ける** (バグの温床)

#### `Directory.Cr*ateDirectory* の冪等性

```csharp
Directory.CreateD*rectory(_logsDirectory);
```

- 既に*在してもエラーにならない
-*中間ディレクトリも自動作成
- PS7 の `New-Item -F*rce -*temType Directory` と同じ発想

#### `StringBuilder` の使いどころ

```csharp
var *b = new StringBuilder();
foreach (*ar entry in lo*ded)
{
    sb.AppendLine($"...");
*
```

- **文字列連結が繰り返される場合**は*須級
- `string` はイミュータブルなので `+` で*回新しいオブジェクトが作られる
- ループ内での*字列組み立てには `StringBuilder` を使う

####*文字列補間の書式指定子

```csharp
$"*entry.StartTime:HH:mm:ss}"
```

- *:HH:mm:ss` で日時フォーマット指定
- `.To*tring("HH:mm:ss")` と等価だが短い

### 詰まったこと

#### async void の理解が最初曖昧だった

**症状**: 質問1「`Method*()` を呼んで `Console.WriteLine("C")` *順序」で、`A → B → C` と答えた (正*は `A → C → B`)。

**原因**: 「メソッドを呼んだ**了まで待つ」という同期的な感覚が抜けていなかった。`await` は*一時停止して*び出し元に戻る」動作をする。

**対処**: タイムライ*図で動きを追って理解。**「`await` に到達したら制御が戻る」***を核心キーワードとして記憶。

**学び**: 非*期処理の理解は「感覚」ではなく「タイムライン」で追*のが確実。

### 参考リンク

- Microsoft*Learn (async/await): https://learn*microsoft.com/ja-jp/dotnet/csharp/*synchronous-programming/
- Microso*t*Learn (File I/O): https://learn.mi*rosoft.com/ja-jp/dotnet/api/system*io.file
- Microsoft Learn (St*ingBuilder): https://learn.microso*t.com/ja-jp/dotnet/api/system.text*stringbuilder

---
---

## 2026-07-06 (Day 4: 状態機械の実装)

### 学習ゴール

`Services/TimeTracker.cs` を実装し、業務・作業の状態遷移が正しく動作することを確認する。
併せて「推測 → 実験」パターンでの学習を実践する。

### 理解したこと

#### 状態機械 (State Machine)

- **状態**（アプリが取りうるモード）+ **イベント**（操作）+ **遷移**（状態変化）の 3 要素で構成
- WorkLogger では 3 状態 (Idle / Ready / Recording) + 4 イベント (StartBusiness / StartTask / EndTask / EndBusiness)
- 各遷移で副作用（永続化）が発生する

**実務での例**:
- Windows サービスの状態 (`Stopped` → `StartPending` → `Running`)
- ジョブの状態 (`NotStarted` → `Running` → `Completed`)
- VM の状態 (`PowerOff` → `Booting` → `Running`)

#### `InvalidOperationException`

**用途**: **オブジェクトの現在の状態が、そのメソッドの呼び出しに対して無効な場合** に投げる例外。

```csharp
if (State != TrackerState.Ready)
{
    throw new InvalidOperationException(
        $"作業を開始できません。現在の状態: {State} (要求: Ready)");
}
```

**他の例外との使い分け**:
| 例外型 | 用途 |
|---|---|
| `ArgumentException` | 引数が不正 |
| `ArgumentNullException` | 引数が null |
| `InvalidOperationException` | **状態が不正** |
| `NotSupportedException` | 操作自体がサポートされない |
| `NotImplementedException` | まだ実装されてない |

#### `{ get; private set; }` プロパティ

- **外部から読み取り可、書き込みは自身のみ**
- 状態を型で守る (外部から `tracker.State = ...` できない)
- **状態変更は必ずメソッド経由**にする設計

```csharp
public TrackerState State { get; private set; } = TrackerState.Idle;
```

**プロパティ初期化子** (`= TrackerState.Idle`) は、コンストラクタでの代入と等価。

#### `Task.CompletedTask`

**用途**: **`async Task` メソッドで、実際には非同期処理をしていない場合**の戻り値。

```csharp
public Task StartBusinessAsync(CancellationToken cancellationToken = default)
{
    // ... 同期処理のみ ...
    return Task.CompletedTask;
}
```

**利点**:
- インターフェース (`Task` 戻り値) を守る
- 将来非同期化する時にシグネチャ変更不要
- 呼び出し側は常に `await` できる

#### `record` の `with` 式

**用途**: **元のオブジェクトを変更せず、一部だけ変えた新しいオブジェクトを作る**。

```csharp
var completedEntry = CurrentWorkEntry! with { EndTime = now };
```

- record の不変性を保ちながら、部分変更ができる
- PS7 の `.PSObject.Copy()` に相当するが、圧倒的にシンプル

#### null 免除演算子 `!`

**用途**: **開発者が「null ではない」と保証する場合**の警告抑制。

```csharp
var businessDate = CurrentBusinessEntry!.BusinessDate;
```

**使うべきタイミング**:
- ✅ **前提条件チェック済み**の後（`State != Ready` 検証後など）
- ❌ **闇雲に警告消したい**時（危険）

**間違うと実行時に NullReferenceException**。**設計上の保証があるときだけ**使う。

#### 依存性注入 (Dependency Injection)

```csharp
public TimeTracker(IStorageService storage, Func<DateTimeOffset>? clock = null)
{
    _storage = storage;
    _clock = clock ?? (() => DateTimeOffset.Now);
}
```

- **依存を外部から受け取る**設計
- **具象クラスに依存しない**（`IStorageService` インターフェース経由）
- **テスト時にモックを注入できる**
- **クロック注入** (`Func<DateTimeOffset>`) でテスト時に時刻固定可能

#### 連鎖遷移 (ADR-0021)

**Recording 状態で `EndBusinessAsync` を呼んだ場合**:

```csharp
if (State == TrackerState.Recording)
{
    await EndTaskAsync(cancellationToken);  // 先に作業終了
}
// その後、業務終了処理
```

**Phase 1 は確認なしの連鎖遷移、Phase 2 で確認ダイアログ検討** (ADR-0021)。

### 詰まったこと

#### 予測 3 での混同: `CurrentBusinessEntry` vs `CurrentWorkEntry`

**症状**: 「Recording 状態で EndBusinessAsync 後、CurrentWorkEntry は？」の予測で、
結果は正解 (null) だったが、根拠として **`CurrentBusinessEntry = null`** が作用すると誤答。

**原因**: **`EndTaskAsync` の連鎖実行**を追いきれていなかった。
`EndBusinessAsync` 本体の `CurrentBusinessEntry = null` に目が行ったが、実際は
先に呼ばれる `EndTaskAsync` 内の `CurrentWorkEntry = null` が該当。

**対処**: メソッドが別メソッドを呼ぶ場合、**呼び出し先の副作用まで追う**必要がある。
特に非同期メソッドの連鎖では、`await` の先で何が起きるかを意識する。

**学び**: **名前が似たプロパティは混同しやすい**。コード読解時は「変数名を正確に区別」する意識が必要。

### 「推測 → 実験」パターンの実践

Day 4 から意識的に採用した学習パターン:

1. コードの骨格を読む
2. 「こう動くはず」と予測を投げる
3. 実装 + 実行
4. 予測と実際の答え合わせ

**利点**:
- 学習の定着が良い（受動的な写経より）
- 予測のズレから深い理解が得られる
- 「試したい欲」を満たしながら進める

### 参考リンク

- Microsoft Learn (InvalidOperationException): https://learn.microsoft.com/ja-jp/dotnet/api/system.invalidoperationexception
- Microsoft Learn (record with 式): https://learn.microsoft.com/ja-jp/dotnet/csharp/language-reference/proposals/csharp-9.0/records#with-expressions
- Microsoft Learn (null 免除演算子): https://learn.microsoft.com/ja-jp/dotnet/csharp/language-reference/operators/null-forgiving

---

---

## 2026-07-06 (Day 5: XAML/WPF UI 実装デビュー)

### 学習ゴール

MainWindow の UI 骨組みを XAML で作り、状態表示・操作ボタン・履歴リストを配置する。
XAML/WPF の主要概念 (Grid, StackPanel, ItemsControl, DataTemplate, Binding) を実装で理解する。

### 理解したこと

#### XAML の思想

- **XAML = XML でオブジェクト生成とプロパティ設定を書く仕組み**
- 宣言的、階層構造が視覚的
- HTML/CSS + データバインディング の系譜と近い

#### Grid レイアウト

- `<Grid.RowDefinitions>` で行の高さを定義
- 高さ指定の 3 パターン:
    - `Auto`: コンテンツに合わせる
    - `*`: 残りを埋める (複数あると比率配分)
    - 固定値 (`Height="100"`)
- 各要素に `Grid.Row="N"` で配置行を指定
- **推奨レシピ**: 上下は Auto、メインコンテンツ 1 つを `*` で残り埋め

#### コンテナ選択

- **StackPanel**: 単純な縦/横並び (`Orientation="Horizontal"` / `Vertical"`)
- **Grid**: 表形式、複雑なレイアウト
- **GroupBox**: 枠 + タイトル
- **単一子要素ルール**: Window は 1 つの子要素、複数配置はコンテナ経由

#### Margin / Padding の書式

- **2 値**: `"水平, 垂直"` (左右, 上下)
- **4 値**: `"左, 上, 右, 下"` (時計回りではなく LTRB)
- **注意**: 3 値指定は存在しない

#### HorizontalAlignment / VerticalAlignment

- **配置される側の位置**を指定
- 値: `Left` / `Center` / `Right` / `Stretch`
- StackPanel の `Orientation` (並べる方向) とは別概念

#### ItemsControl + DataTemplate + Binding

**リスト表示の 3 点セット**:

```xml
<ItemsControl x:Name="historyList">
    <ItemsControl.ItemTemplate>
        <DataTemplate>
            <StackPanel>
                <TextBlock Text="{Binding TimeRange}" />
                <TextBlock Text="{Binding Description}" />
            </StackPanel>
        </DataTemplate>
    </ItemsControl.ItemTemplate>
</ItemsControl>
```

コード側で:
```csharp
historyList.ItemsSource = samples;  // List<T> を流し込む
```

**PS7 対比**: `ForEach-Object` に近い。`{Binding}` は `$_` 相当。

#### x:Name

- **XAML 要素に名前を付ける**
- C# コードから変数名でアクセス可能
- 例: `x:Name="historyList"` → C# で `historyList.ItemsSource = ...`

#### ScrollViewer

- **中身が溢れたらスクロールバー**
- `VerticalScrollBarVisibility="Auto"` で自動表示
- 箱の大きさとスクロール制御を分離する思想

### 詰まったこと

#### WPF はカラー絵文字を標準サポートしない

**症状**: `<TextBlock Text="💤" />` を描画すると、絵文字がモノクロ (白黒) 表示になる。

**原因調査**:
- WPF は DirectWrite の色付きフォント (COLR/CPAL) を活用しない設計
- UWP/WinUI の `TextBox.IsColorFontEnabled` に相当する機能なし
- 2014 年から 2026 年現在まで既知の制約

**試したが効かなかった対処**:
- `FontFamily="Segoe UI Emoji"` を指定 → 白黒のまま (Segoe UI Emoji 自体がモノクロで描画される)

**判断**: ADR-0022 で「Phase 1 はモノクロで割り切り、Phase 2 で自前アイコン化」を決定。

**学び**:
- 一次情報 (Microsoft Learn, Stack Overflow) を確認する重要性
- 推測でエラー対処を進めると時間が無駄になる
- ライブラリの既知制約は先に調べる癖をつける

### 参考リンク

- Microsoft Learn (Grid class): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/controls/grid
- Microsoft Learn (ItemsControl): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/controls/itemscontrol
- Microsoft Learn (Data binding overview): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/data/data-binding-overview
- Stack Overflow (WPF color emoji): https://stackoverflow.com/questions/49721440/display-colored-emoji-instead-of-black-and-white

---

---

## 2026-07-06 (Day 6: 状態機械と UI の接続)

### 学習ゴール

MainWindow の UI 骨組みと TimeTracker を接続し、
ボタン押下で実際に業務・作業を記録できる状態にする。
状態遷移が Row 0 (状態表示) と Row 1 (ボタン) に動的に反映される仕組みを実装する。

### 理解したこと

#### Loaded イベントによる非同期初期化パターン

**問題**: コンストラクタは async にできない。
だが初期化には非同期処理 (`await LoadAsync()` 等) が必要。

**解決**: Loaded イベントで初期化を実行する。

```csharp
public MainWindow()
{
    InitializeComponent();
    Loaded += MainWindow_Loaded;
}

private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
{
    try
    {
        _config = await configLoader.LoadAsync();
        // ...
    }
    catch (Exception ex)
    {
        MessageBox.Show(...);
    }
}
```

**利点**:
- Window の準備完了後に初期化 (UI 描画とタイミングが揃う)
- `async void` OK (イベントハンドラ)
- try-catch で初期化エラーをユーザーに提示可能

#### Visibility プロパティ (WPF)

WPF の `Visibility` には 3 値ある:

| 値 | 表示 | スペース | 用途 |
|---|---|---|---|
| `Visible` | 表示 | 占有 | 普通の表示 |
| `Hidden` | 非表示 | **占有する** | 透明な穴を空けたい時 |
| `Collapsed` | 非表示 | **占有しない** | 完全に消したい時 (詰まる) |

**HTML との対比**:
- `Hidden` = CSS の `visibility: hidden;`
- `Collapsed` = CSS の `display: none;`

**今回の状態別 UI 切り替え**では `Collapsed` を使用。
Idle (1行) / Ready (2行) / Recording (4行) で表示要素数が違うため、
スペースを詰められる `Collapsed` が適切。

#### x:Name によるコード側からのアクセス

```xml
<StackPanel x:Name="idleStatusGroup" Visibility="Visible">
```

コード側:
```csharp
idleStatusGroup.Visibility = Visibility.Collapsed;
```

**XAML と C# の連携の基本パターン**。
Phase 2 で MVVM 化する際は Binding に置き換え予定。

#### イベントハンドラの命名と async void

```xml
<Button Click="StartBusinessButton_Click" />
```

```csharp
private async void StartBusinessButton_Click(object sender, RoutedEventArgs e)
{
    // ...
}
```

**命名慣習**: `<x:Name>_<EventName>` の形式 (PascalCase)

**`async void` が許されるケース**:
- イベントハンドラのみ (シグネチャが決まってるため)
- 例外を必ず try-catch で捕捉する
- 他のメソッドから呼ばない

#### 状態機械と UI の疎結合

**設計上のポイント**: TimeTracker は UI を知らない。
UI 側が状態変化後に `UpdateStateDisplay()` を明示的に呼ぶ。

```csharp
await _tracker.StartBusinessAsync();
UpdateStateDisplay();  // ← UI 更新は呼び出し側の責務
```

**関心の分離**:
- TimeTracker: 状態管理 + 永続化
- MainWindow: UI の表示制御

将来 MVVM 化する際は、TimeTracker のプロパティ変更通知 (`INotifyPropertyChanged`)
で自動更新する形に置き換える予定。

#### FirstOrDefault (LINQ)

```csharp
var firstProject = _projects.FirstOrDefault();
var firstActivity = firstProject.Activities.FirstOrDefault() ?? "その他";
```

- 条件に合う最初の要素を取得 (または null)
- `??` 演算子と組み合わせてフォールバック値を設定
- PS7 の `Where-Object | Select-Object -First 1` に相当

### 詰まったこと

#### using ディレクティブの追加位置がわからなかった

**症状**: `FirstOrDefault()` を使うために `System.Linq` の追加が必要と言われたが、
どこに書けばいいか不明。

**原因**: C# の using ディレクティブは**ファイルの先頭、namespace 宣言の前**に書く。
既存の using 群にアルファベット順で追加する。

**対処**: 既存の using 群に `using System.Linq;` を追加。

**便利技**: Visual Studio では、赤い波線が出た型に対して **Ctrl + .** を押すと、
必要な using を自動追加してくれる。

**学び**: IDE の補助機能を使えば using 忘れは怖くない。
自力で覚えるのは「アルファベット順」「namespace の前」の 2 点だけ。

### 参考リンク

- Microsoft Learn (WPF Routed Events): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/advanced/routed-events-overview
- Microsoft Learn (Visibility Enum): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.visibility
- Microsoft Learn (async void の是非): https://learn.microsoft.com/ja-jp/archive/msdn-magazine/2013/march/async-await-best-practices-in-asynchronous-programming

---
### S6-5〜6 で追加習得した内容

#### DispatcherTimer (WPF)

C# のタイマーは 3 種類あり、**WPF UI 更新なら DispatcherTimer 一択**:

| タイマー | 動くスレッド | UI 操作 |
|---|---|---|
| `System.Threading.Timer` | ThreadPool | ❌ 例外 |
| `System.Timers.Timer` | 別スレッド | ❌ 例外 |
| **`DispatcherTimer`** | **UI スレッド** | ✅ 安全 |

**基本パターン**:
```csharp
_elapsedTimer = new DispatcherTimer
{
    Interval = TimeSpan.FromSeconds(1)
};
_elapsedTimer.Tick += ElapsedTimer_Tick;

// 起動/停止 (冪等)
_elapsedTimer.Start();
_elapsedTimer.Stop();
```

**Closed イベントで Stop 必須** (リソースリーク防止):
```csharp
Closed += (s, e) => _elapsedTimer?.Stop();
```

#### タイマー Start/Stop の設計思想

**設計判断**: 「状態遷移の副作用としてタイマー制御」を `UpdateStateDisplay()` に集約。

- ✅ `UpdateStateDisplay()` は状態変化時 & Tick 時の両方で呼ばれる
- ✅ Start/Stop は冪等 → 何度呼んでも安全
- ✅ タイマー制御ロジックが 1 箇所に集約 → 保守しやすい

```csharp
if (_tracker.State == TrackerState.Idle)
{
    _elapsedTimer?.Stop();
}
else
{
    _elapsedTimer?.Start();
}
```

#### LINQ の Where + Select + ToList

**フィルタ + 変換 + リスト化のパイプライン**:

```csharp
var displayItems = entries
    .Where(e => e.Type == EntryType.Work && e.EndTime is not null)
    .Select(e => new HistoryDisplayItem { ... })
    .ToList();
```

**PS7 対比**:
```powershell
$entries |
    Where-Object { $_.Type -eq "Work" -and $_.EndTime -ne $null } |
    ForEach-Object { [PSCustomObject]@{ ... } }
```

**LINQ は PS7 のパイプラインと同じ発想**。慣れた感覚がそのまま活きる。

#### TimeSpan の書式指定子

- **`TotalHours`**: 合計時間数（例: 5400秒 = 1.5）
    - `Hours` は 0-23 の時間部分だけ、混同注意
- **`:F1`**: 小数点以下 1 桁のフォーマット
- **例**: `$"({duration.Value.TotalHours:F1}h)"` → `"(1.5h)"`

#### static メソッドの使い分け

**判断基準**:
- **インスタンスフィールドを使う** → 非 static
- **引数だけで完結** → static (軽量、意図明確)

```csharp
private static string FormatTimeRange(...)      // 引数だけ → static
private static string FormatDuration(...)        // 同上
private string FormatProjectAndActivity(...)     // _projects 使う → 非 static
```

#### 履歴更新のタイミング設計

**判断**: 「作業終了時 + 業務終了時」のみ更新 (`FileSystemWatcher` は不採用)。

- ❌ 常時監視 (1 秒ごと): やりすぎ、負荷増
- ❌ ファイル更新検出 (`FileSystemWatcher`): 現在は不要 (2 重起動禁止で対処)
- ✅ **明示的な更新タイミング**: 「新エントリ追加時のみ」で十分

**Phase 2 以降の拡張**: 複数プロセスや外部ツール連携が必要になった時に FileSystemWatcher 検討。

### 詰まったこと (Day 6 分)

#### using ディレクティブの追加位置

**症状**: `System.Windows.Threading` の追加位置が不明。

**対処**: ファイル先頭、namespace の前、アルファベット順で追加。
**便利技**: Visual Studio では **Ctrl + .** で自動追加候補が出る。

---

---

## 2026-07-06 (Day 7: WPF モーダルダイアログの実装)

### 学習ゴール

作業開始時にプロジェクト・作業分類・作業内容などを入力するモーダルダイアログを実装し、
入力値を TimeTracker.StartTaskAsync() に渡して JSONL に永続化する仕組みを完成させる。

### 理解したこと

#### モーダルダイアログ vs モードレスダイアログ

**判断基準 (Hexia の言語化)**:
> **「状態を触ったり、挙動を変えたりする操作は "安全に倒す" ためにモーダルで止める」**

| 種類 | 制御方法 | 用途 |
|---|---|---|
| **モーダル** | `ShowDialog()` | 状態変更を伴う入力 (作業開始、設定変更) |
| **モードレス** | `Show()` | 参照のみ (バージョン情報、通知) |

**モーダル/モードレスと Owner は別概念**:
- モーダル/モードレス: `ShowDialog()` vs `Show()` で決まる
- Owner: `dialog.Owner = this;` で Z-order とライフサイクルの親子関係
- **両方指定するのが定型パターン**

#### ダイアログの定型属性

```xml
<Window Title="作業開始"
        Height="480" Width="450"
        WindowStartupLocation="CenterOwner"
        ResizeMode="NoResize"
        ShowInTaskbar="False">
```

| 属性 | 効果 |
|---|---|
| `WindowStartupLocation="CenterOwner"` | 親の中央に表示 |
| `ResizeMode="NoResize"` | サイズ変更不可 |
| `ShowInTaskbar="False"` | タスクバーに独立して表示しない |

**ボタンの定型属性**:
- `IsCancel="True"`: Esc キーで発火
- `IsDefault="True"`: Enter キーで発火

#### DialogResult による結果通知

```csharp
private void OkButton_Click(object sender, RoutedEventArgs e)
{
    DialogResult = true;   // ← 自動でダイアログが閉じる
}

private void CancelButton_Click(object sender, RoutedEventArgs e)
{
    DialogResult = false;
}
```

呼び出し側:
```csharp
if (dialog.ShowDialog() == true) { /* OK */ }
```

**値の意味**:
- `true`: OK 押**- `false`: Cancel 押下
- `null`: Dia*ogResult 未設定 (× クローズ*の特殊ケース)

#### ComboBox の使い方

**基*パターン**:
```xml
<ComboBox x:Name="p*ojectComboBox"
          *isplayMemberPath="DisplayName"
   *      SelectionChanged="ProjectCom*oBox_SelectionChanged"*/>
```

**特徴**:
- **`ItemsSource`**: リストを渡すだけで*動表示 (ItemsControl と同じ思想)
- **`Disp*ayMemberPath`**: オブジェクトのど*プロパティを表示するか
- **`SelectionChanged`**: 選択変更時のイベント
- **`S*lectedItem`**: 選択された要素そのもの (object* 型)

#### *omboBox の連動更新 (プロジェクト → 作業分類)

```*sharp
private void ProjectComboBox*SelectionChanged(object sender, S*lectionChangedEventArgs e)
{
    i* (projectComboBox.SelectedItem is *rojectMaster selectedProject)
    *
        activityCom*oBox.ItemsSource = selectedProject*Activities;
        if (selectedPr*ject.Activities.Count > 0)
       *{
            activityComboBox.Sel*ctedIndex = 0;*        }
    }
}
```

**ポイント**:
-*`is` パターンで*チェック + キャスト
- 選択されたプロジェクトの Activit*es を*業分類 ComboBox に流し込む
- 初期選択も設定 (UX *上)

#### TextBox の複数行入力

**メモ欄のような*数行入力**:
```*ml
<TextBox x:Name="notesTextBox"
*        Height="60"
         Accep*sReturn="True"           ←*Enter で改行
         TextWrapping="W*ap"            ← 長文で折り返し*         VerticalScrollBarVisibili*y="Auto" />
```

**Enter キーの挙動**:
* 通常の TextBox: Enter*で「開始」ボタン発火 (`IsDefault` の効*)
- **`AcceptsReturn="True"` の Tex*Box**: Enter で改行

#### 入力値バリデーション
***必*項目チェックのベストプラクティス**:
```csharp
if (*tring.IsNullOrWhiteSpace(descripti*nTextBox.Text))
{
    MessageBox.S*ow("作業内容を入力してください。", ...);
    des*riptionTextBox.Focus();   // ← エラー*目にフォーカスを戻す
    return;
}
```

**`I*NullOrWhiteSpace` の意義**:
- `null` * 空文字 `""` / 空白のみ `"   "` を一発でチェック
* `== ""` だと空白のみを見逃す
- PS7 の `:IsNu*lOrWhiteSpace($x)` と同じ

**エラー時のフォー*ス移動**:
- MessageBox 閉じた後、エラー項目にフォー*スを戻す
- UX 向上、ユーザーが即座に修正できる

#### コ*ストラクタ引数による依存注入

**なぜコンストラクタで渡す?**:*```csharp
public TaskStartDialog(I*eadOnlyList<ProjectMaster> project*)
{
    InitializeComponent();
   *_projects = projects;
    // ...
}*```

- **必須データを "作れた時点で確定" させる**
-***後から null になるリスクを排除**
- **readonl* フィールドに保存** → 途中で変更されない保証
- **他の選択*の欠点**:
    - `public` フィールド代入: 代入し*れバグの温床
    - static 共有: グローバル状態、テス*困難

#### 入力値保持プロパティ

```csharp
pub*ic string SelectedProjectId { get;*private set; } = "";
public string*InputDescription { get; private se*; } = "";
public string? InputRedm*neIssueId { get; private set; }
pu*lic string? InputNotes { get; priv*te set; }
```

**設計方針**:
- **外部から読*取り可、書き込み不可** (`private set`)
- **初*値 `""`** で null 参照エラー防止
- **任意項目は *string?`** で null 許容
- **`{ get; p*ivate set; }` パターン** = S4 の `TimeT*acker.State` と同じ

#### 空文字の null 正*化

```csharp
InputRedmineIssueId =*string.IsNullOrWhiteSpace(redmineI*sueIdTextBox.Text)
    ? null
    * redmineIssueIdTextBox.Text.Trim()*
```

**意義**:
- **空文字 `""` と null *混在すると集計時に困る**
- **業務ロジック上「入力なし」は n*ll に統一**
- **`Trim()` で前後の空白削除**

*### 段階的実装のパターン

**S7 の実装は 6 ステップに分***:
1. S7-1: 座学
2. S7-2: ダイアログ骨格 (*の器)
3. S7-3: ComboBox の連動更新
4. S7-*: TextBox 入力欄追加 (見た目完成)
5. S7-5: バ*デーション + 値保持
6. S7-6: MainWindow から*力値受け取り (完成)

**利点**:
- 各段階で動作確認できる*- 詰まったら 1 段階前に戻れる
- コミット単位を細かくできる *今回は最終コミットで一括だが)
- 「動く汚いコード」→「バリデーシ*ン追加」→「本物の入力反映」の順で完成度を上げる

### 詰まった*と

なし (S7 は座学と実装が段階的で、詰まる箇所がなかった)。*
### 参考リンク

- Microsoft Learn (Dia*og boxes overview): https://learn.*icrosoft.com/ja-jp/dotnet/desktop/*pf/app-development/dialog-boxes-ov*rview
- Microsoft Learn (ComboBox)* https://learn.microsoft.com/ja-jp*dotnet/api/system.windows.controls*combobox
- Microsoft Learn (TextBo*.AcceptsReturn): https://learn.mic*osoft.com/ja-jp/dotnet/api/system.*indows.controls.textbox.acceptsret*rn

---

---

## 2026-07-06 (Day 8: 起動時リカバリ機構の実装)

### 学習ゴール

current.json のアトミック書き込みと、起動時の未終了エントリ検出 → 4 択リカバリダイアログ
を実装し、クラッシュ耐性を持つツールに完成させる。

### 理解したこと

#### アトミック書き込みパターン

**3 ファイル戦略**:
- `current.json`: 現行の正式ファイル
- `current.json.tmp`: 書き込み中の一時ファイル
- `current.json.bak`: 直前バージョンのバックアップ

**書き込み手順**:
1. `.tmp` に新内容を書き込む
2. 既存の `.json` を `.bak` にリネーム (退避)
3. `.tmp` を `.json` にリネーム (正式化)

**リネームがアトミック**な理由: NTFS ファイルシステムで、同一ディスク内の
File.Move は原子的に完了 or 失敗する (中途半端な状態にならない)。

**復旧手順**:
1. `.json` が存在 → それを使う
2. `.json` が壊れていて `.bak` があれば → `.bak` から復旧
3. どちらもなければ → null (初回起動 or 正常終了後)

#### CurrentEntryState の設計

```csharp
public record CurrentEntryState(
    WorkEntry? BusinessEntry,
    WorkEntry? WorkEntry,
    DateTimeOffset SavedAt
)
{
    [JsonIgnore]
    public bool HasUnfinishedEntry => BusinessEntry is not null || WorkEntry is not null;
}
```

**設計ポイント**:
- 進行中エントリ (業務・作業) のスナップショット
- `SavedAt` はリカバリ時の "推定終了時刻" として活用
- `HasUnfinishedEntry` は計算プロパティ、`[JsonIgnore]` で永続化除外

#### 4 択リカバリの設計

| 選択肢 | シナリオ | 処理 |
|---|---|---|
| (1) 最終保存時刻で終了 | クラッシュ、確実に働いてた時刻まで記録 | savedAt を EndTime に、JSONL 追記 |
| (2) 現在時刻で終了 | 「今終了する」判断 | Now を EndTime に、JSONL 追記 |
| (3) そのまま復元 | まだ業務中、続きから | TimeTracker に状態復元 |
| (4) 破棄 | 記録を無かったことに | JSONL 追記なし、current.json 削除 |

**設計思想**: (1) が推奨初期選択 = Enter 連打で最も安全な選択が発火する。
(4) 破棄は 2 段階確認で誤操作防止。

#### 依存性注入で 4 サービス連携

RecoveryService は 4 サービスに依存:
- `IStorageService`: JSONL 追記
- `ICurrentEntryStorage`: current.json 操作
- `TimeTracker`: 状態復元
- `Func<DateTimeOffset>`: 現在時刻 (テスト容易性)

**関心の分離**: MainWindow は UI 制御に集中、リカバリロジックは RecoveryService。

#### RadioButton と GroupName

```xml
<RadioButton GroupName="RecoveryChoice" IsChecked="True" />
```

- 同じ `GroupName` 内で 1 つだけ選択可能
- `IsChecked="True"` で初期選択
- WPF の RadioButton は `IsChecked` プロパティで状態管理

#### 「判断を強制する UI」の設計

**キャンセル削除の設計判断** (実装時発見):
- リカバリは "判断を求める" 場面 → キャンセル = 保留は不自然
- キャンセル後の動作が曖昧 (current.json 残る、業務開始で上書き)
- **4 択のいずれかを必ず選ばせる** = 責任所在が明確

**× ボタン無効化の実装**:
```csharp
private void Window_Closing(object? sender, CancelEventArgs e)
{
    if (!_okConfirmed)
    {
        MessageBox.Show(...);
        e.Cancel = true;  // 閉じるをキャンセル
    }
}
```

**WPF の Window.Closing イベント**は `CancelEventArgs.Cancel = true` で
閉じる操作をブロックできる。ATM や銀行 UI と同じ「決断を強制する」思想。

### 詰まったこと

#### バグ 1: NullReferenceException (S9-3)

**症状**: `SaveCurrentStateAsync` で `_currentEntryStorage.SaveAsync(...)` が
NullReferenceException を投げる。

**原因**: TimeTracker のコンストラクタで `_currentEntryStorage = currentEntryStorage;`
の代入が漏れていた。

**警告**: Visual Studio は CS8618 (nullable non-null 必須の未初期化) 警告を
出していたが、警告は無視できるため見落とした。

**学び**:
- **警告も見る癖をつける** (エラーだけでなく)
- **必須依存は non-nullable** で宣言 → コンパイル時に代入漏れ検知
- **プライマリコンストラクタ** (C# 12+) だと構文レベルで漏れを防げる

#### バグ 2: リカバリダイアログが 2 回表示 (S9-5c)

**症状**: リカバリダイアログが起動時に 2 回連続で出る。

**調査プロセス**:
1. 最初は「Loaded イベントが 2 回発火」と推測 → 外れ
2. `Loaded -= MainWindow_Loaded` で 1 回化 → 症状変わらず
3. `CheckAndHandleRecoveryAsync` にスタックトレース出力追加
4. **同じ `MainWindow_Loaded` から異なる行番号 (line 97 と line 108) で 2 回呼ばれてる** ことが判明
5. **`MainWindow_Loaded` の中に `await CheckAndHandleRecoveryAsync();` が 2 箇所書かれていた**

**原因**: リファクタ時に既存の呼び出しを削除せず、新しい位置にも追加してしまった。

**学び**:
- **修正時は Git diff を確認**（何を追加し何を残したか）
- **検索機能で重複呼び出しがないか確認**
- **スタックトレースの行番号で "同じメソッドから複数呼ばれてる" を判別**
- **ログ取得は根本原因特定の最強ツール**

#### 設計改善: キャンセル削除

**気づき**: (3) 復元後にキャンセルすると current.json が残り、次に業務開始
すると上書きされて未終了エントリが消える。

**判断**: 「キャンセル = 判断保留」の意図が UI で実現できない → キャンセル削除。
必ず 4 択のいずれかを選ばせる。

### 参考リンク

- Microsoft Learn (File.Move): https://learn.microsoft.com/ja-jp/dotnet/api/system.io.file.move
- Microsoft Learn (Window.Closing): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.window.closing
- Microsoft Learn (RadioButton): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.controls.radiobutton

---
---

## 2026-07-06 (Day 9: 深夜跨ぎ検出と BusinessDayDialog)

### 学習ゴール

深夜跨ぎ (前日の業務を終了せずに新業務日を迎えた) 状態を検出し、
BusinessDayDialog で 3 択の処理を提示できるようにする。

### 理解したこと

#### 業務日 (BusinessDate) と cutoffHour の関係

**業務日の切り替わり判定**:
```csharp
if (now.Hour < cutoffHour)
{
    return DateOnly.FromDateTime(now.DateTime.AddDays(-1));  // 前日扱い
}
return DateOnly.FromDateTime(now.DateTime);
```

**例 (cutoffHour = 5)**:
| 現在時刻 | 業務日 |
|---|---|
| 09:00 | 今日 |
| 23:00 | 今日 |
| 翌 03:00 | **前日** (cutoff 前、徹夜想定) |
| 翌 05:00 | **翌日** (cutoff 到達、新業務日) |

**境界条件の実装**: `<` (未満) が正解、`<=` にすると 5:00 が前日扱いになりバグ。

#### static class と純粋関数

`BusinessDayCalculator` は **static class + 純粋関数** で実装:

```csharp
public static class BusinessDayCalculator
{
    public static DateOnly CalcCurrentBusinessDate(DateTimeOffset now, int cutoffHour)
    {
        // 引数のみで結果が決まる
    }
}
```

**特徴**:
- インスタンス化不要 (`new` しない)
- 状態を持たない
- 同じ引数なら常に同じ結果 (副作用なし)
- テスト容易 (時刻を引数で渡す)

**S4 の TimeTracker (状態を持つクラス)** と対照的な設計。

#### switch 式 (Expression)

C# 8 以降の switch 式:

```csharp
DateTimeOffset? endTime = choice switch
{
    BusinessDayChoice.EndYesterdayAt2359 => 前日23:59,
    BusinessDayChoice.EndYesterdayAt2200 => 前日22:00,
    BusinessDayChoice.ContinueAsYesterday => null,
    _ => throw new ArgumentOutOfRangeException(nameof(choice))
};
```

**switch 文 (statement) との違い**:
- 式なので**値を返せる** (代入に使える)
- 各ケースが 1 行で簡潔
- `_ =>` で "それ以外" を明示 (網羅性チェック)
- enum の全ケース網羅漏れをコンパイラが警告

#### DateOnly と TimeOnly の合成

```csharp
state.BusinessEntry.BusinessDate.ToDateTime(new TimeOnly(23, 59))
```

**`DateOnly.ToDateTime(TimeOnly)`**:
- 日付 + 時刻 → DateTime に合成
- 意図が型で表現される (Day 3 の DateOnly の思想を継承)

**タイムゾーンの継承**:
```csharp
new DateTimeOffset(
    state.BusinessEntry.BusinessDate.ToDateTime(new TimeOnly(23, 59)),
    state.BusinessEntry.StartTime.Offset)  // ← タイムゾーン継承
```

業務開始時のタイムゾーンを継承 = サマータイム地域や海外拠点対応。

### 詰まったこと

#### バグ: RestoreState の Idle 制約が業務日跨ぎ処理を阻害

**症状**: シナリオ (1) EndYesterdayAt2359 で
`InvalidOperationException: 復元は Idle 状態でのみ実行できます。現在の状態: Recording`

**原因**:
1. S9-5b で `RestoreState` に "Idle 限定" の防御チェックを追加
2. リカバリで Restore → TimeTracker が Recording に
3. BusinessDayDialog で EndYesterdayAt2359 選択 → `RestoreState(null, null)` を Recording から呼ぶ
4. Idle 制約に引っかかって例外

**設計時の想定**: `RestoreState` は起動時リカバリの 1 回だけ
**実装で発見**: 業務日跨ぎ処理でも状態リセットが必要

#### 解決: 選択肢 C（ForceReset メソッド追加）

**4 つの選択肢を検討**:
- A. `RestoreState` の Idle チェック削除 → 意図せぬ呼び出しを防げなくなる
- B. `RestoreState` に `force` フラグ追加 → 呼び出し側が明示的に指定
- C. **`ForceReset` メソッドを新設** → 用途分離、意図明示
- D. `RecoveryService` 側で状態を Idle に戻してから呼ぶ → 責務違反

**選択肢 C を採用**:
```csharp
public void ForceReset()
{
    CurrentBusinessEntry = null;
    CurrentWorkEntry = null;
    State = TrackerState.Idle;
}
```

**理由**:
- `RestoreState` の元の防御チェックを維持 (起動時リカバリの意図が守られる)
- `ForceReset` で "強制的にリセット" の用途が名前で明示
- 既存のコードを変えずに拡張 (**Open-Closed 原則**の実践)

### 「Open-Closed 原則」の実践

**Open for extension, closed for modification**:
- 拡張には開かれている (新メソッド追加 OK)
- 修正には閉じられている (既存メソッドは変えない)

**メリット**:
- リグレッションリスクなし
- 元のメソッドの意図を保持
- 将来の拡張も安全

**Phase 2 で MVVM リファクタする時にも同じ思想が活きる**。

### 参考リンク

- Microsoft Learn (switch 式): https://learn.microsoft.com/ja-jp/dotnet/csharp/language-reference/operators/switch-expression
- Microsoft Learn (DateOnly): https://learn.microsoft.com/ja-jp/dotnet/api/system.dateonly
- Microsoft Learn (静的クラス): https://learn.microsoft.com/ja-jp/dotnet/csharp/programming-guide/classes-and-structs/static-classes-and-static-class-members

---
---

## 2026-07-06 (Day 10: Phase 1 完成 🎉)

### 学習ゴール

Mutex による 2 重起動禁止を実装し、Phase 1 の通しテストで全機能の動作を確認、
Phase 1 を完成させる。

### 理解したこと

#### Mutex による 2 重起動禁止

**基本パターン**:
```csharp
_mutex = new Mutex(true, "Global\\WorkLogger_SingleInstance_Mutex", out bool createdNew);

if (!createdNew)
{
    MessageBox.Show("既に起動しています");
    Shutdown();
    return;
}
```

**設計ポイント**:
- **`Global\\` プレフィックス**: Terminal Services セッション間で共有
- **`out bool createdNew`**: 今回作成したか判定
- **ユニークな名前**: 他アプリと衝突しない識別子
- **`_mutexOwned` フラグ**: `ReleaseMutex()` を呼ぶ責任者を明確化

#### `out` パラメータ

C# の複数戻り値パターン:
```csharp
public void GetInfo(out string name, out int age)
```

- `out` = 呼び出し側の変数に結果を書き込む
- 呼び出し先で必ず代入が必要 (コンパイラチェック)
- PS7 の `[ref]` に近いが、より安全

#### `Application.OnStartup` / `OnExit`

WPF のアプリケーションライフサイクル:
- **OnStartup**: `InitializeComponent` の前
- **OnExit**: 正常終了時のクリーンアップ

**注意**: 強制終了 (タスクマネージャー kill、クラッシュ) では OnExit は呼ばれない。
そのため OS の自動リソース解放に頼る設計が必要。

#### `Application.Shutdown()`

WPF アプリの終了を明示的に指示:
- `return` だけでは終了しない
- `Shutdown()` を呼んでから `return`
- `OnExit` が呼ばれる (正常終了扱い)

### Phase 1 完成の総括

**S0〜S10 の全実装が完了**:
- Models 層 (record 型、Nullable、DateTimeOffset)
- Services 層 (依存性注入、関心の分離)
- 状態機械 (TimeTracker、Idle/Ready/Recording)
- UI (WPF、XAML、コードビハインド)
- 永続化 (JSONL、アトミック書き込み、月次分割)
- リカバリ機構 (4 択、× ブロック)
- 深夜跨ぎ検出 (3 択、cutoffHour)
- 2 重起動禁止 (Global Mutex)

**24 コミット、Conventional Commits 徹底**。
**「実装 → 学び → 実装 → 学び」のリズム**が階段状の履歴に刻まれた。

### バグ発見と修正の履歴 (S1〜S10)

1. **S9-3**: NullReferenceException (フィールド代入漏れ、警告見落とし)
2. **S9-5**: リカバリダイアログ 2 回表示 (同一メソッド内で重複呼び出し)
3. **S9-6d**: RestoreState の Idle 制約が業務日跨ぎ処理を阻害 (Open-Closed 原則で解決)
4. **設計改善**: リカバリダイアログのキャンセル削除 (判断強制 UI)

**すべてのバグ発見が "実装フェーズでの設計改善" に繋がった**。
ADR-0021, ADR-0022 として設計判断を残す運用が定着。

### 次のステップ: Phase 2

**Phase 2 の順序 (Hexia の判断)**:
1. **C**: UX 改善 (アイコン刷新、バリデーション UI) - 5〜10h
2. **B**: 集計 + Excel エクスポート - 8〜12h
3. **A**: MVVM リファクタリング - 15〜20h

**「軽い順で達成感を維持しながら、Phase 6-7 の Redmine 連携に備える」戦略**。

### 参考リンク

- Microsoft Learn (Mutex): https://learn.microsoft.com/ja-jp/dotnet/api/system.threading.mutex
- Microsoft Learn (Application class): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.application

---
---

## 2026-07-06 (Day 11: Phase 2.1 UX 改善 - アイコン刷新 + バリデーション UI)

### 学習ゴール

Phase 2.1 として、モノクロ絵文字を Segoe MDL2 Assets アイコンフォントに置換し、
バリデーション UI を MessageBox から視覚的フィードバックに改善する。

### 理解したこと

#### Segoe MDL2 Assets アイコンフォント

**Windows 10/11 標準搭載のアイコンフォント**:
- 依存ゼロ、ベクター、単色 (Foreground で色付け可能)
- 1000+ 種類のアイコン (Unicode 私用領域 E000-F8FF)

**XAML での使い方**:
```xml
<TextBlock Text="&#xE708;"
           FontFamily="Segoe MDL2 Assets"
           FontSize="24"
           Foreground="Gray" />
```

**要点**:
- `&#x` = XAML の Unicode 16 進表記
- `FontFamily="Segoe MDL2 Assets"` でフォント指定
- `Foreground` で色付け (絵文字と違って自由に指定可能)
- `FontSize` でサイズ (文字として扱われる)

**参考**: https://learn.microsoft.com/ja-jp/windows/apps/design/style/segoe-ui-symbol-font

#### アイコンとテキストの並べ方

**別 TextBlock を StackPanel で横並び** が推奨:
```xml
<StackPanel Orientation="Horizontal">
    <TextBlock Text="&#xE708;"
               FontFamily="Segoe MDL2 Assets"
               FontSize="24"
               Foreground="Gray"
               VerticalAlignment="Center"
               Margin="0,0,10,0" />
    <TextBlock Text="業務未開始"
               VerticalAlignment="Center" />
</StackPanel>
```

**理由**:
- フォントが違う (アイコンは Segoe MDL2 Assets、テキストは通常)
- 色を個別に指定可能
- `<Run>` で 1 つの TextBlock 内に書くこともできるが、複雑化する

#### Button 内のカスタム Content

**現状**: `Content="🌅 業務開始"` で 1 つの文字列
**改善**: `Content` に StackPanel を入れて、アイコン + テキストを分離

```xml
<Button ...>
    <StackPanel Orientation="Horizontal">
        <TextBlock Text="&#xE768;"
                   FontFamily="Segoe MDL2 Assets"
                   Foreground="Green" .../>
        <TextBlock Text="業務開始" .../>
    </StackPanel>
</Button>
```

**Button の Content は文字列だけでなく任意の UI 要素を受け付ける**。

#### 色による視覚言語の確立

**Phase 2.1 で確立した色分け**:

| 意味 | 色 | 使用箇所 |
|---|---|---|
| **非活性** (Idle、待機) | Gray | 業務未開始、作業待機 |
| **業務中** (活動、注意) | DarkOrange | 業務時間のアイコン |
| **集中作業中** | DarkBlue | 作業中のアイコン |
| **開始 / Go** | Green | 業務開始、作業開始ボタン |
| **停止 / Stop** | DarkRed | 業務終了、作業終了ボタン |

**信号機のメタファー** (緑=進む、赤=止まる) を採用。

#### バリデーション UI (視覚的フィードバック)

**Phase 1 の課題**:
- MessageBox で「作業内容を入力してください」→ OK → フォーカス移動
- 操作をブロックする、モダンな UX ではない

**Phase 2.1 の改善**:
- TextBox の枠を赤に (`BorderBrush = Red`)
- エラーメッセージを TextBox の下に赤字で表示
- MessageBox 削除

**実装パターン (アプローチ A: コードビハインド)**:

```csharp
private void ShowValidationError(TextBox textBox, TextBlock errorText)
{
    textBox.BorderBrush = Brushes.Red;
    textBox.BorderThickness = new Thickness(2);
    errorText.Visibility = Visibility.Visible;
    textBox.Focus();
}

private void ClearValidationError(TextBox textBox, TextBlock errorText)
{
    textBox.ClearValue(TextBox.BorderBrushProperty);  // ← デフォルトに戻す
    textBox.ClearValue(TextBox.BorderThicknessProperty);
    errorText.Visibility = Visibility.Collapsed;
}
```

**`ClearValue` の重要性**:
- `BorderBrush = null` は "枠なし" (透明枠)
- **`ClearValue` は WPF のデフォルトスタイルに戻す** (元のグレー枠)
- **DependencyProperty の思想**: 明示的にセットした値をクリアして継承値に戻す

#### TextChanged による即応フィードバック

```csharp
private void DescriptionTextBox_TextChanged(...)
{
    if (!string.IsNullOrWhiteSpace(descriptionTextBox.Text))
    {
        ClearValidationError(descriptionTextBox, descriptionErrorText);
    }
}
```

**入力した瞬間に赤枠が消える** = "あ、直った" の即時実感。

**設計判断の分岐**:
- **アプローチ A (TextChanged で即消える)**: UX 即応性
- **アプローチ B (次回検証時に消える)**: 実装シンプル

今回は A を採用 (即応性優先)。

#### WPF のバリデーション実装方式 (3 択)

| 方式 | 難易度 | 実装量 | 用途 |
|---|---|---|---|
| **A: コードビハインド直接制御** (今回) | ★ | 少 | Phase 1〜2.1 |
| **B: IDataErrorInfo / INotifyDataErrorInfo** | ★★★ | 多 | MVVM 前提 |
| **C: ValidationRule** | ★★ | 中 | XAML 中心、Binding 前提 |

**Phase 2.3 の MVVM リファクタで C の ValidationRule に置き換え予定**。

### 参考リンク

- Microsoft Learn (Segoe MDL2 Assets): https://learn.microsoft.com/ja-jp/windows/apps/design/style/segoe-ui-symbol-font
- Microsoft Learn (WPF Validation): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/data/how-to-implement-binding-validation
- Microsoft Learn (Button.Content): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.controls.button

---
---

## 2026-07-07 (Day 12: Phase 2.2 段階 1 - 集計ロジック実装)

### 学習ゴール

Phase 2.2 の段階 1 として、JSONL からの稼働時間集計ロジックを実装する。
プロジェクト別・作業分類別のネスト集計、業務時間と作業時間の分離を実現する。

### 理解したこと

#### 集計結果の Model 設計

**階層構造で表現**:
```
SummaryResult
├─ ProjectSummary[]
│   └─ ActivitySummary[]
```

**設計ポイント**:
- record 型でイミュータブル
- 内部は分 (double)、外部プロパティで時間 (計算プロパティ)
- SkippedEntryCount で不正データを追跡

#### LINQ の GroupBy（ネスト集計）

**プロジェクト別 → 作業分類別のネスト集計**:
```csharp
var projectGroups = validEntries
    .GroupBy(e => e.ProjectId ?? "(未設定)")
    .Select(pg =>
    {
        var activitySummaries = pg
            .GroupBy(e => e.ActivityCategory ?? "(未設定)")  // ネスト GroupBy
            .Select(ag => new ActivitySummary(...))
            .ToList();
        // ...
    })
    .OrderByDescending(p => p.TotalMinutes)
    .ToList();
```

**PS7 対比**: `Group-Object` の 2 段階適用と同じ発想。
LINQ は静的型付けと IntelliSense で書きやすい。

#### `??` による null 回避

**GroupBy のキーは null NG** のため:
```csharp
.GroupBy(e => e.ProjectId ?? "(未設定)")
```

null を明示的な文字列に変換して、GroupBy が安定動作するようにする。

#### `ToDictionary` によるルックアップテーブル

**プロジェクト ID → 表示名の高速検索**:
```csharp
var projectNameMap = projects.ToDictionary(p => p.Id, p => p.DisplayName);
var displayName = projectNameMap.TryGetValue(projectId, out var name) ? name : projectId;
```

O(1) のルックアップ、マスタが 100 件でも遅くならない。
PS7 の `[hashtable]` に相当。

#### タプル戻り値による複数値返却

**内部ヘルパーメソッドで record 型を作らずシンプルに**:
```csharp
private static (
    IReadOnlyList<ProjectSummary> ProjectSummaries,
    double TotalWorkMinutes,
    int SkippedCount
) SummarizeWorkEntries(...)
```

呼び出し側は分解代入で受け取り:
```csharp
var (projectSummaries, totalWorkMinutes, skippedCount) = SummarizeWorkEntries(...);
```

#### 業務時間 vs 作業時間の分離集計

**Work エントリと BusinessStart エントリを別々に集計**:
- `TotalWorkMinutes`: 作業時間の合計
- `TotalBusinessMinutes`: 業務時間の合計 (BusinessStart から)
- `GapHours`: 業務中の空白時間 (会議、休憩等)

**S1 の設計思想** (Work と BusinessStart の役割分担) が Phase 2.2 で活きた。

#### エラーとスキップの両立

**予測タイムでの判断: 「エラー出しつつスキップ」**:
```csharp
if (entry.EndTime is null)
{
    skippedCount++;
    System.Diagnostics.Debug.WriteLine($"[SummaryService] EndTime null: Id={entry.Id}");
    continue;
}
```

- ログには出す (気づける)
- でも処理は継続 (全集計が止まらない)
- SkippedEntryCount で UI に「N 件スキップ」を通知可能

**実務エンジニアの堅牢性の思想**。

#### 一時テストによる動作確認

**S9-6a の BusinessDayCalculator と同じパターン**:
- MainWindow_Loaded に一時テストコード
- 出力ウィンドウにダンプ
- 実データで検証

**「独立コンポーネント → 統合」の順序** を Phase 2.2 でも継続。

### 参考リンク

- Microsoft Learn (LINQ GroupBy): https://learn.microsoft.com/ja-jp/dotnet/csharp/linq/standard-query-operators/grouping-data
- Microsoft Learn (ToDictionary): https://learn.microsoft.com/ja-jp/dotnet/api/system.linq.enumerable.todictionary
- Microsoft Learn (タプル): https://learn.microsoft.com/ja-jp/dotnet/csharp/language-reference/builtin-types/value-tuples

---

## 2026-07-07 (Day 13: Phase 2.2 段階 2 - SummaryWindow UI + DatePicker UX 改善)

### 学習ゴール

Phase 2.2 段階 2 として、SummaryWindow を実装し、集計結果を DataGrid で表示する。
メニューバーからの起動、期間切り替え、プロジェクト→作業分類の連動選択を実現する。
さらに DatePicker を追加して任意月へのジャンプを可能にする。

### 理解したこと

#### DataGrid の基本

**WPF 標準の表形式データ表示コントロール**。Excel のようなグリッド表示。

**基本パターン**:
```xml
<DataGrid ItemsSource="{Binding SummaryItems}"
          AutoGenerateColumns="False"
          IsReadOnly="True"
          SelectionMode="Single">
    <DataGrid.Columns>
        <DataGridTextColumn Header="プロジェクト"
                            Binding="{Binding ProjectDisplayName}"
                            Width="*" />
        <DataGridTextColumn H*ader="時間 (h)"
                    *       Binding="{Binding TotalHour*, StringFormat=F2}"
              *             Width="100" />
    </*ataGrid.Columns>
</DataGrid>
```

**読み取り*用の集計表示**に必要な属性:
- `AutoGenerateCol*mns="False"`* 明示的に列定義
- `CanUserAddRows="False"**/ `CanUserDeleteRows="False"`: 編集禁*
- `IsReadOnly="True"`: セル編*禁止
- `SelectionMode="Single"`: 単一選*
- `HeadersVisibility="Column*`: 列ヘッダのみ
- `GridLinesVisibility="*orizontal"`: 横罫線のみ
- `Altern*tingRowBackground="#F5F5F5"`: 縞々表示*
#### StringFormat による*式指定

```xml
Binding="{Binding Tota*Hours, StringFormat=F2}"
```

-*`F2`: 小数点 2 桁（例: 1.5 → 1.50）

####**の書式カスタマイズ (ElementStyle)

```xml
<*ataGridTextColumn*Header="時間 (h)"
                  * Binding="{Binding TotalHours, Str*ngFormat=F2}"
                    *idth="100">
    <DataGridTextColum*.El*mentStyle>
        <Style TargetTy*e="TextBlock">
            <Setter*Property="HorizontalAlignment" Val*e="Right"*/>
        </Style>
    </DataGrid*extColumn.ElementStyle>
</DataGrid*extColumn>
```

数値列は右寄せ* Excel の慣習。

#### メニューバー (Menu / M*nuItem)

```xml
<Menu>
    <MenuIt*m*Header="ファイル(_F)">
        <MenuIt*m Header="集計を表示(_S)" Click="ShowSu*maryMenu*tem_Click">
            <MenuItem.*con>
                <TextBlock Te*t="&#xE9F*;"
                           Font*amily="Segoe MD*2 Assets"
                        *  FontSize="14"
                  *        Foreground="DarkBlue" />
 *          </MenuItem.Icon>
       *</MenuIt*m>
        <Separator />
        <*enuItem Header="終了(_X)" Click="Exi*MenuItem_Click" />
    </MenuItem>*</Menu>
```

**ポイント**:
- `(_F)`: A*t+F でメニュー開閉のショ*トカット
- `<MenuItem.Icon>`: アイコンフォント*埋め込み可能
- `<Separ*tor />`: メニュー項目の区切り線
- Phase 2.1 の*イコン統一思*を継承

#### DatePicker による月選択 UX 改善
***Phase 2.2 段階 2 での気づき**:*前月/次月ボタンだけだと、1 年前を見るのに 12 回連*が必要。

**DatePicker 追加で解決**:
```xml*<DatePicker x:*ame="monthDatePicker"
            *idth="130"
            SelectedDat*Format="Short"
            Selecte*DateChanged="M*nthDatePicker_SelectedDateChanged"*/>
```

**メリット**:
- ✅ カレンダーポップアップで**的な月選択
- ✅ テキスト入力で直接ジャンプ（例:*`2025/01/01` → Enter）
- ✅ WPF 標準、依*ゼ*
- ✅ 既存の前月/今月/次月ボタンと併用可能

**選*日を月初に変換**:
```csharp
var selected * monthDatePicker.SelectedDate.Valu*;
_currentMonth*= new DateTimeOffset(
    selected*Year, selected.Month, 1, 0, 0, 0,
*   _currentMonth.Offset);*```

「日を選んでも、その月の初日として扱う」= 月単*のジャンプが目的。

#### 双方向イベントの循環防止フ*グ

**問題**: DatePicker の `SelectedD*te` をコード側で変更すると `SelectedDateChan*ed` が発火して無限ループの可能性。

**解***: フラグで再帰呼び出しを防ぐ:
```cs*arp
private bool _updatingDatePick*r = false;

// コード側からの代入時
_updatin*DatePicker = true;
mon*hDatePicker.SelectedDate = _curren*Month.DateTime;
_updatingDatePicke* = false;

// イベントハンドラで早*リターン
private async void MonthDateP*cker_SelectedDateChanged(...)
{
  * if (_updating*atePicker) return;
    // ...
}
``*

**実務で頻出パターン**: 双方向*イベントを持つ UI では、フラグで循環を止める。

#### as*nc void ラム*式によるイベントハンドラ

```csharp
Loaded += *sync*(s, e) =>
{
    _updatingDatePicke* = true;
    monthDatePicker.Selec*edDate = _currentMonth.DateTime;
 *  _updatingDat*Picker = false;

    await Refresh*sync();
};
```

**Loaded イベントで初回集計*実行**:
- コンスト*クタは同期のため await 不可
- Loaded*は WPF ライフサイクルで UI 描画準備完了後に*火
- イベントハンドラは async void OK (Day 3*の学び)
- ラム*式で async を使えば簡潔に書ける

#### 月末の計算パター*

```*sharp
var from = _currentMonth;   *          // 月初 00:00:00
var to = *currentMonth.AddMonths(1).A*dSeconds(-1);  // 月末 23:59:59
```
***「AddMonths(1) して 1 秒戻す」パターン**:
-*月末の日数（28, 30, 31）を意識せ*に済む
- どの月でも正確に*末を計算

#### DataGrid の SelectedItem*と パターンマッチング

```csharp
private voi* ProjectDataGrid_Selection*hanged(...)
{
    if (projectDataG*id.SelectedItem is ProjectSummary *electedProject)
    {
        acti*ityDataGrid.*temsSource = selectedProject.Activ*tySummaries;
        selectedProje*tLabel.Text = $"作業分類別* {selectedProject.ProjectDisplayNa*e}";
    }
    else
    {
        *ctivityDataGrid.ItemsSource = null*
        selectedProjectLabel.Text*= "*業分類別 (プロジェクトを選択してください)";
    }
}
```

Day 4 で学んだパターンマッチングを DataGrid で*用。

#### マスター・ディテ*ル連動 UI

**2 つの DataGrid でエク*プローラー風 UI**:
- 上: マ*ター (プロジェクト別)
- 下: ディテール (選択したプロジェク*の作業分類)

**Phase 2.3 の MVVM リファクタで検***:
- 現状は SelectionChanged イベントで手動*御 (コードビハインド*
- MVVM 化後は `SelectedItem` を Bindi*g で自動連動可*

#### 一時テストコードの削除タイミング

**S9-6a の*B*sinessDayCalculator と同じパターン**:
- 段* 1 完了時: `*estSummaryServiceAsync` で動作確認
- 段階*2 完了時: 削除、本番の S*mmaryWindow に置き換え

**「独立コンポーネント → *合*→ 一時テスト削除」の 3 段階**が定着。

### 「*いにくさに気づく」姿勢

Phase 1 の「これでいいん*っけ？」（キャンセル削除）、
Phase 2.1 の「ボタンの上はだ**ぽい」（アイコン統一）、
Phase 2.2 の「ボタン連打だるい」*D*tePicker 追加）。

**動いた=完成で*わらせない品質意識**が Phase 2 の各*階で発揮された。

### 参考リンク

- Microsoft Learn (DataGrid): https*//learn.microsoft.com/ja-jp/dotnet*desktop/wpf/controls/datagrid
- Microsoft Learn (Men): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/controls/menu*overview
- Microsoft Learn (DatePicker): https://learn.*icrosoft.com/ja-jp/dotnet/desktop/*pf/controls/datepicker

---*
## 2026-07-07 (Day 14: Phase 2.2 *階 3 - Excel エクスポート)

### 学習ゴール

Ph*se 2.2 段階 3 として、ClosedXML NuGet パッ*ージを導入し、
月次工数報告として上長にそのまま提出できる 3 シー*構成の Excel を出力する。

### 理解したこと

####*NuGet パッケージマネージャー

**.NET エコシステムの依*管理ツール**。R*EL の dnf、Python の pip と同じ思想。

**イン*トール方法**:
- GUI: プロジェクト右クリック → NuGe* パッケージの管理*- CLI: `dotnet add package ClosedX*L`

**`.csproj` の変更**:
```xml
<Ite*Group>
    <PackageReference Inclu*e="ClosedXML" Version="0.104.x" />*</ItemGroup>
```

**依存の自動解決**:
- C*osedXML 導入 → `DocumentFormat.OpenX*l`、`ExcelNumberFormat` 等も自動取得
- `%*SERPROFILE%\.nuget\packages\` に展開
***RHEL/dnf との対比**:
| RHEL/dnf | .N*T/NuGet |
|---|*--|
| `dnf install httpd` | `dotne* add package ClosedXML` |
| `/etc/*um.repos.d/`*| `nuget.config` |
| RPM の依存関係解決 |*NuGet の依存関係解決 |

#### ClosedXML の基* API

**Excel ファイル (.xlsx) を C# から*うライブラリ**。*
**基本パターン**:
```csharp
using var w*rkbook = new XLWorkbook();
var she*t = workbook.Worksheets.Add("シート名"*;
sheet.Cell("A1").Value = "値";
sh*et.Cell("A1").Style.Font.Bold = tr*e;
workbook.SaveAs("output.xlsx");*```

**主要クラス**:
- `XLWorkbook`: Ex*el ファイル全体
- `IXLWorksheet`: 1 つのシー*
- `IXLCell`: 1 つのセル
- `IXLRange`:*セル範囲

**書式設定**:
- `Style.Font.Bold*= true`
- `Style.Fill.BackgroundCo*or = XLColor.LightGray`
- `Style.N*mberFormat.Format = "0.00"`
- `Sty*e.Border.OutsideBorder = XLBorderS*yleValues.Thin`

**便利機能**:
- `shee*.Columns().AdjustToContents()`: 列幅*動調整
- `sheet.Range(1, 1, 5, 3)`: 範*指定して一括書式設定

#### using var 宣言 (C# *+)

```csharp
using var workbook =*new XLWorkbook();
// ... 処理 ...
//*スコープを抜けると自動的に*Dispose()
```

従来の `using (var wor*book = new XLWorkbook()) { ... }` *簡略版。
`IDisposable` のリソース管理がシンプル*書ける。

#### Task.Run による同期 API の非同期*

```csharp
await Task.Run(()*=>
{
    using var workbook = new *LWorkbook();
    // ... 同期処理 ...
 *  workbook.SaveAs(filePath);
}, ca*cellationToken);
```

**なぜ Task.Ru***:
- ClosedXML の SaveAs は同期 API
-*ファイル I/O + CPU 処理を含む
- Task.Run で別*レッド実行 → UI スレッドがブロックされない

**S2 の F*le.WriteAllTextAs*nc との違い**:
- 非同期版 API がある場合: 直接 aw*it
- 非同期版 API がない場合: Task.Run でラップ*
#### Microsoft.Win32.SaveFileDial*g

**WPF 標準のファイル保存*イアログ**:
```csharp
var saveDialog =*new Microsoft.Win32.SaveFileDialog*{*    Title = "Excel エクスポート先の選択",
    Filter = "Excel ファイル (*.xlsx)|*.xlsx",
    DefaultExt = "x*sx",
    FileName = $"稼働時間集計_{_cur*entMonth:yyyyMM}.xlsx"
};

if*(saveDialog.ShowDialog() != true) *eturn;  // キャンセル
// saveDialog.Fil*Name に保存先パスが入る
```

**追加参照不要**（WPF*に組み込まれている）。

#### Process.Start によ*関連付け実行

```csharp
System*Diagnostics.Process.Start(new Syst*m.Diagnostics.ProcessStartInfo
{
 *  FileName = saveDialog.FileName,
*   UseShellEx*cute = true
});
```

**`UseShellEx*cute = true`**:
- Windows のシェル関連付け*使用
- `.xlsx` → Excel（or LibreOffic* Calc）で自動的に開く
- `false` だと実行ファイルパス*して解釈される

PS7 対比: `Invoke-Item` や*`Start-Process` と同じ発想。

#### try-f*nally によるボタン無効化パターン

```csharp
exp*rtExcelButton.IsEnabled = false;
t*y
{
    // 処理...
}
finally
{
    e*portExcelButton.IsEnabled =*true;
}
```

**UX の基本パターン**:
- 処理中* 2 重クリック防止
- 例外が出ても finally で確実に有効*
- ユーザーが状態を認*できる

#### 3 シート構成の設計

**サマリ**:
- 一*で全体把握
- タイトル、期間、生成日時
- サマリ数値（業務*作業、空白）
- プロジェクト別テーブル

**詳細**:
- 全 *ork エントリを時系列順
- 9*列（日付、開始、終了、時間、プロジェクト、作業分類、作業内容、Red*ine、メモ）

**クロス集計**:
- プロジェクト × 作業分*のマトリクス
- 各セル、行合計、列合計、*合計

**「1 シート見ればわかる」から「詳細に追跡した*」まで対応**。

#### プロジェクト名解決の再利用

```c*harp
var projects = await _project*epo.LoadAllAsync(cancellationToken*;*var projectNameMap = projects.ToDi*tionary(p => p.Id, p => p.DisplayN*me);
```

**Phase 2.2*段階 1 の SummaryService と同じパターン**。
関*の分離: ExcelExportService は Excel 生成*集中、
プロジェクト名は IProjectRepository が担*。

### 参考リンク

- ClosedXML GitHub: *ttps://github.com/ClosedXML/Cl*sedXML
- Microsoft Learn (NuGet): *ttps://learn.microsoft.com/ja-jp/n*get/what-is-nuget
- Microsoft Lear* (SaveFileDialog): https://learn.m*crosoft.com/ja-jp/dotnet/api/micro*oft.win32.savefiledialog

---
---

## 2026-07-07 (Day 15: Phase 2.3-3 - TaskStartDialog MVVM リファクタ)

### 学習ゴール

Phase 2.3 のリファクタ第 1 弾として、最もシンプルな TaskStartDialog を MVVM 化する。
CommunityToolkit.Mvvm の属性ベース記述を活用し、
「疎結合なのに近くに感じる」を実装レベルで体感する。

### 理解したこと

#### CommunityToolkit.Mvvm の属性

**`[ObservableProperty]`**:
- private フィールドに付ける
- Source Generator が Public プロパティ + INotifyPropertyChanged 対応を自動生成

**`[NotifyPropertyChangedFor(nameof(X))]`**:
- あるプロパティ変更時に、X プロパティの変更通知も発火
- 計算プロパティを "依存プロパティ変更で自動再計算" させる

**`[NotifyCanExecuteChangedFor(nameof(YCommand))]`**:
- あるプロパティ変更時に、YCommand の CanExecute を再評価
- ボタンの動的有効/無効化 (グレーアウト) を実現

**`[RelayCommand(CanExecute = nameof(CanX))]`**:
- private メソッドに付ける
- Source Generator が XCommand プロパティ (ICommand) を自動生成
- CanExecute として指定したメソッドで有効/無効判定

#### Source Generator の実物

**属性 1 行が 20-30 行の自動生成コードに膨らむ**:
```csharp
[ObservableProperty]
private ProjectMaster? _selectedProject;
```
↓ Source Generator
```csharp
public ProjectMaster? SelectedProject
{
    get => _selectedProject;
    set
    {
        if (!EqualityComparer<ProjectMaster?>.Default.Equals(_selectedProject, value))
        {
            OnSelectedProjectChanging(value);
            OnPropertyChanging(...);
            _selectedProject = value;
            OnSelectedProjectChanged(value);
            OnPropertyChanged(...);
            // NotifyPropertyChangedFor の効果
            OnPropertyChanged(nameof(Activities));
            // NotifyCanExecuteChangedFor の効果
            OkCommand.NotifyCanExecuteChanged();
        }
    }
}
```

**Java Getter/Setter の C# 進化系**:
- Java: 手書き 15 行のボイラープレート
- C# Property: `{ get; set; }` で 1 行
- C# + Source Generator: `[ObservableProperty]` で INotifyPropertyChanged 対応まで含む

#### RequestClose イベントによる View 疎結合

**ViewModel は View の型を知らないまま "閉じる" を指示**:

```csharp
// ViewModel
public event Action<bool>? RequestClose;

[RelayCommand]
private void Ok() => RequestClose?.Invoke(true);

// View
viewModel.RequestClose += result =>
{
    DialogResult = result;
    Close();
};
```

**利点**:
- ViewModel は Window 型に依存しない (テスト容易)
- View 側で "閉じ方" を制御できる

#### View のコード激減

**Before (Phase 2.2)**: TaskStartDialog.xaml.cs 130 行超  
**After (Phase 2.3)**: 15 行

**削減されたもの**:
- バリデーションロジック (CanOk() に集約)
- 5 つの `{ get; private set; }` 出力プロパティ (ViewModel の計算プロパティに)
- ComboBox 連動 (SelectionChanged) (Binding が代替)
- TextChanged イベント (UpdateSourceTrigger=PropertyChanged が代替)
- Phase 2.1 の赤枠バリデーション UI (一旦削除、動的グレーアウトで代替)

**残ったもの**:
- DataContext 設定
- RequestClose 購読
- 初期フォーカス (Loaded で `descriptionTextBox.Focus()`)

#### XAML の宣言的化

**Before (属性ベース)**:
```xml
<ComboBox x:Name="projectComboBox"
          SelectionChanged="ProjectComboBox_SelectionChanged" />
```

**After (Binding ベース)**:
```xml
<ComboBox ItemsSource="{Binding Projects}"
          SelectedItem="{Binding SelectedProject}"
          DisplayMemberPath="DisplayName" />
```

**変化のポイント**:
- x:Name (コードビハインド参照用) 不要
- SelectionChanged (手動連動用) 不要
- Binding が双方向自動同期

#### UpdateSourceTrigger=PropertyChanged

**デフォルト**: TextBox からフォーカスが外れた時に ViewModel 反映  
**PropertyChanged**: 1 文字入力ごとに ViewModel 反映

**用途**: CanOk() のリアルタイム再評価 → OK ボタン動的グレーアウト

**Phase 2.1 のバリデーション UI (MessageBox → 赤枠) より、
さらに一歩進んだ UX** (押せる状態が視覚的にわかる)。

#### Input / Output プロパティの分離

**ViewModel の設計思想**:

| 用途 | プロパティ | 特徴 |
|---|---|---|
| **UI Binding** | `InputDescription` 等 | 生の値、Two-Way |
| **呼び出し元用** | `OutputDescription` 等 | Trim + null 正規化 |

**計算プロパティで常に正規化**:
```csharp
public string OutputDescription => InputDescription.Trim();
public string? OutputRedmineIssueId =>
    string.IsNullOrWhiteSpace(InputRedmineIssueId) ? null : InputRedmineIssueId.Trim();
```

**Phase 1 の TaskStartDialog では "OK 押下時に正規化"** だったが、
**Phase 2.3 では "計算プロパティで常に正規化"** の発想。

### 詰まったこと

なし (座学が十分だったため、実装はスムーズに進行)。

### 「疎結合なのに近くに感じる」の実装レベル確信

**予測 2 の実装確認**: OK ボタン動的グレーアウト
- 作業内容 TextBox に 1 文字入力 → OK ボタン有効化
- 全消去 → OK ボタングレーアウト
- 半角スペースのみ → OK ボタングレーアウト
- **CanOk() が呼ばれる度に評価、UI が自動追従**

**予測 3 の実装確認**: プロジェクト → 作業分類の連動
- プロジェクト ComboBox 変更 → 作業分類 ComboBox 自動更新
- 手動制御コードは 1 行もなし
- **[NotifyPropertyChangedFor(nameof(Activities))] の効果**

**Hexia の "MVC の進化系" 直感と "Java Getter/Setter アナロジー" が
実装で確信に変わった瞬間**。

### 参考リンク

- CommunityToolkit.Mvvm 公式: https://learn.microsoft.com/ja-jp/dotnet/communitytoolkit/mvvm/
- ObservableProperty: https://learn.microsoft.com/ja-jp/dotnet/communitytoolkit/mvvm/generators/observableproperty
- RelayCommand: https://learn.microsoft.com/ja-jp/dotnet/communitytoolkit/mvvm/generators/relaycommand

---

## 2026-07-07 (Day 16: Phase 2.3-4 - RecoveryDialog MVVM リファクタ)

### 学習ゴール

Phase 2.3 のリファクタ第 2 弾として、4 択の RadioButton を持つ
RecoveryDialog を MVVM 化する。TaskStartDialog で掴んだパターンを応用し、
「判断強制 UI」の思想 (× ボタン block、キャンセルなし、2 段階確認) を継続する。

### 理解したこと

#### RadioButton の Binding パターン (個別 bool プロパティ)

**個別 bool プロパティによる Binding**:
```xml
<RadioButton GroupName="RecoveryChoice"
             IsChecked="{Binding IsEndAtSavedTimeChecked}" />
<RadioButton GroupName="RecoveryChoice"
             IsChecked="{Binding IsEndAtNowChecked}" />
```

```csharp
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(SelectedChoice))]
private bool _isEndAtSavedTimeChecked = true;   // デフォルト選択
```

**メリット**:
- シンプル (IValueConverter 不要)
- 各プロパティの初期値でデフォルト選択を表現
- `[NotifyPropertyChangedFor]` で計算プロパティに変更通知

**上級パターン (今回は不採用)**:
- Enum + IValueConverter で 1 プロパティに集約
- Phase 2.3-8 で IValueConverter を扱う時に検討可能

#### 計算プロパティで状態を導出

```csharp
public RecoveryChoice SelectedChoice =>
    IsEndAtNowChecked ? RecoveryChoice.EndAtNow :
    IsRestoreChecked ? RecoveryChoice.Restore :
    IsDiscardChecked ? RecoveryChoice.Discard :
    RecoveryChoice.EndAtSavedTime;
```

**設計思想**:
- **RadioButton の状態が真実の源**、`SelectedChoice` は導出値
- **状態が乖離しない保証** (常に整合的)
- **Confirm() メソッドが状態を書かない** (計算だけ)

**`[NotifyPropertyChangedFor(nameof(SelectedChoice))]` の効果**:
- 各 `IsXxxChecked` 変更時に `SelectedChoice` の変更通知
- XAML の `{Binding SelectedChoice}` (今回未使用) や呼び出し元で自動更新

#### Func<bool> イベントによる View への依頼

**`Action<bool>` (通知のみ)** と **`Func<bool>` (戻り値あり)** の使い分け:

```csharp
// 通知のみ (戻り値なし)
public event Action<bool>? RequestClose;

// 依頼 (View から結果を受け取る)
public event Func<bool>? ConfirmDiscardRequested;
```

**使用例**:
```csharp
// ViewModel の側
if (SelectedChoice == RecoveryChoice.Discard)
{
    var confirmed = ConfirmDiscardRequested?.Invoke() ?? false;
    if (!confirmed) return;
}

// View 側の実装
viewModel.ConfirmDiscardRequested += () =>
{
    var result = MessageBox.Show(...);
    return result == MessageBoxResult.Yes;
};
```

**MVVM の疎結合の真骨頂**:
- ViewModel は MessageBox を知らない、WPF も知らない
- View が「MessageBox の実行」という View 固有の関心を担当
- テスト時は ViewModel を単体テスト可能 (ConfirmDiscardRequested にモック関数を渡す)

**Phase 6-7 の Redmine 連携でも同じパターン**:
- 「送信確認を表示して」を View に依頼
- 「API エラーを表示して」を View に依頼

#### × ボタン block の View 固有ロジック

```csharp
private bool _closedByOk;

private void HandleRequestClose(bool dialogResult)
{
    _closedByOk = dialogResult;
    DialogResult = dialogResult;
    Close();
}

private void Window_Closing(object? sender, CancelEventArgs e)
{
    if (!_closedByOk)
    {
        e.Cancel = true;  // × ボタンでの閉じるをキャンセル
        MessageBox.Show(...);
    }
}
```

**設計判断**:
- **Window.Closing は View 固有の関心**、ViewModel に持たせない
- **MVVM 純粋主義より "動く汚いコード" 戦略** (ADR-0015)
- **判断強制 UI の思想は Phase 1 (S9-5) を継承**

#### Model → ViewModel の変換責任

**MainWindow 側で文字列生成**:
```csharp
private static string FormatBusinessInfo(CurrentEntryState state)
{
    if (state.BusinessEntry is null) return "業務: (なし)";
    return $"業務: {state.BusinessEntry.StartTime:yyyy-MM-dd HH:mm} 開始";
}
```

**なぜ ViewModel の中で行わない?**:
- **CurrentEntryState は Model 層**
- **ViewModel は表示に必要な文字列だけ受け取る** (生の Model を知らない)
- **MainWindow が Model → ViewModel の変換を担当**

**Phase 6-7 の Redmine 連携**:
- Redmine API のレスポンス → ViewModel 用の文字列変換
- 同じパターンが活きる

#### 型の推測ミスと "型を見る" 姿勢

**私 (Copilot) の推測ミス**:
- `state.BusinessStart` と書いたが、実際は `state.BusinessEntry`
- `state.CurrentWork` と書いたが、実際は `state.WorkEntry`

**教訓**:
- **型を確認せずに推測で書くとハマる** (S9-3 の NullReferenceException と同じジャンル)
- **Hexia が Get-Content で中身確認してくれて事なきを得た**
- **「型を見る」姿勢**、Phase 2.3 でも継続

**Phase 6-7 の Redmine API 連携時**:
- API のレスポンス構造を "推測せず確認する" 姿勢が活きる

### 動作確認結果

**全 13 チェック項目達成**:
- 状態情報の Binding 表示 ✅
- デフォルト選択 (1) ✅
- RadioButton の切り替え動作 ✅
- **★× ボタン block、警告 MessageBox** ✅
- **★(4) 破棄選択で確認 MessageBox** ✅
- **★破棄確認「いいえ」でダイアログ残る** ✅
- **★破棄確認「はい」で破棄実行** ✅

**Phase 1 の判断強制 UI + 破棄確認 UX を MVVM 化しても完全再現**。

### View のコード削減

**Before (Phase 1)**: RecoveryDialog.xaml.cs 100 行超  
**After (Phase 2.3-4)**: 約 40 行

**削減されたもの**:
- 4 つの RadioButton の `IsChecked` 判定 (計算プロパティで自動化)
- 状態情報の TextBlock 手動セット (Binding で自動)
- 破棄確認の MessageBox 呼び出し (ViewModel からのイベント経由)

**残ったもの (View 固有の関心)**:
- DataContext 設定
- RequestClose 購読
- ConfirmDiscardRequested 購読
- Window.Closing の × ボタン block

### 参考リンク

- Microsoft Learn (RadioButton Binding): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/controls/radiobutton
- Microsoft Learn (Window.Closing): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.window.closing

---

## 2026-07-07 (Day 17: Phase 2.3-5 - BusinessDayDialog MVVM リファクタ)

### 学習ゴール

Phase 2.3 のリファクタ第 3 弾として、3 択の BusinessDayDialog を MVVM 化する。
RecoveryDialog で確立したパターンを応用し、"サクッと" 完了する。

### 理解したこと

#### RecoveryDialog パターンの再応用

**Phase 2.3-5 は 3 回目の MVVM リファクタ**:
- 2.3-3: TaskStartDialog (新概念多め、感動あり)
- 2.3-4: RecoveryDialog (パターン応用 + Func<bool> 追加学習)
- 2.3-5: BusinessDayDialog (パターンの完全応用、新概念ゼロ)

**リファクタの "3 回目" は圧倒的に速い**:
- ViewModel の骨格作成: 20 分
- XAML の Binding 化: 15 分
- xaml.cs の最小化: 10 分
- MainWindow の呼び出し更新: 15 分

**合計 1 時間強、"サクッと" の実現**。

#### RecoveryViewModel との差分

**削減された要素**:
- Func<bool> の ConfirmDiscardRequested イベント (破棄選択がない)
- View 側の HandleConfirmDiscardRequested (10 行削減)
- ViewModel の Confirm() メソッド内の破棄確認 (5 行 → 1 行)

**共通する要素 (パターン)**:
- [ObservableObject] + [ObservableProperty] + [RelayCommand]
- [NotifyPropertyChangedFor(nameof(SelectedChoice))] で計算プロパティ連動
- Action<bool> の RequestClose イベント
- Window.Closing で × ボタン block (View 固有の関心)

#### 状態情報の設計判断

**現状の XAML に合わせて 4 プロパティに**:
```csharp
public string PreviousBusinessDateText { get; }
public string BusinessStartText { get; }
public string SavedAtText { get; }
public string CurrentBusinessDateText { get; }
```

**RecoveryViewModel (3 プロパティ) との違い**:
- BusinessDayDialog は業務日情報が中心 (前回/現在の業務日を対比表示)
- ユーザーに「業務日が変わった」を強く印象付ける UI 設計 (Phase 1 の S9-6 判断)

**MainWindow 側で 4 つの Format ヘルパーメソッド**:
```csharp
FormatPreviousBusinessDate(WorkEntry?)
FormatBusinessStart(WorkEntry?)
FormatBusinessDaySavedAt(DateTimeOffset)
FormatCurrentBusinessDate(DateOnly)
```

**FormatSavedAt との名前衝突を回避**するため BusinessDay 付きの名前に。
Phase 3 以降で "汎用化" 検討可能。

#### Hexia の "offset で誤魔化す" 記憶が活きた

**Phase 1 (S9-6) の実装時の思い出**:
- 業務日跨ぎテストは「実際に日をまたがないとあかん」
- そこで config.json の BusinessDayCutoffHour を弄って擬似化

**Phase 2.3-5 の動作確認でも同じ方法**:
- BusinessDayCutoffHour: 5 → 23 に変更
- 現在時刻 18:XX が Cutoff (23) より前 → 前日扱い
- 前回 BusinessDate (今日) と 現在 BusinessDate (昨日) が異なる → 跨ぎ検出

**設計時の "テスト容易性への配慮" が Phase 2.3 でも活きる**:
- BusinessDayCalculator を static + 純粋関数にした恩恵
- config で挙動を切り替えられる設計

### 型を見る姿勢の 3 回目

**Phase 2.3 全体で "推測 → 確認 → 実装" のリズムが確立**:

- Phase 2.3-3: TaskStartViewModel のプロパティ名を確認
- Phase 2.3-4: CurrentEntryState.BusinessEntry を確認 (推測 BusinessStart は誤り)
- Phase 2.3-5: BusinessDayDialog の引数名 previousBusinessEntry を確認

**「推測しない、実装を見る」**が Phase 2.3 の教訓。
Phase 6-7 の Redmine API 連携時にも "レスポンス構造を確認する" 姿勢が活きる。

### 動作確認結果

**全 10 チェック項目達成**:
- 状態情報の Binding 表示 (4 項目)
- デフォルト選択 (1)
- RadioButton の切り替え動作
- **★× ボタン block、警告 MessageBox**
- **★Alt+F4 block**
- 3 択すべての正常動作 (JSONL への反映)

**Phase 1 (S9-6) の判断強制 UI を MVVM 化しても完全再現**。

### Phase 2.3 の折り返し進捗

- ✅ 2.3-1: 座学 + 計画
- ✅ 2.3-2: NuGet 導入
- ✅ 2.3-3: TaskStartDialog
- ✅ 2.3-4: RecoveryDialog
- ✅ 2.3-5: BusinessDayDialog ← 今回
- ⬜ 2.3-6: SummaryWindow (DataGrid の Binding が新概念)
- ⬜ 2.3-7: MainWindow (集大成)
- ⬜ 2.3-8: HistoryDisplayItem 廃止 + IValueConverter

**5/8 段階完了、Phase 2.3 の後半戦へ**。

### 参考リンク

- なし (Phase 2.3-4 のパターン応用のため)
 
---*
## 2026-07-07 (Day 18: Phase 2.3-* - SummaryWindow MVVM リファクタ*

### 学習ゴール

Phase 2.3 のリファクタ* 4 弾として、集計 UI + Excel エクスポートを持つ
Su*maryW*ndow を MVVM 化する。新概念 (ObservableCol*ection, DataGrid Binding,
IAsyncRe*ayCommand, partial void* を実装で理解する。

### 理解したこと

#### Obser*ableCollection<T>

**List<T>*との違い**:
- `List<T>`: 変更通知なし、UI に反*されない
- `ObservableCollection<T>`: *INotifyCollectionChanged` を実装、要素追加**除で UI 自動更新

**使い方**:
```csharp
pub*ic ObservableCollection<ProjectSum*ary> Project*ummaries { get; } = new();

// 更新時*ProjectSummaries.Clear();
foreach *var p in summary.ProjectSummaries)*{
    ProjectSummaries.Add(p);
}
`*`

**注意**:
- プロパティは `{ get; }` のみ **etter なし)
- `Clear` + `Add` で中身を入れ*え (プ*パティ丸ごと差し替えは NG)

#### DataGrid の*Binding パターン

**必須の 2 つの Binding***
```x*l
<DataGrid ItemsSource="{Binding *rojectSummaries}"
          Select*dItem="{Binding SelectedProjectSum*ary}" />
```

**マスター・ディテール連動**:
``*csharp
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(SelectedProjectActivities))]
private Projec*Summary? _selectedProjectSummary;
*public IReadOnlyList<ActivitySumma*y> SelectedProjectActivities =>
  * SelectedProjectSummary?.ActivityS*mmaries ?? Array.Empty<ActivitySum*ary>();
```

**動作の連鎖**:
1. ユーザーが上の*DataGrid で*択
2. `SelectedProjectSummary` プロパテ*が変更
3. `[NotifyPropertyChangedFor(*ameof(*electedProjectActivities))]` の効果
4* 下の DataGrid が自動更新

**Phase 2.3-3 *プ*ジェクト → 作業分類連動と同じパターン**、応用可能。*
#### IAsyncRelayCommand と `[Relay*ommand]` の async 版

```csharp
[RelayCommand]
private async Task LoadM*nthAsync() { ... }
```

**Source G*nerator が生成する Command**:
- `LoadMo*thCommand` プロパティ (*AsyncRelayCommand 型)
- 実行中は自動的に Ca*Execute が false (*複実行防止)

**XAML**:
```xml
<Button C*mmand="{Binding LoadMonthCommand}"*/>
```

#### part*al void On***Changed の拡張ポイント

**So*rce Generator が partial void を宣言 →*開発者が実装を提供**:

```csharp
partial vo*d OnSelectedDateChanged(DateTime o*dValue, DateTime newValue)*{
    if (oldValue.Year == newValu*.Year && oldValue.Month == newValu*.Month)
        return;
    _ = Lo*dMonthAsync*);  // fire and forget
}
```

**動作**:
1. `SelectedDate = newValue;` *行
2. Source Generator の setter が `*nSelectedDateChanged(old, new)` を自*呼び出し
3. カ*タムロジックが実行される

**Java Getter/Setter*アナ*ジーの真髄**: 属性で*動生成された setter に、
partial method で拡*ポイントを追加できる*

#### fire and forget パターン (_ = L*adMonthAsync())

**partial void は同*メソッド**、async にできない → `_ = ...` で T*sk を discard。

**Ph*se 1 (S9-3) で学んだパターンの再演**。

#### RequestSaveFileName / Req*estOpenFile の 2 段階イ*ント

**Phase 2.3-4 の Func<bool> の応用*戻り値付* 2 段階**:

```csharp
public event F*nc<string, string?>? RequestSaveFi*eName;  // 保存先を取得
public event Fun*<string* bool>? RequestOpenFile;          */ 開くか確認

[RelayCommand]
private as*nc Task ExportEx*elAsync()
{
    var filePath = Req*estSaveFileName?.Invoke(defaultFil*Name);
    if (string.IsNullOrEmpt*(fil*Path)) return;
    
    // Excel 生*
    await _excelExportService.Exp*rtAsync(...);
    
    var shouldO*en = RequestOpenFile*.Invoke(filePath) ?? false;
    if*(shouldOpen) { Process.Start(...);*}
}
```

**View 側の*装**:
```csharp
viewModel.RequestSa*eFileName += HandleRequestSaveFile*ame;  // SaveF*leDialog
viewModel.RequestOpenFile*+= HandleRequestOpenFile;         *// MessageBox
```

**MVVM の疎結合*** ViewModel は SaveFileDialog も Mess*geBox も知らない。
View が View 固有の関心*を担当。

### 詰まったこと

#### 想*外 1: Run.Text の TwoWay 例外

**症状**:*```
System.InvalidOperationExcepti*n:
TwoWay または*OneWayToSource バインドは、型 'SummaryRes*lt' の
読み取*専用プロパティ 'TotalWorkHours' では動作できません*
```

**原因**: `<Run>` タ*の `Text` プロパティは、TextBlock の Text と**
**デフォルトで Mode=TwoWay**。計算プロパティ (g*t の*) に書き込もうとして例外。

**対処**:
```xml*<Run Text="{Binding CurrentSummary*TotalWorkHours, Mode=OneWay, ...}"*/>
```

**教訓**: 読み取り専*プロパティを Binding する時は Mode=OneWay を明*。

#### 想定外 2: Excel ボタン動*グレーアウト

**症状**: 集計完了後も Excel ボタンがグ*ーアウトの*ま。

**原因**: `_currentSummary` に `[*otifyCanExecuteChangedFor(nameof(E*portExcelCommand))]`*属性が付いてなかった (前セッション*了時のコミット漏れ)。

**対処**:
```csharp
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(HasSummary))]
[NotifyCanExecuteChangedFor(nameof(ExportExcelCommand))]  // ← *これを追加
private SummaryResult? _curr*ntSummary;
```

**教訓**: `[RelayCom*and(*anExecute = ...)]` を使う時は、関連プロパティに
*[NotifyC*nExecuteChangedFor]` を必ず追加。

### V*ew のコード削減

**Before (Phase 2.2 段階 * + 段階 3)**: SummaryWindow.xaml.cs * 200-250 行
**After (Phase 2.3*6)**: 約 70 行

**削減されたもの**:
- 月切り替え*ジック (Command 化)
- DataGrid の Selec*ionChanged (*electedItem Binding)
- サマリ数値の手動更新 *Binding)
- Excel エクスポートロ*ック (Command 化 + イベント経由)
- SaveFile*ialog の直接呼び出し (R*questSaveFileName イベント)

**残ったもの (*iew 固有の関心)**:
- DataContext 設定
- R*questS*veFileName 購読 (SaveFileDialog)
- R*questOpenFile 購読 (MessageBox)
- Lo*ded 時*初回集計
- 閉じるボタン (View 固有、Command 化しな*)

### Phase *.3 の進捗

- ✅ 2.3-1〜5: D*alog 3 つ + 準備 + 座学 完了
- ✅ 2.3-6: S*mmaryWindow * 今回
- ⬜ 2.3-7: MainWindow (集大成*DispatcherTimer の MVVM 化*む)
- ⬜ 2.3-8: HistoryDisplayItem 廃* + I*alueConverter

**6/8 段階完了、Phase 2.* の終盤へ**。

### 参考リン*

- Microsoft Learn (ObservableCol*ection): https://learn.microsoft.c*m/ja-jp/dotnet/api/system*collections.objectmodel.observable*ollection-1
- Microsoft Learn (Bin*ing.Mode): https://learn*microsoft.com/ja-jp/dotnet/api/sys*em.windows.data.binding.mode
- Com*unityToolkit.Mvvm (partial*method): https://learn.microsoft.c*m/ja-jp/dotnet/communitytoolkit/mv*m/generators*observableproperty

---

## 2026-07-07 (Day 19: Phase 2.3-7 - MainWindow MVVM リファクタ、Phase 2.3 の集大成)

### 学習ゴール

Phase 2.3 の集大成として、最も複雑な MainWindow (610 行) を MVVM 化する。
DispatcherTimer の MVVM 化、状態機械の Binding、タプル戻り値イベントを実装する。

### 理解したこと

#### DispatcherTimer の MVVM 化

**ViewModel が Timer を保持し、Tick で ObservableProperty を更新**:
```csharp
private readonly DispatcherTimer _elapsedTimer;

[ObservableProperty]
private string _elapsedTimeText = "00:00:00";

public MainViewModel(...)
{
    _elapsedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    _elapsedTimer.Tick += OnElapsedTimerTick;
}

private void OnElapsedTimerTick(object? sender, EventArgs e)
{
    var elapsed = DateTimeOffset.Now - _tracker.CurrentWorkEntry.StartTime;
    ElapsedTimeText = $"経過: {elapsed:hh\\:mm\\:ss}";  // ← UI 自動反映
}
```

**Hexia の洞察**: 「DispatcherTimer も、これまでのリファクタと同様、
役割をはっきり分離してる観点では同じ」。ViewModel が Timer を持ち、
View は Timer を知らない。

#### 状態機械の Binding

**1 つの状態プロパティが多数の派生を連動**:
```csharp
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(IsIdle))]
[NotifyPropertyChangedFor(nameof(IsReady))]
[NotifyPropertyChangedFor(nameof(IsRecording))]
[NotifyPropertyChangedFor(nameof(StatusText))]
[NotifyCanExecuteChangedFor(nameof(StartBusinessCommand))]
[NotifyCanExecuteChangedFor(nameof(StartTaskCommand))]
[NotifyCanExecuteChangedFor(nameof(EndTaskCommand))]
[NotifyCanExecuteChangedFor(nameof(EndBusinessCommand))]
private TrackerState _currentState = TrackerState.Idle;

public bool IsIdle => CurrentState == TrackerState.Idle;
public bool IsReady => CurrentState == TrackerState.Ready;
public bool IsRecording => CurrentState == TrackerState.Recording;
```

**`CurrentState = _tracker.State;` の 1 行で連動するもの**:
- 3 つの状態判定プロパティ (IsIdle/IsReady/IsRecording)
- StatusText
- 4 つの Command の CanExecute

#### BooleanToVisibilityConverter (WPF 標準)

**bool → Visibility の変換**:
```xml
<Window.Resources>
    <BooleanToVisibilityConverter x:Key="BoolToVis" />
</Window.Resources>

<StackPanel Visibility="{Binding IsIdle, Converter={StaticResource BoolToVis}}">
```

**Phase 1 の "コードビハインドで Visibility 制御" が Binding に**:
- Before: `idleStatusGroup.Visibility = Visibility.Visible;`
- After: `{Binding IsIdle, Converter=...}`

**WPF 標準の Converter で追加実装不要** (自前の IValueConverter は Phase 2.3-8)。

#### タプル戻り値イベント (複雑な結果を返す)

**View にダイアログ表示を依頼し、複数の値をタプルで受け取る**:
```csharp
public event Func<(string desc, string projId, string activity, string? redmine, string? notes)?>?
    RequestStartTaskDialog;

// ViewModel の Command 内
var input = RequestStartTaskDialog?.Invoke();
if (input is null) return;  // キャンセル
var (desc, projId, activity, redmine, notes) = input.Value;  // タプル分解
await _tracker.StartTaskAsync(desc, projId, activity, redmine, notes);
```

**View 側**:
```csharp
private (string, string, string, string?, string?)? HandleRequestStartTaskDialog()
{
    var dialog = new TaskStartDialog(...);
    if (dialog.ShowDialog() != true) return null;
    return (dialog.ViewModel.OutputDescription, ...);
}
```

**Phase 2.3-4 の Func<bool>、2.3-6 の Func<string, string?> の発展形**:
タプルで 5 つの値を一度に返す。

#### SyncFromTracker パターン

**TimeTracker の状態を ViewModel に同期する中核メソッド**:
```csharp
public void SyncFromTracker()
{
    CurrentState = _tracker.State;  // ← 状態同期 (連動プロパティ全部更新)
    UpdateBusinessInfoText();
    UpdateWorkInfoText();
    // Timer 制御
    if (_tracker.State == TrackerState.Idle) _elapsedTimer.Stop();
    else _elapsedTimer.Start();
}
```

**Phase 1 の UpdateStateDisplay の役割を分解**:
- Visibility 切り替え → MVVM では不要 (Binding で自動)
- テキスト更新 → UpdateXxxText
- Timer 制御 → SyncFromTracker 内

各 Command 後に SyncFromTracker() を呼ぶ = Phase 1 の UpdateStateDisplay() の再演。

### 詰まったこと

#### メソッドを間違った場所に貼った

**症状**: RefreshHistoryAsync / StopTimer を MainWindow.xaml.cs に貼り、
`LoadTodayHistoryAsync` と `_elapsedTimer` が存在しないエラー。

**原因**: これらのメソッドは MainViewModel の LoadTodayHistoryAsync と
_elapsedTimer を使うため、MainViewModel に置くべきだった。

**教訓**: 「メソッドは、それが使うフィールド/メソッドがある場所に置く」。
指示のコードブロックだけ見ると場所が曖昧になりやすい。

### View のコード削減

**Before (Phase 1〜2.2)**: MainWindow.xaml.cs 610 行
**After (Phase 2.3-7)**: 約 200 行 + MainViewModel

**削減されたもの (→ ViewModel)**:
- UpdateStateDisplay, UpdateBusinessInfo, UpdateWorkInfo
- 4 つのボタン Click ハンドラ
- ElapsedTimer_Tick
- LoadTodayHistoryAsync + フォーマット 3 つ

**残ったもの (View 固有)**:
- サービス初期化 (Loaded)
- ダイアログ表示 (TaskStart/Recovery/BusinessDay)
- 起動時リカバリ + 業務日跨ぎチェック
- メニュー
- リカバリ/業務日跨ぎ用のフォーマットヘルパー

### Phase 2.3 の進捗

- ✅ 2.3-1〜6: 準備 + Dialog 3 つ + SummaryWindow 完了
- ✅ 2.3-7: MainWindow ← 今回、集大成
- ⬜ 2.3-8: HistoryDisplayItem 廃止 + IValueConverter

**7/8 段階完了、Phase 2.3 のラストへ**。

### 参考リンク

- Microsoft Learn (BooleanToVisibilityConverter): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.controls.booleantovisibilityconverter
- Microsoft Learn (ValueTuple): https://learn.microsoft.com/ja-jp/dotnet/csharp/language-reference/builtin-types/value-tuples

---

## 2026-07-07 (Day 20: Phase 2.3-8 - HistoryDisplayItem 廃止、Phase 2 完全完成 🎉)

### 学習ゴール

Phase 2.3 の最終段階として、HistoryDisplayItem (中間変換クラス) を廃止し、
HistoryItemViewModel に置き換える。IValueConverter の適用是非を判断し、
Phase 2.3 完成 → Phase 2 完全完成を達成する。

### 理解したこと

#### IValueConverter の適材適所

**IValueConverter が適するケース**:
- 値 1 個の単純変換 (bool → Visibility、Phase 2.3-7 で使用)
- 外部データ参照が不要

**IValueConverter が苦手なケース**:
- 外部データ参照が必要 (projects リストでの名前解決)
- 複数の値を組み合わせる

**Converter で projects 参照が困難な理由**:
- 静的フィールド → グローバル状態、テスト困難
- MultiValueConverter → XAML が複雑化
- DI コンテナ → Phase 2.3 のスコープ外

#### C 案: Converter を使わず ViewModel で解決

**設計判断**: HistoryDisplayItem を廃止し、HistoryItemViewModel に置き換え。
IValueConverter は使わず、ViewModel で表示変換する。

```csharp
public class HistoryItemViewModel
{
    private readonly WorkEntry _entry;
    private readonly string _projectDisplayName;  // ← 解決済みの名前を受け取る

    public HistoryItemViewModel(WorkEntry entry, string projectDisplayName)
    {
        _entry = entry;
        _projectDisplayName = projectDisplayName;
    }

    public string TimeRange => $"{_entry.StartTime:HH:mm}-{_entry.EndTime:HH:mm}";
    public string Duration => _entry.Duration is { } d ? $"({d.TotalHours:F1}h)" : "(不明)";
    public string Description => _entry.Description ?? "(内容なし)";
    public string ProjectAndActivity => $"[{_projectDisplayName}] / [{_entry.ActivityCategory}]";
}
```

**HistoryDisplayItem との違い**:
- HistoryDisplayItem: string の詰め合わせ、ViewModel が変換して詰める
- HistoryItemViewModel: WorkEntry 保持 + 計算プロパティで表示変換 (単一責任)

**projects 解決は呼び出し側 (MainViewModel) で**:
```csharp
var projectName = _projectList
    .FirstOrDefault(p => p.Id == e.ProjectId)?.DisplayName
    ?? e.ProjectId ?? "(不明)";
return new HistoryItemViewModel(e, projectName);
```

#### プロパティ名を揃える設計の妙

**HistoryDisplayItem と HistoryItemViewModel でプロパティ名を同一に**:
- TimeRange, Duration, Description, ProjectAndActivity

**効果**: XAML の DataTemplate (`{Binding TimeRange}` 等) が無変更で動く。
型が変わってもプロパティ名が同じなら Binding は動作する。

#### プロパティパターンによる null 安全

```csharp
public string TimeRange =>
    _entry.EndTime is { } end
        ? $"{_entry.StartTime:HH:mm}-{end:HH:mm}"
        : $"{_entry.StartTime:HH:mm}-";
```

`is { } end` で「null じゃなければ end に代入」。
EndTime が null (進行中) でも安全に処理。

#### 安全なリファクタ手順 (新旧並行)

1. 新モデル (HistoryItemViewModel) を作成
2. MainViewModel を新モデルに切替
3. 動作確認 (旧と同じ見た目を確認)
4. 旧モデル (HistoryDisplayItem) 削除
5. 再ビルド確認

**「新旧並行 → 切替 → 動作確認 → 旧削除」**で、動かない期間を最小化。

### Phase 2.3 完成 (MVVM リファクタ全 8 段階)

- ✅ 2.3-1: 座学 + 計画
- ✅ 2.3-2: CommunityToolkit.Mvvm 導入
- ✅ 2.3-3: TaskStartDialog (130 行 → 15 行)
- ✅ 2.3-4: RecoveryDialog (Func<bool> 疎結合)
- ✅ 2.3-5: BusinessDayDialog ("サクッと")
- ✅ 2.3-6: SummaryWindow (DataGrid Binding)
- ✅ 2.3-7: MainWindow (集大成、610 行 → 200 行)
- ✅ 2.3-8: HistoryDisplayItem 廃止 (Converter の適材適所)

### Phase 2 完全完成 🎉

- ✅ Phase 2.1 (C): UX 改善 (アイコン刷新、バリデーション UI)
- ✅ Phase 2.2 (B): 集計 + Excel エクスポート (3 シート構成)
- ✅ Phase 2.3 (A): MVVM リファクタ (全 View を MVVM 化)

**「動く汚いコード」から「保守可能な MVVM コード」への昇華完了**。
Phase 6-7 の Redmine 連携に耐える土台が完成。

### Phase 2 全体で習得した MVVM 技術

- CommunityToolkit.Mvvm 全属性 (ObservableProperty, RelayCommand 等)
- Source Generator の仕組み
- INotifyPropertyChanged / ICommand の自動生成
- ObservableCollection<T>
- DataGrid の Binding (ItemsSource / SelectedItem)
- IAsyncRelayCommand
- partial void On***Changed
- DispatcherTimer の MVVM 化
- 状態機械の Binding
- BooleanToVisibilityConverter
- IValueConverter の適材適所
- Action<bool> / Func<bool> / Func<(...)?> の疎結合イベント 

### 次のステップ: Phase 3-5 → Phase 6-7

Phase 2 完成により、以下への道が開けた:
- Phase 3-5: データ管理 GUI / 常駐化 / 自動化
- Phase 6-7: Redmine 連携 (最終ゴール)

### 参考リンク

- Microsoft Learn (IValueConverter): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.data.ivalueconverter
- Microsoft Learn (プロパティパターン): https://learn.microsoft.com/ja-jp/dotnet/csharp/language-reference/operators/patterns#property-pattern

---

## 2026-07-07 (Day 21: Phase 3-A - 設定画面、Phase 3 開始)

### 学習ゴール

Phase 3 の第 1 弾として、config.json を GUI で編集する設定画面を実装する。
Phase 2.3 の ViewModel パターンを新規画面で実践し、
数値入力の堅牢化 (3 段防御) と IValueConverter の適材適所を学ぶ。

### 理解したこと

#### ファイルの 3 分類 (設定/データ/状態)

Hexia の設計思想 (Linux FHS 的):
- 設定 (config/projects): exe 同居、変更少 (/etc 相当)
- データ (logs): ユーザーの資産、場所を柔軟に (/var/lib 相当)
- 状態 (current): 常に変動、一時的 (/var/run 相当)

「保存場所を変えたいのはデータ (logs) だけ」という結論。
Phase 2 で「コードの関心の分離」を学び、
Phase 3 で「ファイルの関心の分離」に気づいた。

#### 新しい WPF コントロール

**CheckBox**:
```xml
<CheckBox IsChecked="{Binding WarnOnBusinessDayCrossover}" />
```

**OpenFolderDialog (.NET 8+)**:
```csharp
var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "..." };
return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
```
WinForms の FolderBrowserDialog 不要、WPF 標準に。

#### 数値入力の 3 段防御

int を TextBox に Binding する際の FormatException 対策:

| 層 | 手段 | 防ぐもの |
|---|---|---|
| 1 | PreviewTextInput | 文字 (abc, -) |
| 2 | StringToIntConverter | 空文字、不正値 |
| 3 | CanSave | 範囲外 (0-23 外) |

**PreviewTextInput** (文字ブロック):
```csharp
private void NumericTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
{
    e.Handled = !e.Text.All(char.IsDigit);
}
```

**StringToIntConverter** (空文字対応):
```csharp
public object ConvertBack(object value, ...)
{
    var text = value as string;
    if (string.IsNullOrEmpty(text)) return Binding.DoNothing;  // ← 変換スキップ
    if (int.TryParse(text, out var result)) return result;
    return Binding.DoNothing;
}
```

`Binding.DoNothing` で「変換せず ViewModel の値を維持」= 例外回避。

#### IValueConverter の適材適所 (Phase 2.3-8 との対比)

- Phase 2.3-8: HistoryItemViewModel で projects 解決 → Converter 不適 (外部データ)
- Phase 3-A: StringToIntConverter で string ⇄ int → Converter 最適 (値 1 個変換)

「Converter を使わない選択」と「Converter が最適な選択」を両面から体感。

#### XAML の名前空間 (フォルダ = namespace = xmlns)

自前 Converter を XAML で使う際:
```xml
xmlns:conv="clr-namespace:WorkLogger.Converters"
...
<conv:StringToIntConverter x:Key="StringToInt" />
```

Converters フォルダ = WorkLogger.Converters namespace = conv プレフィックス。
Phase 2.3-7 の BooleanToVisibilityConverter は WPF 標準で宣言不要だったが、
自前クラスは namespace 宣言が必要。

#### データ移行 (LogsMigrationService)

Hexia の判断「移動でなくコピー、元ファイル残す」:
- File.Move ではなく CopyToAsync (useAsync: true で非同期 I/O)
- overwrite: false で既存スキップ
- MigrationResult record で コピー数/スキップ数/エラー を返す

銀行系インフラエンジニアの「データロス回避」の本能をコードに落とし込み。

#### 疎結合イベントの集大成

SettingsViewModel の 5 イベント:
- RequestClose (Action<bool>)
- RequestSelectFolder (Func<string, string?>)
- RequestConfirmMigration (Func<string, bool>)
- RequestShowInfo/Error (Action<string, string>)

Phase 2.3 で学んだ全パターンを 1 つの ViewModel に統合。

### 詰まったこと

#### 数値入力の例外 (2 段階で解決)

**症状**: 業務日境界時刻に空文字/不正値で FormatException が裏で発生。

**1 回目の対処 (LostFocus + PreviewTextInput)**:
- 文字はブロックできたが、空欄でフォーカスを外すと LostFocus で変換 → 例外残存

**Hexia の鋭い指摘**: 「LostFocus だと OK/Enter でどうなる?」
→ LostFocus の不整合の可能性を見抜く。

**2 回目の対処 (StringToIntConverter)**:
- Binding.DoNothing で空文字の変換をスキップ → 例外根絶

**教訓**: 「動くけど気持ち悪い」を放置しない。
往復テスト (work_log → work_log2 → work_log) で既存スキップも検証。

### Phase 3 の進捗

- ✅ 3-A: 設定画面 ← 今回
- ⬜ 3-B: プロジェクトマスタ編集
- ⬜ 3-C: 履歴編集

### 参考リンク

- Microsoft Learn (OpenFolderDialog): https://learn.microsoft.com/ja-jp/dotnet/api/microsoft.win32.openfolderdialog
- Microsoft Learn (Binding.DoNothing): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.data.binding.donothing
- Microsoft Learn (PreviewTextInput): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.uielement.previewtextinput

---

## 2026-07-07 (Day 22: Phase 3-B - プロジェクトマスタ編集、CRUD)

### 学習ゴール

Phase 3 の第 2 弾として、プロジェクトマスタの GUI 編集 (CRUD) を実装する。
論理削除、record の可変ラッパー、DataTrigger を学ぶ。

### 理解したこと

#### CRUD 操作

- Create: プロジェクト追加 (Add Command)
- Read: 一覧表示 (ObservableCollection)
- Update: 編集 (Binding、可変 ViewModel)
- Delete: 論理削除 (IsActive=false)

Phase 3-A (設定、値の書き換えのみ) より複雑。項目の追加/削除が加わる。

#### record の可変ラッパー (ProjectItemViewModel)

**課題**: ProjectMaster は record (不変) → Binding 編集できない。

**解決**: 可変 ViewModel でラップ。
```csharp
public partial class ProjectItemViewModel : ObservableObject
{
    [ObservableProperty] private string _id;
    [ObservableProperty] private string _displayName;
    // ...
    public ProjectItemViewModel(ProjectMaster master) { ... }  // record → VM
    public ProjectMaster ToModel() { ... }                      // VM → record
}
```

Phase 2.3-8 の HistoryItemViewModel と同じ発想 (record を VM で包む)。

#### 論理削除 (IsActive フラグ)

物理削除せず IsActive=false にする (ADR-0024):
- 過去エントリの DisplayName 解決を保つ (トレーサビリティ)
- 新規作業開始 ComboBox は IsActive=true のみ (フィルタ)
- 後方互換: bool IsActive = true (既存 JSON に無くても有効扱い)

#### Activities の改行区切り編集 (判断 B)

ネストした DataGrid を避け、改行区切りテキストで編集:
```csharp
// record → VM
_activitiesText = string.Join(Environment.NewLine, master.Activities);
// VM → record
var activities = ActivitiesText
    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
    .Select(a => a.Trim())
    .Where(a => !string.IsNullOrEmpty(a))
    .ToList();
```

#### DataTrigger (状態に応じたスタイル変化)

一覧で無効プロジェクトをグレー表示:
```xml
<DataTrigger Binding="{Binding IsActive}" Value="False">
    <Setter Property="Foreground" Value="Gray" />
    <Setter Property="FontStyle" Value="Italic" />
</DataTrigger>
```

Phase 2.3-7 の予測 3 で選択肢だった C (DataTrigger) を実装で体感。

### 詰まったこと

#### バグ 1: DataContext 切り替えの落とし穴

**症状**: 編集フォームで `SelectedProject property not found` の例外。

**原因**: StackPanel で
- DataContext="{Binding SelectedProject}" (中身用)
- IsEnabled="{Binding SelectedProject, ...}" (親 VM 参照)
を両方指定 → DataContext 切替後、IsEnabled が SelectedProject を見失う。

**対処**: IsEnabled を親要素 (GroupBox) に移動。
DataContext 切替前の要素なら親 VM のプロパティが見える。

**教訓**: DataContext を切り替える要素では、親 VM のプロパティは参照不可。

#### バグ 2 → 設計改善: トグルボタンの計算プロパティ問題

**症状**: 一覧の無効化/有効化ボタンのラベルが選択時に切り替わらない。

**原因**: ToggleActiveButtonText (計算プロパティ) が
SelectedProject.IsActive (ネストプロパティ) を参照 → 通知が不安定。

**Hexia の気づき**: 「編集側に有効/無効 CheckBox があるなら、
一覧側の無効化ボタンいらなくね?」

**設計改善**: トグルボタンを廃止、CheckBox に一本化。
- 「1 操作 = 1 UI」の原則
- 計算プロパティ問題も消滅 (バグの原因ごと削除)

**教訓**: バグを直すより、バグの原因 (冗長な UI) を消す。YAGNI の実践。

### Phase 3 の進捗

- ✅ 3-A: 設定画面
- ✅ 3-B: プロジェクトマスタ編集 ← 今回
- ⬜ 3-C: 履歴編集

### 参考リンク

- Microsoft Learn (DataTrigger): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/data/how-to-create-a-datatrigger
- Microsoft Learn (DataContext): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/data/data-binding-overview

---

## 2026-07-07 (Day 23: Phase 3-C - 履歴編集、Phase 3 完成)

### 学習ゴール

Phase 3 の最終段階として、履歴編集 (JSONL 書き換え) を実装。
追記オンリー原則の扱い、ComboBox 連動、時刻ハイブリッド入力を学ぶ。

### 理解したこと

#### JSONL 全書き換え + バックアップ (ADR-0025)

追記オンリーの例外。書き換え前に .bak バックアップ:
```csharp
if (File.Exists(filePath))
    File.Copy(filePath, filePath + ".bak", overwrite: true);
await File.WriteAllLinesAsync(filePath, lines, ...);
```

#### 月次ファイルの他業務日保護

月次ファイルに複数業務日が混在するため、
対象日以外は読み込んで保持してから全書き換え:
```csharp
var otherDayEntries = existing.Where(e => e.BusinessDate != targetDate);
var allEntries = otherDayEntries.Concat(editedEntries);
```

#### IsEditable ComboBox によるハイブリッド入力

選択 + キー入力の両立:
```xml
<ComboBox IsEditable="True"
          Text="{Binding StartHour}"
          ItemsSource="{Binding HourOptions}" />
```
- ドロップダウン: 00〜23 選択 (安全)
- キー入力: 数字タイプ (速い)
- PreviewTextInput (数字のみ) + 保存時範囲チェック (2 段防御)

#### 時刻の HH/MM 分離 (Hexia の設計)

"HH:mm" 単一入力の : パースが面倒 → HH と MM を別フィールドに:
- 各フィールドは純粋な数字
- : は表示のみ (TextBlock)
- 範囲チェックがシンプル (int TryParse + 0-23/0-59)

「複雑さと戦うより、複雑さの原因 (:) を消す」思考。

### 詰まったこと (Hexia の 3 連続の設計改善)

#### 指摘 1: テキスト入力は危険 → ComboBox 連動

プロジェクト/作業分類をテキスト直接入力 → 不整合の危険。
→ プロジェクトマスタから ComboBox 選択、有効のみフィルタ。
既存無効プロジェクトは元値保持 (SelectedProject?.Id ?? _originalProjectId)。

#### 指摘 2: BusinessStart 編集不要 → Work のみ表示

BusinessStart に作業内容を設定できるのは意味的におかしい。
→ 編集画面は Work のみ、BusinessStart は保持して書き戻す。

#### 指摘 3: 時刻の直接入力は危険 → HH/MM 分離ハイブリッド

何の文字でも入る → HH/MM 分離 + IsEditable ComboBox。

#### 追従漏れ: 一覧の時刻表示

HH/MM 分離後、ListBox.ItemTemplate が古い StartTimeText を参照 → 「-」表示。
→ {StartHour}:{StartMinute} に修正。

### Phase 3 完成 🎉

- ✅ 3-A: 設定画面
- ✅ 3-B: プロジェクトマスタ編集 (CRUD、論理削除)
- ✅ 3-C: 履歴編集 (JSONL 書き換え、バックアップ) ← 今回

データ管理 GUI が完成。手動 JSON 編集から卒業。

### Hexia の設計品質意識の成熟

Phase 3 全体で「動く」より「正しい」を追求:
- 3-A: 3 段防御、データコピー
- 3-B: 論理削除、UI 冗長排除 (YAGNI)
- 3-C: ComboBox 連動、BusinessStart 除外、時刻ハイブリッド

「実装を俯瞰して設計の穴を見抜く」目が定着。

### 参考リンク

- Microsoft Learn (ComboBox IsEditable): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/controls/combobox
- Microsoft Learn (File.WriteAllLinesAsync): https://learn.microsoft.com/ja-jp/dotnet/api/system.io.file.writealllinesasync

---

## 2026-07-07 (Day 24: Phase 4-A - タスクトレイ常駐)

### 学習ゴール

Phase 4 の第 1 弾として、タスクトレイ常駐を実装。
Hardcodet.NotifyIcon.Wpf で常駐アプリ化する。

### 理解したこと

#### Hardcodet.NotifyIcon.Wpf

WPF にはタスクトレイ機能が標準で無いため、NuGet パッケージを使用:
```csharp
_trayIcon = new TaskbarIcon
{
    Icon = new System.Drawing.Icon(iconStream),
    ToolTipText = "WorkLogger"
};
```

3 つ目の外部ライブラリ (ClosedXML, CommunityToolkit.Mvvm に続く)。

#### アイコンの 3 箇所適用

1 つの .ico を 3 箇所に:
- **exe アイコン**: .csproj の `<ApplicationIcon>Assets\app.ico</ApplicationIcon>`
- **タイトルバー**: ApplicationIcon の副次効果
- **トレイアイコン**: pack URI でリソース読み込み

```csharp
var iconUri = new Uri("pack://application:,,,/Assets/app.ico");
var iconStream = Application.GetResourceStream(iconUri)?.Stream;
_trayIcon.Icon = new System.Drawing.Icon(iconStream);
```

#### pack URI (WPF リソース参照)

`pack://application:,,,/Assets/app.ico` で埋め込みリソースを参照。
.csproj に `<Resource Include="Assets\app.ico" />` でビルドに含める。

#### × ボタン → トレイ格納 (常駐化の核心)

Window.Closing で終了をキャンセルして Hide:
```csharp
private bool _isExit = false;

private void MainWindow_Closing(object? sender, CancelEventArgs e)
{
    if (!_isExit)
    {
        e.Cancel = true;  // 終了キャンセル
        Hide();           // トレイ格納
    }
}
```

**_isExit フラグで "× 格納" と "完全終了" を分離**:
- × ボタン: _isExit=false → Cancel + Hide
- トレイ「終了」: _isExit=true → 通常終了

#### 既存 Closed 処理との整合

Phase 2.3-7 の MainWindow_Closed (StopTimer) との共存:
- × 格納: Closing で Cancel → Closed 発火せず → Timer 継続
- 完全終了: _isExit=true → Closed 発火 → StopTimer

「型を見る」で既存処理を確認し、整合する実装。

#### トレイアイコンの Dispose (ゴースト防止)

```csharp
private void ExitApplication()
{
    _isExit = true;
    _trayIcon?.Dispose();  // ← トレイアイコン破棄
    Application.Current.Shutdown();
}
```

Dispose しないと終了後もトレイにアイコンが残る (ゴースト)。

#### メニューの終了も ExitApplication に

メニュー「終了」が Close() だと × と同じ (トレイ格納) になるため、
ExitApplication() を呼ぶよう修正 (完全終了)。

### Phase 4 の進捗

- ✅ 4-A: タスクトレイ常駐 ← 今回
- ⬜ 4-B: グローバルホットキー (Win32 RegisterHotKey)
- ⬜ 4-C: ホットキー設定 UI

### Hexia の設計への貢献

- 自作アイコン (別セッションで生成) を採用、統一ブランディング
- ホットキー競合の懸念を事前察知 → 設定変更可能 (4-C) の方針
- 既存 Closed 処理との整合性を確認

### 参考リンク

- Hardcodet.NotifyIcon.Wpf: https://github.com/hardcodet/wpf-notifyicon
- Microsoft Learn (pack URI): https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/app-development/pack-uris-in-wpf

---

## 2026-07-07 (Day 25: Phase 4-B - グローバルホットキー)

### 学習ゴール

Phase 4 の第 2 弾として、グローバルホットキーを実装。
Win32 RegisterHotKey を P/Invoke で呼ぶ。

### 理解したこと

#### P/Invoke (PowerShell の Add-Type と同じ)

C# から Win32 API (C の DLL) を呼ぶ:
```csharp
[DllImport("user32.dll")]
private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
```

PowerShell の Add-Type と同じ発想:
```powershell
Add-Type @"[DllImport("user32.dll")] public static extern bool RegisterHotKey(...);"@
```

インフラエンジニアの Win32 経験がそのまま活きる。

#### 修飾キーのビット OR

```csharp
const uint MOD_CTRL_SHIFT_ALT = MOD_CONTROL | MOD_SHIFT | MOD_ALT;  // 0x0007
```

3 修飾キー (Ctrl+Shift+Alt) は競合が稀。

#### HwndSource でメッセージフック

WPF ウィンドウの Win32 メッセージを受信:
```csharp
var source = HwndSource.FromHwnd(handle);
source.AddHook(WndProc);

private IntPtr WndProc(..., int msg, IntPtr wParam, ...)
{
    if (msg == WM_HOTKEY)  // 0x0312
    {
        int id = wParam.ToInt32();
        HotKeyPressed?.Invoke((HotKeyId)id);
    }
}
```

#### ウィンドウハンドルは Loaded 後

```csharp
var handle = new WindowInteropHelper(this).Handle;
```

Loaded 後なのでハンドル確定 (コンストラクタでは早すぎる)。

#### 操作の 3 経路 (Command 再利用)

作業開始/終了が 3 経路に:
1. ウィンドウのボタン (Phase 2.3-7)
2. グローバルホットキー (Phase 4-B)
3. トレイメニュー (Phase 4-B)

全て MainViewModel の Command を再利用。
「1 つの Command、3 つの入口」= MVVM 疎結合の恩恵。

#### バルーン通知 (見えない操作へのフィードバック)

ホットキー/トレイ操作は画面を見てない可能性 → 通知:
```csharp
_trayIcon?.ShowBalloonTip("作業終了",
    $"作業を終了しました。\n{taskDesc}",
    BalloonIcon.Info);
```

終了前に WorkDescriptionText を取得 (終了でクリアされるため)。

#### トレイメニューの動的グレーアウト

menu.Opened で状態に応じて IsEnabled 更新:
```csharp
menu.Opened += (s, e) =>
{
    startItem.IsEnabled = _viewModel?.IsReady ?? false;
    endItem.IsEnabled = _viewModel?.IsRecording ?? false;
};
```

開く瞬間だけ状態チェック (常時更新は無駄)。
CanExecute の思想をトレイメニューに適用。

#### Dispose で UnregisterHotKey

Phase 4-A の trayIcon Dispose と同じ、明示的クリーンアップ:
```csharp
UnregisterHotKey(_windowHandle, id);
_source?.RemoveHook(WndProc);
```

### Hexia の UX 改善

- 「ホットキー終了、できたかわかりにくい」→ バルーン通知
- 「トレイから作業開始/終了、状態でグレーアウト」→ トレイメニュー拡張

「見えない操作にフィードバック」「状態に応じた操作性」の追求。

### Phase 4 の進捗

- ✅ 4-A: タスクトレイ常駐
- ✅ 4-B: グローバルホットキー ← 今回
- ⬜ 4-C: ホットキー設定 UI

### 参考リンク

- Microsoft Learn (P/Invoke): https://learn.microsoft.com/ja-jp/dotnet/standard/native-interop/pinvoke
- Win32 RegisterHotKey: https://learn.microsoft.com/ja-jp/windows/win32/api/winuser/nf-winuser-registerhotkey

---

## 2026-07-07 (Day 26: Phase 4-C - ホットキー設定 UI、Phase 4 完成)

### 学習ゴール

Phase 4 の最終段階として、ホットキー設定 UI を実装。
キーキャプチャ、config 保存、競合検出、個別 ON/OFF、デフォルト復元。

### 理解したこと

#### キーキャプチャ (PreviewKeyDown)

```csharp
private void HotKeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
{
    e.Handled = true;  // 通常入力を抑制
    var key = e.Key == Key.System ? e.SystemKey : e.Key;  // Alt 対応
    // 修飾キー単体は無視、修飾必須、A-Z/0-9 のみ
    var text = string.Join("+", parts);  // "Ctrl+Alt+1"
}
```

#### 文字列 ⇄ Win32 コード変換

"Ctrl+Shift+Alt+S" を split して修飾キー + 仮想キーコードに:
```csharp
"Ctrl" → MOD_CONTROL, "S" → 0x53
```

範囲演算子 parts[^1] (キー) と parts[..^1] (修飾キー)。

#### 個別 ON/OFF (有効フラグ)

各ホットキーに Enabled フラグ:
- 競合時に該当キーだけ無効化
- 有効フラグ false なら RegisterHotKey しない

#### デフォルト復元 (CreateDefault 再利用)

```csharp
var defaults = AppConfig.CreateDefault();
HotKeyStartTask = defaults.HotKeyStartTask;
```

デフォルト定義は CreateDefault の 1 箇所 (DRY)。

#### 競合検出

RegisterHotKey が false → 失敗 ID リストを返す:
```csharp
public List<HotKeyId> RegisterFromConfig(...)
{
    if (enabled && !TryRegister(id, key)) failed.Add(id);
    return failed;
}
```

起動時に失敗があればバルーン通知。

#### Tag によるホットキー識別

XAML の Tag="StartTask" で、どの TextBox か識別:
```csharp
if (tb.Tag is string tag)
    switch (tag) { case "StartTask": ... }
```

### Hexia の 2 つの提案

- 「個別無効化オプション」→ 有効フラグ 3 つ
- 「デフォルトに戻すボタン」→ ResetHotKeys コマンド

「セーフティネット」の一貫した追求 (Phase 3-A コピー、3-C バックアップに続く)。

### Phase 4 完成 🎉

- ✅ 4-A: タスクトレイ常駐
- ✅ 4-B: グローバルホットキー
- ✅ 4-C: ホットキー設定 UI ← 今回

「常駐 + どこからでも記録 + フルカスタマイズ」の常駐アプリ完成。

### Phase 4 で習得した技術

- Hardcodet.NotifyIcon.Wpf (タスクトレイ)
- Win32 P/Invoke (RegisterHotKey)
- HwndSource メッセージフック
- バルーン通知
- キーキャプチャ (PreviewKeyDown)
- 文字列 ⇄ Win32 コード変換

### 参考リンク

- Microsoft Learn (KeyEventArgs): https://learn.microsoft.com/ja-jp/dotnet/api/system.windows.input.keyeventargs

---

## 2026-07-10 (Day 27: Phase 5 - アイドルリマインダー、記録し忘れ防止)

### 学習ゴール

Phase 5 として、記録し忘れ防止のアイドルリマインダーを実装。

### 理解したこと

#### 状態滞留検出 (Win32 不要、Hexia の設計)

当初 Win32 GetLastInputInfo (PC 操作のアイドル) を想定したが、
Hexia の指摘で「状態滞留」検出に変更:

- 検出したいのは「開始し忘れて放置」
- Recording 中のアイドルは問題なし (会議)
- → PC 操作でなく「状態が変わってから N 分」で検出
- → DispatcherTimer だけ、Win32 不要

「複雑な手段 (Win32) の前に本質 (状態の経過時間) を見る」。

#### IdleMonitor の実装

```csharp
public void NotifyStateChanged(TrackerState newState)
{
    _currentState = newState;
    _lastStateChangeTime = DateTimeOffset.Now;  // 時刻記録
    _notifyCount = 0;                            // リセット
}

private void OnTimerTick(...)
{
    if (_currentState == TrackerState.Recording) return;  // 会議 OK
    var elapsed = (DateTimeOffset.Now - _lastStateChangeTime).TotalMinutes;
    var nextThreshold = _reminderMinutes * (_notifyCount + 1);
    if (elapsed >= nextThreshold)
    {
        _notifyCount++;
        if (_notifyCount >= _maxCount) MaxCountReached?.Invoke(...);
        else ReminderTriggered?.Invoke(...);
    }
}
```

#### VM → View の状態変化通知

MainViewModel の SyncFromTracker で StateChanged イベント発火:
```csharp
CurrentState = _tracker.State;
StateChanged?.Invoke(CurrentState);  // View が IdleMonitor に伝達
```

#### バルーンクリックの状態別動作

- Idle → 業務開始 (即) + 完了バルーン
- Ready → ウィンドウ表示 + 作業開始ダイアログ

TrayBalloonTipClicked イベントで処理。

#### 段階的エスカレーション

N 分ごと通知 → MaxCount 回で確認ダイアログ → No でアプリ終了。
config で全部カスタマイズ可能。

### 時短テストの工夫

通知間隔を 1 分にして数分で全シナリオ確認
(Phase 2.3-5 の「offset で誤魔化す」と同じ発想)。

### Phase 5 完成 🎉

「記録し忘れ防止」で WorkLogger が "気づかせてくれる" アプリに。

### Hexia の設計力

「Win32 使わなくても検出できるんじゃない?」の指摘が、
実装を激シンプルにした (Win32 の複雑さを完全に回避)。
Phase 3-B「ボタンいらなくね?」、3-C「: が面倒」に続く本質思考。

### 参考リンク

- なし (DispatcherTimer + 状態管理のみ、Phase 2.3-7 の応用)

---

## 2026-07-10 (Day 28: Phase 6 - Redmine 読み取り連携完成)

### 学習ゴール

Redmine REST API に接続し、プロジェクトを取得して WorkLogger に取り込む。

### 理解したこと

#### HttpClient + REST API

```csharp
_httpClient.DefaultRequestHeaders.Add("X-Redmine-API-Key", apiKey);
var response = await _httpClient.GetAsync("projects.json");
var result = await response.Content.ReadFromJsonAsync<RedmineProjectsResponse>();
```

Nutanix Prism API 経験が活きた (認証ヘッダ、JSON レスポンス)。

#### ページング (全件取得)

Redmine は 1 ページ最大 100 件。offset を回して全件取得:
```csharp
while (allProjects.Count < page.TotalCount)
{
    // offset から limit 件取得
    offset += limit;
}
```

#### DPAPI 暗号化 (API キー保護)

```csharp
ProtectedData.Protect(bytes, entropy, DataProtectionScope.CurrentUser);
```

- CurrentUser スコープ: 本人の PC でのみ復号可
- redmine.dat に保存、.gitignore + 配布除外
- 別 PC/別ユーザーでは復号不可 (各自設定)

#### PasswordBox (Binding 非対応)

セキュリティ上 Binding 不可 → コードビハインドで橋渡し:
- 入力: PasswordChanged → ViewModel
- 表示: Loaded → PasswordBox

#### 検索フィルタ + DataGridCheckBoxColumn

224 件から検索絞り込み + チェックボックス選択:
```xml
<DataGridCheckBoxColumn Binding="{Binding IsSelected, UpdateSourceTrigger=PropertyChanged}" />
```

#### マージ保存 (Id 照合)

既存 + Redmine 選択分を Id で照合、更新 or 追加。
手動プロジェクトと Redmine 取得分が共存。

### DTO とドメインモデルの分離

- RedmineProject (DTO): API レスポンス専用
- ProjectMaster (ドメイン): WorkLogger の型
- ToProjectMaster() で変換 (RedmineProjectId 紐付け)

### Phase 6 完成 🎉

Redmine 接続 → 224 件取得 → 検索 → 選択 → マージ反映。
「アプリ単体」から「外部システム連携」への飛躍。

### 次: Phase 6.5 (Activity 拡張) → Phase 7 (書き込み)

- 作業分類＝チケット (RedmineIssueId 紐付け) の構造拡張
- time_entries への書き込み (最終ゴール)
- トラッカー: タスク=4, 作業=5

### 参考リンク

- Redmine REST API: https://www.redmine.org/projects/redmine/wiki/Rest_api
- DPAPI (ProtectedData): https://learn.microsoft.com/ja-jp/dotnet/api/system.security.cryptography.protecteddata

---


### 6.5-G: チケット取得 (追記)

#### issues.json でチケット取得

```csharp
issues.json?project_id={id}&tracker_id=4&status_id=open
```

- tracker_id=4 (タスク), 5 (作業) を別々取得 → 結合
- status_id=open: 未完了のみ (is_closed=false、完了チケット除外)

#### チケット → Activity 変換

```csharp
new Activity(
    Name: $"#{i.Id} {i.Subject}",  // "#12345 顧客要件整理"
    RedmineIssueId: i.Id.ToString())
```

#### 手動分類 + チケット統合

「その他」(手動、null) + チケット Activity (IssueId あり)。
Hexia の運用「手動残しつつチケット追加」。

#### RedmineIssueId 自動紐付け

作業開始でチケット Activity 選択 → WorkEntry.RedmineIssueId に自動設定。
Phase 7 (time_entries) の issue_id として使える。

### Phase 6.5 完成 🎉

「作業分類＝チケット」完成。
チケット取得 → Activity → 作業記録に IssueId 紐付け。
Phase 7 (time_entries 書き込み) の布石完了。

---
### トレイメニューの MessageBox 競合 (WPF あるある)

ContextMenu 経由で MessageBox を出すと一瞬で消える:
- 原因: メニュー閉じる処理が MessageBox のフォーカスを奪う
- Dispatcher.BeginInvoke(ApplicationIdle) では不十分
- Task.Delay(200) で実時間待機 → 解決

「論理的アイドル」より「実時間待機」が確実なケース。
3 経路テスト (ボタン/ホットキー/トレイ) で発見。

---
## v1.2.1 (2026-07-15): スマホ取り込みのドリルダウン化

- **既存資産の移植は「差分だけ削る」が正解**: HistoryEditItemViewModel の
  ドリルダウンをほぼ丸ごと流用し、削ったのは「選び直し方式」の1行だけ。
  実証済みロジックを流用すると挙動が保証され、バグ混入リスクが激減する。
- **温存すべきものを見極める**: 表示系プロパティ (DateDisplay 等) と
  重複検出は ImportViewModel が依存していたため、全消しにせず温存した。
  「作り直す」= 全消しではなく、責務の境界を見極めることが重要。
- **ToWorkEntry() を WorkEntry? に変えた副作用**: 呼び出し側 (ImportAsync) の
  null ガードとセットで対応が必要。戻り値の nullability 変更は
  呼び出し側への波及を必ず確認する。
- **OnIsDuplicateChanged の追加**: 旧版は DuplicateMark の変更通知が抜けていた
  (気持ち悪いを放置しない)。移植のついでに潜在バグも掃除した。

---
## v1.3.0 – テスト基盤導入 (2026-07-17)

### やったこと
- xUnit v3 (3.2.2) + MTP ランナーで WorkLogger.Tests を新設 (net10.0-windows)
- 純粋ロジック4種に安全網を構築 (計60テスト、警告0):
  TicketHierarchy / ImportParser / BusinessDayCalculator / TimeEntryAggregator
- 依存ありサービス (TimeEntryAggregator) は手書き fake でテスト。Moq 等は不採用 (KISS)

### 学び
- VS2026+.NET10 で xunit.runner.visualstudio(3.1.5) は Catastrophic failure。
  MTP ランナー (global.json + UseMicrosoftTestingPlatformRunner) で回避。
- dotnet new xunit3 は既定 net8.0 を吐く → 本体 net10.0-windows を参照できず
  名前空間が丸ごと消える。TFM 合わせは必須。
- 本体がリポジトリ直下だとテストフォルダを巻き込む (CS0579)
  → DefaultItemExcludes で除外。
- テストは「バグ発見」だけでなく「現状仕様の明文化」に効く。
  start>end 未検証 / オフセット暗黙契約 / IsBackground 二重計上 / 銀行丸め
  の4つを炙り出し ADR-0018〜0021 に記録。
- xUnit1051 警告は TestContext.Current.CancellationToken を渡して解消。

---
## v1.3.0 – ログ基盤と例外処理 (2026-07-17)

### やったこと
- Serilog 4.4.0 + Sinks.File 7.0.0 導入。app-logs に日次31日ローテlog。
- App.xaml.cs に起動/終了ログ + CloseAndFlush。
- グローバル例外ハンドラ3系統 (UI=終了 / 非UI=終了 / 未観測Task=継続) を登録。
- 例外整形を純粋関数 ExceptionFormatter に切り出し、単体テスト7本追加 (計67本)。

### 学び
- WPFの未処理例外は発生文脈で捕捉箇所が3つに分かれる。1つでは漏れる。
- DispatcherUnhandledException で Handled=false のまま抜けると OnExit を通らず
  CloseAndFlush が走らずログが飛ぶ。Handled=true→Shutdown() で綺麗に終了。
- ImplicitUsings + UseWPF の暗黙 using には System.IO が含まれない場合がある。
  新規ファイルは明示 using が確実。
- 例外時の継続/終了は深刻度で分ける。UI操作起因(#1)は終了、投げっぱなしTask(#3)は継続。
- 【手動テストの罠】例外ハンドラの確認は「デバッガなし実行」で。VSのF5だと
  デバッガが例外を横取りし、ハンドラより先に止まる。exe直接 or Ctrl+F5 で確認。
- 【ビルドの罠】トレイ常駐(NotifyIcon)のため、手動起動したexeがビルド時にロック。
  MSB3027発生時は Get-Process WorkLogger | Stop-Process してから再ビルド。
- ZScaler 環境でも NuGet.org からの Serilog 取得は通った。

---
## v1.3.0 – 設定バックアップ/インポート (2026-07-17)

### やったこと
- ZIP バックアップ (manifest付) のエクスポート/インポート。スコープ選択式。
- 単体JSON (config/projects) インポートも対応。上書き前に .bak 退避。
- 判断ロジックを純粋関数 BackupPlanner に集約し単体テスト追加 (計97本)。
- MainWindow メニューに「バックアップ/インポート」追加、BackupWindow 新設。

### 開発ルール (v1.3.0 で確立)
- 新規の Service / ロジックは、判断部分を純粋関数に切り出して実装と同じ
  コミットで単体テストを付ける。I/O・UI 層はテストせず手動確認とする
  (ADR-0017 の方針を踏襲)。

### 学び
- I/O とロジックを分離すると、ロジックだけテストで守れて I/O は薄く保てる。
  BackupPlanner(テスト) / BackupService(I/O) の分離がその実践例。
- WPF の新規 Window は csproj が **/*.xaml を自動 Page 化するため明示不要だった。