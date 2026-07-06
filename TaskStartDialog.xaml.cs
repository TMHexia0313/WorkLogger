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
            MessageBox.Show(
                "作業内容を入力してください。",
                "入力エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            descriptionTextBox.Focus();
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

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}