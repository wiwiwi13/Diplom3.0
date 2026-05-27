using System;
using System.Linq;
using System.Windows;

namespace Diplom3._0
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string login = TxtLogin.Text.Trim();
            string password = TxtPassword.Password.Trim();

            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Пожалуйста, заполните все поля!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var db = new user146_dbEntities())
                {
                    // Ищем пользователя в базе данных по логину и паролю
                    var user = db.Diplom_Users.FirstOrDefault(u => u.Login == login && u.PasswordHash == password);

                    if (user != null)
                    {
                        // Получаем ФИО из базы данных. Если оно не заполнено, ставим дефолтное ФИО для демонстрации
                        string currentJudgeName = !string.IsNullOrWhiteSpace(user.FullName) ? user.FullName : "Белых Михаил Евгеньевич";

                        MessageBox.Show($"Авторизация успешна!\nДобро пожаловать, {currentJudgeName}.", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);

                        // =========================================================================
                        // ЛОГИРОВАНИЕ СЕССИИ В БАЗУ ДАННЫХ
                        // =========================================================================
                        try
                        {
                            SessionManager.LogSessionStart(user.ID);
                        }
                        catch { /* Защита на случай, если SessionManager временно не доступен */ }

                        // УНИВЕРСАЛЬНАЯ ПРОВЕРКА РОЛИ (Безопасная для компиляции)
                        string detectedRole = "";

                        // 1. Проверяем, есть ли текстовое поле 'Role' или 'UserRole'
                        var roleProp = user.GetType().GetProperty("Role") ?? user.GetType().GetProperty("UserRole");
                        if (roleProp != null)
                        {
                            detectedRole = roleProp.GetValue(user)?.ToString().ToLower() ?? "";
                        }
                        else
                        {
                            // 2. Если текстового предела нет, ищем числовое поле 'RoleID'
                            var roleIdProp = user.GetType().GetProperty("RoleID");
                            if (roleIdProp != null)
                            {
                                int id = Convert.ToInt32(roleIdProp.GetValue(user));
                                if (id == 1) detectedRole = "admin";
                                else if (id == 2) detectedRole = "judge";
                            }
                        }

                        // ОТКРЫВАЕМ ОКНО В ЗАВИСИМОСТИ ОТ РОЛИ
                        if (detectedRole.Contains("admin") || detectedRole.Contains("администратор"))
                        {
                            AdminWindow adminWin = new AdminWindow();
                            adminWin.Show();
                        }
                        else if (detectedRole.Contains("judge") || detectedRole.Contains("судья"))
                        {
                            // ИСПРАВЛЕНО: Передаем реальное имя зашедшего судьи (динамически из БД)
                            JudgeWindow judgeWin = new JudgeWindow(currentJudgeName);
                            judgeWin.Show();
                        }
                        else
                        {
                            // Если роль "помощник" или не удалось определить структуру — открываем окно помощника
                            AssistantWindow assistantWin = new AssistantWindow();
                            assistantWin.Show();
                        }

                        this.Close(); // Закрываем форму входа
                    }
                    else
                    {
                        MessageBox.Show("Неверный логин или пароль!", "Ошибка доступа", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при подключении к SQL Server:\n{ex.Message}", "Критическая ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TxtLogin_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            // Метод оставлен пустым, чтобы не ломать привязку в XAML
        }
    }
}