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
    public partial class AdminWindow : Window
    {
        private static readonly string connString = @"Server=stud-mssql.sttec.yar.ru,38325;Database=user146_db;User ID=user146_db;Password=user146;TrustServerCertificate=True;";
        private List<JudgeWindow.CourtCaseModel> _allCases = new List<JudgeWindow.CourtCaseModel>();
        private string _currentTemplateText = "";
        private const int AdminUserID = 1;

        public AdminWindow()
        {
            InitializeComponent();
            RefreshAdminCases();
            RefreshSystemLogs();
        }

        // КНОПКА ВЫХОДА НА ОКНО АВТОРbackgroundЗАЦИИ
        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Вы уверены, что хотите завершить сессию администратора и выйти из системы?", "Завершение работы", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                // Логируем безопасный выход
                WriteLog("LOGOUT_ADMIN", "System", "Администратор успешно завершил сессию работы в системе.");

                // Создаем и открываем окно входа (замени MainWindow на имя своего окна авторизации, если надо)
                MainWindow loginWindow = new MainWindow();
                loginWindow.Show();

                // Закрываем текущее административное окно
                this.Close();
            }
        }

        // ==========================================
        // БЛОК 1: УПРАВЛЕНИЕ СУДЕБНЫМИ ДЕЛАМИ
        // ==========================================

        private void RefreshAdminCases()
        {
            try
            {
                _allCases = ContextAI.LoadAllCases("");
                GridAdminCases.ItemsSource = null;
                GridAdminCases.ItemsSource = _allCases;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки реестра дел: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void GridAdminCases_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = GridAdminCases.SelectedItem as JudgeWindow.CourtCaseModel;
            if (selected == null) return;

            TxtAdminCaseNum.Text = selected.CaseNumber;
            TxtAdminFabula.Text = selected.Title;
            TxtAdminResolution.Text = selected.FinalResolution;
            _currentTemplateText = selected.TemplateText;

            HashSet<string> tokens = ContextAI.Tokenize(selected.Title);
            TxtAdminTokens.Text = tokens.Count > 0 ? string.Join(", ", tokens) : "Токены не извлечены.";
        }

        private void BtnAdminSave_Click(object sender, RoutedEventArgs e)
        {
            string num = TxtAdminCaseNum.Text.Trim();
            string fab = TxtAdminFabula.Text.Trim();
            string res = TxtAdminResolution.Text;

            if (string.IsNullOrEmpty(num) || string.IsNullOrEmpty(fab))
            {
                MessageBox.Show("Пожалуйста, укажите номер дела и фабулу!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (ContextAI.SaveOrUpdateCase(num, fab, res, _currentTemplateText, "Администратор"))
            {
                WriteLog("CASE_UPDATE_FORCE", "Diplom_Cases", $"Администратор принудительно отредактировал карточку дела № {num}.");
                MessageBox.Show("Данные успешно сохранены в БД!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                RefreshAdminCases();
                RefreshSystemLogs();
            }
        }

        private void BtnAdminDelete_Click(object sender, RoutedEventArgs e)
        {
            string num = TxtAdminCaseNum.Text.Trim();
            if (string.IsNullOrEmpty(num)) return;

            if (MessageBox.Show($"Вы уверены, что хотите безвозвратно удалить дело № {num}?", "Аудит безопасности", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                if (ContextAI.DeleteCase(num))
                {
                    WriteLog("CASE_DELETE_FORCE", "Diplom_Cases", $"Администратор полностью удалил дело № {num} из системы.");
                    MessageBox.Show("Дело успешно удалено.", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                    RefreshAdminCases();
                    RefreshSystemLogs();
                }
            }
        }

        private void BtnAdminCreateNew_Click(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = new ContextMenu();

            MenuItem itemCriminal = new MenuItem { Header = "Уголовное судопроизводство (ст. 158 УК РФ)" };
            itemCriminal.Click += (s, ea) => SetupNewCase("Уголовное судопроизводство", "ч. 1 ст. 158 УК РФ (Кража)");

            MenuItem itemCivil = new MenuItem { Header = "Гражданское судопроизводство (Взыскание долга)" };
            itemCivil.Click += (s, ea) => SetupNewCase("Гражданское судопроизводство", "Взыскание задолженности");

            MenuItem itemAdmin = new MenuItem { Header = "Административное судопроизводство (КАС РФ)" };
            itemAdmin.Click += (s, ea) => SetupNewCase("Административное судопроизводство", "Оспаривание решений органов власти");

            menu.Items.Add(itemCriminal);
            menu.Items.Add(itemCivil);
            menu.Items.Add(itemAdmin);

            Button btn = sender as Button;
            if (btn != null)
            {
                menu.PlacementTarget = btn;
                menu.IsOpen = true;
            }
        }

        private void SetupNewCase(string category, string subCategory)
        {
            string randomId = new Random().Next(100, 999).ToString();
            var templateData = ContextAI.GetTemplateForCategory(category, subCategory);
            string generatedCaseNum = $"{templateData.prefix}{randomId}/{DateTime.Now.Year}";

            TxtAdminCaseNum.Text = generatedCaseNum;
            TxtAdminFabula.Text = $"Новое судебное производство по категории: {category} ({subCategory}).";

            _currentTemplateText = templateData.templateText;
            TxtAdminResolution.Text = _currentTemplateText
                .Replace("{CaseNumber}", generatedCaseNum)
                .Replace("{Fabula}", TxtAdminFabula.Text);

            HashSet<string> tokens = ContextAI.Tokenize(TxtAdminFabula.Text);
            TxtAdminTokens.Text = tokens.Count > 0 ? string.Join(", ", tokens) : "";

            MessageBox.Show($"Официальный шаблон '{category}' успешно сгенерирован ИИ.", "ИИ-Помощник", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnAdminExportWord_Click(object sender, RoutedEventArgs e)
        {
            var selected = GridAdminCases.SelectedItem as JudgeWindow.CourtCaseModel;
            if (selected == null)
            {
                MessageBox.Show("Пожалуйста, выберите необходимое судебное дело в реестре для скачивания!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "Документ Word (*.docx)|*.docx",
                FileName = $"Решение_Дело_{selected.CaseNumber.Replace("/", "-")}"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    using (DocX document = DocX.Create(sfd.FileName))
                    {
                        string fontName = "Times New Roman";

                        var p1 = document.InsertParagraph("ГАС РФ «ПРАВОСУДИЕ»\nСУДЕБНОЕ РЕШЕНИЕ ИЗ РЕЕСТРА АДМИНИСТРАТОРА\n");
                        p1.Font(fontName).FontSize(12).Bold().Alignment = Alignment.center;

                        var p2 = document.InsertParagraph($"Дело № {selected.CaseNumber}\n\nОписание обстоятельств (Фабула):\n{selected.Title}\n");
                        p2.Font(fontName).FontSize(12);

                        string docText = selected.FinalResolution;
                        if (string.IsNullOrEmpty(docText) && !string.IsNullOrEmpty(selected.TemplateText))
                        {
                            docText = selected.TemplateText
                                .Replace("{CaseNumber}", selected.CaseNumber)
                                .Replace("{Fabula}", selected.Title);
                        }

                        var p3 = document.InsertParagraph($"Резолютивная часть:\n{(string.IsNullOrEmpty(docText) ? "Текст решения не заполнен." : docText)}");
                        p3.Font(fontName).FontSize(12);

                        document.Save();
                    }

                    WriteLog("EXPORT_WORD", "Diplom_Cases", $"Администратор скачал материалы дела № {selected.CaseNumber} в Word.");
                    RefreshSystemLogs();
                    MessageBox.Show("Судебный документ успешно выгружен и сохранен!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка сохранения документа Word: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // ==========================================
        // БЛОК 2: СИСТЕМНЫЙ АУДИТ
        // ==========================================

        private void RefreshSystemLogs()
        {
            var logs = new List<SystemLogModel>();
            try
            {
                using (SqlConnection conn = new SqlConnection(connString))
                {
                    conn.Open();
                    string query = @"
                        SELECT 
                            l.ID, 
                            ISNULL(u.Username, 'ID ' + CAST(l.UserID AS NVARCHAR(10))) AS DisplayName, 
                            l.Action, 
                            l.TargetTable, 
                            l.Details, 
                            l.ActionTime 
                        FROM dbo.Diplom_AuditLogs l
                        LEFT JOIN dbo.Diplom_Users u ON l.UserID = u.ID
                        ORDER BY l.ActionTime DESC";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            logs.Add(new SystemLogModel
                            {
                                LogID = r["ID"]?.ToString(),
                                UserName = r["DisplayName"]?.ToString(),
                                Action = r["Action"]?.ToString(),
                                TargetTable = r["TargetTable"]?.ToString() ?? "Общее",
                                Details = r["Details"]?.ToString() ?? "Нет описания",
                                ActionTime = r["ActionTime"] != DBNull.Value ? Convert.ToDateTime(r["ActionTime"]) : DateTime.Now
                            });
                        }
                    }
                }
                GridSystemLogs.ItemsSource = null;
                GridSystemLogs.ItemsSource = logs;
            }
            catch
            {
                LoadFallbackLogs();
            }
        }

        private void LoadFallbackLogs()
        {
            var logs = new List<SystemLogModel>();
            try
            {
                using (SqlConnection conn = new SqlConnection(connString))
                {
                    conn.Open();
                    string query = "SELECT ID, UserID, Action, TargetTable, Details, ActionTime FROM dbo.Diplom_AuditLogs ORDER BY ActionTime DESC";
                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            logs.Add(new SystemLogModel
                            {
                                LogID = r["ID"]?.ToString(),
                                UserName = $"Пользователь № {r["UserID"]}",
                                Action = r["Action"]?.ToString(),
                                TargetTable = r["TargetTable"]?.ToString() ?? "Общее",
                                Details = r["Details"]?.ToString() ?? "Нет описания",
                                ActionTime = r["ActionTime"] != DBNull.Value ? Convert.ToDateTime(r["ActionTime"]) : DateTime.Now
                            });
                        }
                    }
                }
                GridSystemLogs.ItemsSource = null;
                GridSystemLogs.ItemsSource = logs;
            }
            catch (Exception fatalEx)
            {
                MessageBox.Show($"Критическая ошибка чтения логов: {fatalEx.Message}", "Ошибка СУБД", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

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
                        cmd.Parameters.AddWithValue("@uid", AdminUserID);
                        cmd.Parameters.AddWithValue("@act", action);
                        cmd.Parameters.AddWithValue("@tbl", targetTable);
                        cmd.Parameters.AddWithValue("@det", details);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch { }
        }

        private void BtnRefreshLogs_Click(object sender, RoutedEventArgs e) => RefreshSystemLogs();
        private void BtnRefreshCases_Click(object sender, RoutedEventArgs e) => RefreshAdminCases();

        private void TxtAdminSearch_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtAdminSearch.Text.Contains("Введите text")) TxtAdminSearch.Text = "";
        }

        private void TxtAdminSearch_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtAdminSearch.Text.Trim()))
                TxtAdminSearch.Text = "Введите text для глобального ИИ-анализа по всей базе... ";
        }

        private void BtnAdminSearch_Click(object sender, RoutedEventArgs e)
        {
            string q = TxtAdminSearch.Text.Trim();
            if (string.IsNullOrEmpty(q) || q.Contains("Введите text")) return;
            GridAdminCases.ItemsSource = ContextAI.Search(_allCases, q);
        }

        public class SystemLogModel
        {
            public string LogID { get; set; }
            public string UserName { get; set; }
            public string Action { get; set; }
            public string TargetTable { get; set; }
            public string Details { get; set; }
            public DateTime ActionTime { get; set; }
        }
    }
}