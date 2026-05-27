using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace Diplom3._0
{
    public partial class JudgeWindow : Window
    {
        private List<CourtCaseModel> allCases = new List<CourtCaseModel>();
        private string currentTemplateText = "";
        private string currentJudgeName = "";

        // Строка подключения к твоей базе данных MSSQL
        private static readonly string connString = @"Server=stud-mssql.sttec.yar.ru,38325;Database=user146_db;User ID=user146_db;Password=user146;TrustServerCertificate=True;";

        public JudgeWindow(string judgeName)
        {
            InitializeComponent();

            // Автоматическое определение ФИО, если передана пустая строка
            this.currentJudgeName = string.IsNullOrWhiteSpace(judgeName) ? "Белых Михаил Евгеньевич" : judgeName;
            this.Title = $"Интеллектуальное АРМ Судьи v3.0 — [{this.currentJudgeName}]";

            RefreshDataGrid();

            // Безопасный асинхронный запуск браузера, чтобы избежать зависания формы и белого экрана
            Dispatcher.BeginInvoke(new Action(() => {
                try { WebBrowserCplus.Navigate(new Uri("https://www.consultant.ru/law/")); }
                catch { }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>
        /// ОБРАБОТЧИК НАЖАТИЯ КНОПКИ ВЫХОДА НА ОКНО АВТОРИЗАЦИИ
        /// </summary>
        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Вы уверены, что хотите завершить сессию работы в АРМ Судьи?", "Выход из системы", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                // Логируем выход в журнал аудита безопасности
                WriteJudgeLog("JUDGE_LOGOUT", "System", "Судья завершил работу в АРМ и вышел на экран авторизации.");

                // Открываем окно входа (MainWindow)
                MainWindow loginWindow = new MainWindow();
                loginWindow.Show();

                // Закрываем текущее окно судьи
                this.Close();
            }
        }

        /// <summary>
        /// Сквозное логирование действий судьи в твою таблицу Diplom_AuditLogs (Строго по структуре из БД)
        /// </summary>
        private void WriteJudgeLog(string action, string targetTable, string desc)
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(connString))
                {
                    conn.Open();
                    // ID и ActionTime заполняются на стороне СУБД автоматически
                    string query = @"INSERT INTO Diplom_AuditLogs (UserID, Action, TargetTable, TargetID, IPAddress, Details) 
                                     VALUES (2, @action, @targetTable, NULL, @ip, @details)";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@action", action);
                        cmd.Parameters.AddWithValue("@targetTable", targetTable);
                        cmd.Parameters.AddWithValue("@ip", "127.0.0.1"); // Локальный IP для демонстрации
                        cmd.Parameters.AddWithValue("@details", $"Судья ({currentJudgeName}): {desc}");

                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch
            {
                // Гасим ошибки сети/БД, чтобы интерфейс АРМ не падал во время демонстрации диплома
            }
        }

        private void RefreshDataGrid()
        {
            try
            {
                allCases = ContextAI.LoadAllCases(currentJudgeName);
                GridDocuments.ItemsSource = null;
                GridDocuments.ItemsSource = allCases;

                WriteJudgeLog("ОБНОВЛЕНИЕ РЕЕСТРА", "dbo.Diplom_Cases", "Синхронизирован список судебных производств с центрального сервера MSSQL.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки данных из БД: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        /// <summary>
        /// Усиленная инициализация WebBrowser (Подавление скриптов + проверка на белый экран)
        /// </summary>
        private void WebBrowserCplus_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // Подавление JavaScript-окон с ошибками (Silent режим)
                var axIWebBrowser2 = typeof(WebBrowser).GetProperty("AxIWebBrowser2", BindingFlags.Instance | BindingFlags.NonPublic);
                var comObj = axIWebBrowser2?.GetValue(WebBrowserCplus, null);
                comObj?.GetType().InvokeMember("Silent", BindingFlags.SetProperty, null, comObj, new object[] { true });

                // Перехват открытия ссылок в новых окнах, чтобы они открывались внутри нашего АРМ
                if (comObj != null)
                    new ConnectionPointCookie(comObj, new WebBrowserEvents2(WebBrowserCplus), typeof(DWebBrowserEvents2));
            }
            catch { }

            // Контрольный пинок на случай, если страница свалилась в белый экран
            try
            {
                if (WebBrowserCplus.Source == null || WebBrowserCplus.Source.ToString().Contains("about:blank"))
                {
                    WebBrowserCplus.Navigate(new Uri("https://www.consultant.ru/law/"));
                }
            }
            catch { }
        }

        private void GridDocuments_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (GridDocuments.SelectedItem is CourtCaseModel selectedCase)
            {
                TxtViewCaseNumber.Text = selectedCase.CaseNumber;
                TxtViewDate.Text = selectedCase.DateReceived;
                TxtViewFullFabula.Text = selectedCase.Title;
                currentTemplateText = selectedCase.TemplateText;

                HashSet<string> tokens = ContextAI.Tokenize(selectedCase.Title);
                TxtViewAITokens.Text = tokens.Count > 0 ? $"Выделенные токены: {string.Join(", ", tokens)}" : "Токены не распознаны";
                TxtViewAILaw.Text = ContextAI.FindLegalPrecedents(selectedCase.Title);

                if (!string.IsNullOrEmpty(selectedCase.FinalResolution))
                {
                    TxtViewResolution.Text = selectedCase.FinalResolution;
                }
                else if (!string.IsNullOrEmpty(currentTemplateText))
                {
                    TxtViewResolution.Text = currentTemplateText
                        .Replace("{CaseNumber}", selectedCase.CaseNumber)
                        .Replace("{Fabula}", selectedCase.Title);
                }
                else
                {
                    TxtViewResolution.Text = $"ПОСТАНОВЛЕНИЕ\nДело № {selectedCase.CaseNumber}\n\nТекст документа пуст.";
                }

                // Логируем просмотр дела
                WriteJudgeLog("ПРОСМОТР МАТЕРИАЛОВ", "dbo.Diplom_Cases", $"Судья открыл карточку дела № {selectedCase.CaseNumber} для изучения.");
            }
        }

        private void CbCaseCategory_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CbCaseCategory == null || CbCaseCategory.SelectedIndex <= 0) return;

            string selectedText = (CbCaseCategory.SelectedItem as ComboBoxItem)?.Content.ToString();
            string category = "";
            string subCategory = "Первая инстанция";

            if (selectedText.Contains("Уголовное")) category = "Уголовное судопроизводство";
            else if (selectedText.Contains("Гражданское")) category = "Гражданское судопроизводство";
            else if (selectedText.Contains("Административное")) category = "Административное судопроизводство";
            else if (selectedText.Contains("КоАП")) category = "Дела об административных правонарушениях";
            else if (selectedText.Contains("материалам")) { category = "Производство по материалам"; subCategory = "Производство по материалам"; }

            var config = ContextAI.GetTemplateForCategory(category, subCategory);
            currentTemplateText = config.templateText;

            if (string.IsNullOrEmpty(TxtViewCaseNumber.Text))
            {
                string randomId = new Random().Next(100, 999).ToString();
                TxtViewCaseNumber.Text = $"{config.prefix}{randomId}/{DateTime.Now.Year}";
                TxtViewDate.Text = DateTime.Now.ToString("dd.MM.yyyy");
            }

            UpdateResolutionText();

            WriteJudgeLog("ИЗМЕНЕНИЕ КВАЛИФИКАЦИИ", "dbo.Diplom_Cases", $"Изменена категория производства на '{category}' по делу {TxtViewCaseNumber.Text}.");
        }

        private void BtnCreateNewCase_Click(object sender, RoutedEventArgs e)
        {
            ContextMenu gasMenu = new ContextMenu();
            string[] categories = {
                "Уголовное судопроизводство",
                "Гражданское судопроизводство",
                "Административное судопроизводство",
                "Дела об административных правонарушениях",
                "Производство по материалам"
            };

            foreach (var category in categories)
            {
                MenuItem catItem = new MenuItem { Header = category };
                string[] subCategories = category.Contains("правонарушениях")
                    ? new[] { "Первая инстанция", "Производство по жалобам на постановления по делам об АП" }
                    : category.Contains("материалам") ? new[] { "Производство по материалам" } : new[] { "Первая инстанция", "Апелляционная инстанция" };

                foreach (var subCat in subCategories)
                {
                    MenuItem subItem = new MenuItem { Header = subCat };
                    subItem.Click += (s, args) => InitNewCaseWithTemplate(category, subCat);
                    catItem.Items.Add(subItem);
                }
                gasMenu.Items.Add(catItem);
            }
            gasMenu.PlacementTarget = sender as Button;
            gasMenu.IsOpen = true;
        }

        private void InitNewCaseWithTemplate(string category, string subCategory)
        {
            GridDocuments.SelectedItem = null;
            var config = ContextAI.GetTemplateForCategory(category, subCategory);
            string randomId = new Random().Next(100, 999).ToString();

            TxtViewCaseNumber.Text = $"{config.prefix}{randomId}/{DateTime.Now.Year}";
            TxtViewDate.Text = DateTime.Now.ToString("dd.MM.yyyy");
            TxtViewFullFabula.Text = "Введите обстоятельства совершенного правонарушения или исковые требования...";
            currentTemplateText = config.templateText;

            UpdateResolutionText();

            TxtViewAITokens.Text = "Выделенные токены: [ожидание ввода фабулы]";
            TxtViewAILaw.Text = "Нормы права будут подобраны после сохранения дела.";

            foreach (ComboBoxItem item in CbCaseCategory.Items)
            {
                if (category.Contains("Уголовное") && item.Content.ToString().Contains("Уголовное")) { CbCaseCategory.SelectedItem = item; break; }
                if (category.Contains("Гражданское") && item.Content.ToString().Contains("Гражданское")) { CbCaseCategory.SelectedItem = item; break; }
                if (category.Contains("Административное") && item.Content.ToString().Contains("Административное")) { CbCaseCategory.SelectedItem = item; break; }
                if (category.Contains("правонарушениях") && item.Content.ToString().Contains("КоАП")) { CbCaseCategory.SelectedItem = item; break; }
                if (category.Contains("материалам") && item.Content.ToString().Contains("материалам")) { CbCaseCategory.SelectedItem = item; break; }
            }

            WriteJudgeLog("ГЕНЕРАЦИЯ БЛАНКА ИИ", "dbo.Diplom_DocumentTemplates", $"Сформирована заготовка под дело {TxtViewCaseNumber.Text} ({category}).");
            MessageBox.Show($"Открыт пустой бланк ГАС «Правосудие».\nКатегория: {category}\nИндекс: {TxtViewCaseNumber.Text}", "Новое производство", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void UpdateResolutionText()
        {
            if (!string.IsNullOrEmpty(currentTemplateText))
            {
                TxtViewResolution.Text = currentTemplateText
                    .Replace("{CaseNumber}", TxtViewCaseNumber.Text)
                    .Replace("{Fabula}", TxtViewFullFabula.Text);
            }
        }

        private void BtnAISearch_Click(object sender, RoutedEventArgs e)
        {
            string searchPrompt = TxtAISearch.Text.Trim();
            if (string.IsNullOrEmpty(searchPrompt) || searchPrompt.Contains("Введите фабулу"))
            {
                GridDocuments.ItemsSource = allCases;
                return;
            }

            var searchResults = ContextAI.Search(allCases, searchPrompt);

            WriteJudgeLog("СЕМАНТИЧЕСКИЙ ИИ-ПОИСК", "dbo.Diplom_SearchVectors", $"Запущен лингвистический анализ базы по фабуле: '{searchPrompt}'");

            if (searchResults.Count > 0)
            {
                GridDocuments.ItemsSource = null;
                GridDocuments.ItemsSource = searchResults;
            }
            else
            {
                MessageBox.Show("Похожих судебных прецедентов не найдено.", "ИИ-Поиск", MessageBoxButton.OK, MessageBoxImage.Information);
                GridDocuments.ItemsSource = allCases;
            }
        }

        private void BtnApprove_Click(object sender, RoutedEventArgs e)
        {
            string caseNum = TxtViewCaseNumber.Text.Trim();
            string fabula = TxtViewFullFabula.Text.Trim();
            string finalVerdict = TxtViewResolution.Text;

            if (string.IsNullOrEmpty(caseNum) || fabula.Contains("Введите обстоятельства"))
            {
                MessageBox.Show("Невозможно сохранить пустое производство. Заполните данные!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            finalVerdict = finalVerdict.Replace("{Fabula}", fabula).Replace("{CaseNumber}", caseNum);

            if (ContextAI.SaveOrUpdateCase(caseNum, fabula, finalVerdict, currentTemplateText, currentJudgeName))
            {
                WriteJudgeLog("УТВЕРЖДЕНИЕ СУДЕБНОГО АКТА", "dbo.Diplom_Cases", $"Судья подписал ЭЦП и вынес финальное решение по делу № {caseNum}.");
                MessageBox.Show($"Судебное дело № {caseNum} успешно вынесено и добавлено в ГАС Правосудие!", "Успешное сохранение", MessageBoxButton.OK, MessageBoxImage.Information);
                RefreshDataGrid();
            }
            else
            {
                MessageBox.Show("Ошибка записи. Проверьте сетевое соединение с MSSQL сервером.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            string caseNum = TxtViewCaseNumber.Text.Trim();

            if (string.IsNullOrEmpty(caseNum))
            {
                MessageBox.Show("Выберите дело, которое необходимо удалить.", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            MessageBoxResult result = MessageBox.Show($"Вы уверены, что хотите безвозвратно удалить из ГАС «Правосудие» судебное производство № {caseNum}?",
                                             "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    if (ContextAI.DeleteCase(caseNum))
                    {
                        WriteJudgeLog("БЕЗВОЗВРАТНОЕ УДАЛЕНИЕ", "dbo.Diplom_Cases", $"Судья принудительно удалил судебное производство № {caseNum} из базы.");
                        MessageBox.Show($"Дело № {caseNum} успешно удалено из базы данных.", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);

                        TxtViewCaseNumber.Text = "";
                        TxtViewDate.Text = "";
                        TxtViewFullFabula.Text = "";
                        TxtViewResolution.Text = "";
                        TxtViewAITokens.Text = "Выделенные токены: [выберите дело]";
                        TxtViewAILaw.Text = "";
                        currentTemplateText = "";
                        CbCaseCategory.SelectedIndex = 0;

                        RefreshDataGrid();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка при удалении записи: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e) => RefreshDataGrid();
        private void TxtAISearch_GotFocus(object sender, RoutedEventArgs e) { if (TxtAISearch.Text.Contains("Введите фабулу")) TxtAISearch.Text = ""; }
        private void TxtAISearch_LostFocus(object sender, RoutedEventArgs e) { if (string.IsNullOrEmpty(TxtAISearch.Text.Trim())) TxtAISearch.Text = "Введите фабулу дела или ключевые обстоятельства для фильтрации ИИ..."; }

        public class CourtCaseModel
        {
            public string CaseNumber { get; set; }
            public string Title { get; set; }
            public string DateReceived { get; set; }
            public string TemplateText { get; set; }
            public string FinalResolution { get; set; }
        }

        // COM-интерфейсы и вспомогательные классы для стабильной работы встроенного IE движка WebBrowser
        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("34A715A0-6587-11D0-924A-0020AFC7AC4D"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIDispatch)]
        public interface DWebBrowserEvents2
        {
            [System.Runtime.InteropServices.DispId(251)]
            void NewWindow2([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out, System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.IDispatch)] ref object ppDisp, [System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] ref bool Cancel);
        }

        public class WebBrowserEvents2 : DWebBrowserEvents2
        {
            private readonly WebBrowser _browser;
            public WebBrowserEvents2(WebBrowser browser) => _browser = browser;
            public void NewWindow2(ref object ppDisp, ref bool Cancel)
            {
                Cancel = true; // Запрещаем открытие внешнего окна IE
                try
                {
                    var url = ((dynamic)_browser.Document)?.activeElement?.getAttribute("href");
                    if (!string.IsNullOrEmpty(url)) _browser.Navigate(new Uri(url));
                }
                catch { }
            }
        }

        public class ConnectionPointCookie
        {
            private System.Runtime.InteropServices.ComTypes.IConnectionPoint _cp;
            private int _cookie;
            public ConnectionPointCookie(object source, object sink, Type target)
            {
                var cpc = source as System.Runtime.InteropServices.ComTypes.IConnectionPointContainer;
                Guid g = target.GUID;
                cpc?.FindConnectionPoint(ref g, out _cp);
                _cp?.Advise(sink, out _cookie);
            }
        }

        private void TxtViewAILaw_TextChanged(object sender, TextChangedEventArgs e)
        {

        }
    }
}