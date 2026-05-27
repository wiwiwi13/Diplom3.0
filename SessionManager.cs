using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace Diplom3._0
{
    public static class SessionManager
    {
        // ТЕПЕРЬ ТИП GUID: Исправляет ошибку сравнения и присвоения
        public static Guid CurrentSessionID { get; set; }
        public static int CurrentUserID { get; set; }

        /// <summary>
        /// Фиксация ВХОДА пользователя в базу данных
        /// </summary>
        public static void LogSessionStart(int userId)
        {
            try
            {
                CurrentSessionID = Guid.NewGuid(); // Убрали .ToString(), теперь это чистый Guid
                CurrentUserID = userId;

                using (var db = new user146_dbEntities())
                {
                    var newSession = new Diplom_UserSessions
                    {
                        ID = CurrentSessionID, // Теперь типы Guid = Guid идеально совпадают
                        UserID = CurrentUserID,
                        LoginTime = DateTime.Now,
                        LastActivity = DateTime.Now,
                        IPAddress = GetLocalIPAddress(),
                        UserAgent = "JudicialClientApp_WPF"
                    };

                    db.Diplom_UserSessions.Add(newSession);
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Ошибка сохранения начала сессии в БД:\n{ex.Message}",
                                                "Логирование сессий", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            }
        }

        /// <summary>
        /// Фиксация ВЫХОДА пользователя (обновление времени LastActivity)
        /// </summary>
        public static void LogSessionEnd()
        {
            // Проверяем на пустой Guid вместо проверки на null/empty строку
            if (CurrentSessionID == Guid.Empty) return;

            try
            {
                using (var db = new user146_dbEntities())
                {
                    // Теперь оператор "==" между Guid и Guid сработает идеально!
                    var session = db.Diplom_UserSessions.FirstOrDefault(s => s.ID == CurrentSessionID);
                    if (session != null)
                    {
                        session.LastActivity = DateTime.Now;
                        db.SaveChanges();
                    }
                }
            }
            catch { /* Плавное закрытие */ }
        }

        /// <summary>
        /// Вспомогательный метод для получения IP-адреса компьютера
        /// </summary>
        private static string GetLocalIPAddress()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork)
                    {
                        return ip.ToString();
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }
    }
}