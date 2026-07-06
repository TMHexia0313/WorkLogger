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