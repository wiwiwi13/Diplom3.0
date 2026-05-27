using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Xceed.Document.NET;
using Xceed.Words.NET;

namespace Diplom3._0
{
    public partial class AssistantWindow : Window
    {
        private static readonly string connString = @"Server=stud-mssql.sttec.yar.ru,38325;Database=user146_db;User ID=user146_db;Password=user146;TrustServerCertificate=True;";
        private List<JudgeWindow.CourtCaseModel> _allCases = new List<JudgeWindow.CourtCaseModel>();
        private const int AssistantUserID = 2; // ID роли ассистента для логов

        public AssistantWindow()
        {
            InitializeComponent();
            RefreshAssistantCases();
        }

        // КНОПКА ВЫХОДА НА ОКНО АВТОРbackgroundЗАЦИИ
        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Вы уверены, что хотите завершить сессию работы Помощника Судьи?", "Завершение работы", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                WriteLog("ASSISTANT_LOGOUT", "System", "Помощник судьи завершил работу в АРМ.");

                MainWindow loginWindow = new MainWindow();
                loginWindow.Show();

                this.Close();
            }
        }

        // ОБНОВЛЕНИЕ ТАБЛИЦЫ ИЗ БД
        private void RefreshAssistantCases()
        {
            try
            {
                _allCases = ContextAI.LoadAllCases("");
                GridAssistantCases.ItemsSource = null;
                GridAssistantCases.ItemsSource = _allCases;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка обновления данных реестра: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ВЫБОР СТРОКИ И ЗАПОЛНЕНИЕ КАРТОЧКИ СПРАВА
        private void GridAssistantCases_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = GridAssistantCases.SelectedItem as JudgeWindow.CourtCaseModel;
            if (selected == null) return;

            TxtAssistantCaseNum.Text = selected.CaseNumber;
            TxtAssistantFabula.Text = selected.Title;
            TxtAssistantResolution.Text = selected.FinalResolution;

            try
            {
                HashSet<string> tokens = ContextAI.Tokenize(selected.Title);
                TxtAssistantTokens.Text = tokens.Count > 0 ? string.Join(", ", tokens) : "Токены не определены.";
            }
            catch
            {
                TxtAssistantTokens.Text = "Анализ токенов недоступен.";
            }
        }

        private void BtnResetFilter_Click(object sender, RoutedEventArgs e)
        {
            RefreshAssistantCases();
        }

        // ЭКСПОРТ В WORD (БЕЗ ОШИБКИ CreatedBy)
        private void BtnExportToWord_Click(object sender, RoutedEventArgs e)
        {
            var selected = GridAssistantCases.SelectedItem as JudgeWindow.CourtCaseModel;
            if (selected == null)
            {
                MessageBox.Show("Пожалуйста, выберите судебное дело из реестра для выгрузки официального бланка!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "Документ Word (*.docx)|*.docx",
                FileName = $"Официальный_Бланк_Дело_{selected.CaseNumber.Replace("/", "-")}"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    using (DocX document = DocX.Create(sfd.FileName))
                    {
                        string fontName = "Times New Roman";

                        var p1 = document.InsertParagraph("ГОСУДАРСТВЕННАЯ АВТОМАТИЗИРОВАННАЯ СИСТЕМА РФ «ПРАВОСУДИЕ»\nАРМ ПОМОЩНИКА СУДЬИ — ВЫГРУЗКА ИЗ СВОДНОГО РЕЕСТРА\n");
                        p1.Font(fontName).FontSize(12).Bold().Alignment = Alignment.center;

                        var p2 = document.InsertParagraph($"Производство № {selected.CaseNumber}\nДата внесения: {selected.DateReceived}\n\nОбстоятельства дела / Фабула:\n{selected.Title}\n");
                        p2.Font(fontName).FontSize(12);

                        string docText = selected.FinalResolution;
                        if (string.IsNullOrEmpty(docText) && !string.IsNullOrEmpty(selected.TemplateText))
                        {
                            docText = selected.TemplateText
                                .Replace("{CaseNumber}", selected.CaseNumber)
                                .Replace("{Fabula}", selected.Title);
                        }

                        var p3 = document.InsertParagraph($"Проект постановления (Резолютивная часть):\n{(string.IsNullOrEmpty(docText) ? "Проект решения отсутствует или пуст." : docText)}");
                        p3.Font(fontName).FontSize(12);

                        document.Save();
                    }

                    WriteLog("ASSISTANT_EXPORT_WORD", "Diplom_Cases", $"Помощник выгрузил в Word материалы дела № {selected.CaseNumber}.");
                    MessageBox.Show("Официальный бланк судебного дела успешно сгенерирован и сохранен!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка сохранения документа Word: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // СИСТЕМНОЕ ЛОГИРОВАНИЕ
        private void WriteLog(string action, string targetTable, string details)
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(connString))
                {
                    conn.Open();
                    string query = "INSERT INTO dbo.Diplom_AuditLogs (UserID, Action, TargetTable, Details) VALUES (@uid, @act, @tbl, @det)";
                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@uid", AssistantUserID);
                        cmd.Parameters.AddWithValue("@act", action);
                        cmd.Parameters.AddWithValue("@tbl", targetTable);
                        cmd.Parameters.AddWithValue("@det", details);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch { }
        }
    }
}