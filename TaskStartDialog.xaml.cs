using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using WorkLogger.Models;

namespace WorkLogger;

/// <summary>
/// 作業開始時の入力ダイアログ。
/// </summary>
public partial class TaskStartDialog : Window
{
    private readonly IReadOnlyList<ProjectMaster> _projects;

    /// <summary>選択されたプロジェクトのID。</summary>
    public string SelectedProjectId { get; private set; } = "";

    /// <summary>選択された作業分類。</summary>
    public string SelectedActivityCategory { get; private set; } = "";

    /// <summary>入力された作業内容。</summary>
    public string InputDescription { get; private set; } = "";

    /// <summary>入力された Redmine チケット番号 (任意)。空文字なら null 扱い。</summary>
    public string? InputRedmineIssueId { get; private set; }

    /// <summary>入力されたメモ (任意)。空文字なら null 扱い。</summary>
    public string? InputNotes { get; private set; }


    public TaskStartDialog(IReadOnlyList<ProjectMaster> projects)
    {
        InitializeComponent();
        _projects = projects;

        // プロジェクトリストを ComboBox に流し込む
        projectComboBox.ItemsSource = _projects;

        // 最初のプロジェクトを初期選択 (SelectionChanged が発火して作業分類も設定される)
        if (_projects.Count > 0)
        {
            projectComboBox.SelectedIndex = 0;
        }
        Loaded += (s, e) => descriptionTextBox.Focus();
    }

    /// <summary>
    /// プロジェクト選択変更時: 対応する作業分類を作業分類 ComboBox に流し込む。
    /// </summary>
    private void ProjectComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (projectComboBox.SelectedItem is ProjectMaster selectedProject)
        {
            activityComboBox.ItemsSource = selectedProject.Activities;
            if (selectedProject.Activities.Count > 0)
            {
                activityComboBox.SelectedIndex = 0;
            }
        }
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        // ─── バリデーション ───

        // プロジェクト未選択チェック (通常起きないが念のため)
        if (projectComboBox.SelectedItem is not ProjectMaster selectedProject)
        {
            MessageBox.Show(
                "プロジェクトを選択してください。",
                "入力エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            projectComboBox.Focus();
            return;
        }

        // 作業分類未選択チェック
        if (activityComboBox.SelectedItem is not string selectedActivity)
        {
            MessageBox.Show(
                "作業分類を選択してください。",
                "入力エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            activityComboBox.Focus();
            return;
        }

        // 作業内容必須チェック
        if (string.IsNullOrWhiteSpace(descriptionTextBox.Text))
        {
            ShowValidationError(descriptionTextBox, descriptionErrorText);
            return;

        }

        // ─── 入力値を公開プロパティに保存 ───

        SelectedProjectId = selectedProject.Id;
        SelectedActivityCategory = selectedActivity;
        InputDescription = descriptionTextBox.Text.Trim();

        // 任意項目: 空文字は null に正規化
        InputRedmineIssueId = string.IsNullOrWhiteSpace(redmineIssueIdTextBox.Text)
            ? null
            : redmineIssueIdTextBox.Text.Trim();

        InputNotes = string.IsNullOrWhiteSpace(notesTextBox.Text)
            ? null
            : notesTextBox.Text.Trim();

        // ─── ダイアログを閉じる ───
        DialogResult = true;
    }

    /// <summary>
    /// バリデーションエラーの視覚的フィードバックを表示する (Phase 2.1)。
    /// </summary>
    /// <param name="textBox">エラーが発生した TextBox。</param>
    /// <param name="errorText">エラーメッセージを表示する TextBlock。</param>
    private void ShowValidationError(System.Windows.Controls.TextBox textBox, System.Windows.Controls.TextBlock errorText)
    {
        // TextBox に赤枠を追加
        textBox.BorderBrush = System.Windows.Media.Brushes.Red;
        textBox.BorderThickness = new System.Windows.Thickness(2);

        // エラーメッセージ表示
        errorText.Visibility = System.Windows.Visibility.Visible;

        // フォーカスを戻す
        textBox.Focus();
    }

    /// <summary>
    /// バリデーションエラーの視覚的フィードバックを解除する。
    /// </summary>
    private void ClearValidationError(System.Windows.Controls.TextBox textBox, System.Windows.Controls.TextBlock errorText)
    {
        // TextBox の枠をデフォルトに戻す (null にすると WPF のデフォルトスタイル)
        textBox.ClearValue(System.Windows.Controls.TextBox.BorderBrushProperty);
        textBox.ClearValue(System.Windows.Controls.TextBox.BorderThicknessProperty);

        // エラーメッセージ非表示
        errorText.Visibility = System.Windows.Visibility.Collapsed;
    }

    /// <summary>
    /// 作業内容 TextBox のテキスト変更時: エラー表示を即座に解除。
    /// </summary>
    private void DescriptionTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(descriptionTextBox.Text))
        {
            ClearValidationError(descriptionTextBox, descriptionErrorText);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}