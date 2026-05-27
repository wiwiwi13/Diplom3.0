using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;

namespace Diplom3._0
{
    public static class ContextAI
    {
        private static readonly string connString = @"Server=stud-mssql.sttec.yar.ru,38325;Database=user146_db;User ID=user146_db;Password=user146;TrustServerCertificate=True;";

        public static HashSet<string> Tokenize(string text)
        {
            if (string.IsNullOrEmpty(text)) return new HashSet<string>();

            string cleanText = text.ToLower()
                .Replace(".", " ")
                .Replace(",", " ")
                .Replace("ст.", " ")
                .Replace("ч.", " ")
                .Replace("ук", " ")
                .Replace("рф", " ");

            char[] separators = { ' ', '\n', '\r', '\t', ';', ':', '-', '(', ')', '"', '\'' };
            string[] rawWords = cleanText.Split(separators, StringSplitOptions.RemoveEmptyEntries);
            string[] stopWords = { "и", "в", "во", "на", "под", "что", "чтобы", "как", "был", "была", "года", "гр", "гражданин", "лицо", "лицом", "обвинение", "иск", "дело" };

            var cleanWords = new HashSet<string>();
            foreach (var word in rawWords)
            {
                if (!stopWords.Contains(word) && word.Length > 2)
                {
                    cleanWords.Add(NormalizeWord(word));
                }
            }
            return cleanWords;
        }

        private static string NormalizeWord(string word)
        {
            if (word.Length <= 4) return word;
            string[] suffixes = { "ами", "ями", "лого", "ому", "ему", "ах", "ях", "ов", "ев", "ей", "ия", "ии", "ию", "ом", "ем", "ой", "ей", "а", "о", "у", "ы", "и", "е" };
            foreach (var suffix in suffixes)
            {
                if (word.EndsWith(suffix) && (word.Length - suffix.Length) > 3)
                    return word.Substring(0, word.Length - suffix.Length);
            }
            return word.Substring(0, 4);
        }

        // Загрузка всех дел (совместимо с текущей структурой твоей БД)
        public static List<JudgeWindow.CourtCaseModel> LoadAllCases(string judgeName)
        {
            var cases = new List<JudgeWindow.CourtCaseModel>();
            using (SqlConnection conn = new SqlConnection(connString))
            {
                conn.Open();
                // Используем только те столбцы, которые точно есть в твоей таблице
                string query = "SELECT CaseNumber, Title, TemplateText, FinalResolution FROM Diplom_Cases ORDER BY CaseNumber DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            cases.Add(new JudgeWindow.CourtCaseModel
                            {
                                CaseNumber = reader["CaseNumber"]?.ToString() ?? "Н/Д",
                                Title = reader["Title"]?.ToString() ?? "",
                                DateReceived = "26.05.2026",
                                TemplateText = reader["TemplateText"]?.ToString() ?? "",
                                FinalResolution = reader["FinalResolution"]?.ToString() ?? ""
                            });
                        }
                    }
                }
            }
            return cases;
        }

        // Сохранение и обновление документов
        public static bool SaveOrUpdateCase(string caseNum, string title, string resolution, string template, string judgeName)
        {
            using (SqlConnection conn = new SqlConnection(connString))
            {
                conn.Open();

                string checkQuery = "SELECT COUNT(*) FROM Diplom_Cases WHERE CaseNumber = @caseNum";
                bool exists = false;
                using (SqlCommand checkCmd = new SqlCommand(checkQuery, conn))
                {
                    checkCmd.Parameters.AddWithValue("@caseNum", caseNum);
                    exists = (int)checkCmd.ExecuteScalar() > 0;
                }

                string query = exists
                    ? "UPDATE Diplom_Cases SET Title = @title, FinalResolution = @resolution, TemplateText = @template WHERE CaseNumber = @caseNum"
                    : "INSERT INTO Diplom_Cases (CaseNumber, Title, TemplateText, FinalResolution) VALUES (@caseNum, @title, @template, @resolution)";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@caseNum", caseNum);
                    cmd.Parameters.AddWithValue("@title", title);
                    cmd.Parameters.AddWithValue("@template", template ?? "");
                    cmd.Parameters.AddWithValue("@resolution", resolution ?? "");
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static bool DeleteCase(string caseNum)
        {
            using (SqlConnection conn = new SqlConnection(connString))
            {
                conn.Open();
                string query = "DELETE FROM Diplom_Cases WHERE CaseNumber = @caseNum";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@caseNum", caseNum);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static (string prefix, string templateText) GetTemplateForCategory(string category, string subCategory)
        {
            string prefix = "0-";
            StringBuilder sb = new StringBuilder();

            switch (category)
            {
                case "Уголовное судопроизводство":
                    prefix = "1-";
                    sb.AppendLine("ПРИГОВОР");
                    sb.AppendLine("ИМЕНЕМ РОССИЙСКОЙ ФЕДЕРАЦИИ");
                    sb.AppendLine("\nДело № {CaseNumber}");
                    sb.AppendLine($"Рассмотрев в открытом судебном заседании материалы уголовного дела ({subCategory})");
                    sb.AppendLine("\nОбстоятельства дела / Фабула:\n{Fabula}");
                    sb.AppendLine("\nСуд УСТАНОВИЛ:");
                    sb.AppendLine("Вина подсудимого полностью подтверждается собранными по делу доказательствами.");
                    sb.AppendLine("\nРуководствуясь ст. 302-309 УПК РФ, суд ПРИГОВОРИЛ:");
                    sb.AppendLine("Признать виновным в совершении преступления...");
                    break;

                case "Гражданское судопроизводство":
                    prefix = "2-";
                    sb.AppendLine("РЕШЕНИЕ");
                    sb.AppendLine("ИМЕНЕМ РОССИЙСКОЙ ФЕДЕРАЦИИ");
                    sb.AppendLine("\nДело № {CaseNumber}");
                    sb.AppendLine($"Суд в составе председательствующего судьи, рассмотрев гражданское дело ({subCategory})");
                    sb.AppendLine("\nПо иску / Требования:\n{Fabula}");
                    sb.AppendLine("\nИсследовав материалы дела, суд УСТАНОВИЛ:");
                    sb.AppendLine("Требования истца являются обоснованными и подлежат удовлетворению.");
                    sb.AppendLine("\nРуководствуясь ст. 194-199 ГПК РФ, суд РЕШИЛ:");
                    sb.AppendLine("Исковые требования удовлетворить в полном объеме...");
                    break;

                case "Административное судопроизводство":
                    prefix = "2а-";
                    sb.AppendLine("РЕШЕНИЕ ПО АДМИНИСТРАТИВНОМУ ДЕЛУ");
                    sb.AppendLine("\nДело № {CaseNumber}");
                    sb.AppendLine($"Рассмотрев административное исковое заявление в порядке КАС РФ ({subCategory})");
                    sb.AppendLine("\nСуть заявления:\n{Fabula}");
                    sb.AppendLine("\nСуд РЕШИЛ:");
                    sb.AppendLine("Признать оспариваемые действия (решения) должностных лиц незаконными.");
                    break;

                case "Дела об административных правонарушениях":
                    prefix = "5-";
                    sb.AppendLine("ПОСТАНОВЛЕНИЕ ПО ДЕЛУ ОБ АП");
                    sb.AppendLine("\nДело № {CaseNumber}");
                    sb.AppendLine($"Рассмотрев протокол и материалы об административном правонарушении ({subCategory})");
                    sb.AppendLine("\nПо факту правонарушения:\n{Fabula}");
                    sb.AppendLine("\nРуководствуясь ст. 29.9-29.10 КоАП РФ, ПОСТАНОВИЛ:");
                    sb.AppendLine("Назначить административное наказание в виде административного штрафа...");
                    break;

                default:
                    prefix = "3-";
                    sb.AppendLine("ПОСТАНОВЛЕНИЕ ПО МАТЕРИАЛАМ ПРОИЗВОДСТВА");
                    sb.AppendLine("\nДело № {CaseNumber}");
                    sb.AppendLine($"Рассмотрев поступивший материал в рамках производства ({subCategory})");
                    sb.AppendLine("\nСуть обращения:\n{Fabula}");
                    sb.AppendLine("\nСуд ПОСТАНОВИЛ:");
                    sb.AppendLine("Удовлетворить поступившее ходатайство (представление).");
                    break;
            }

            return (prefix, sb.ToString());
        }

        public static List<JudgeWindow.CourtCaseModel> Search(List<JudgeWindow.CourtCaseModel> allCases, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return allCases;
            var searchTokens = Tokenize(query).ToHashSet();
            if (searchTokens.Count == 0) return allCases;

            try
            {
                using (SqlConnection conn = new SqlConnection(connString))
                {
                    conn.Open();
                    string lawQuery = "SELECT ArticleNumber FROM Diplom_LegalBase WHERE " +
                                       string.Join(" OR ", searchTokens.Select((t, i) => $"Keywords LIKE @t{i} OR Title LIKE @t{i}"));

                    using (SqlCommand cmd = new SqlCommand(lawQuery, conn))
                    {
                        int i = 0;
                        foreach (var t in searchTokens) cmd.Parameters.AddWithValue($"@t{i++}", $"%{t}%");
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string artNum = reader["ArticleNumber"]?.ToString();
                                if (!string.IsNullOrEmpty(artNum)) searchTokens.Add(artNum);
                            }
                        }
                    }
                }
            }
            catch { }

            var matchedResults = allCases
                .Select(c => new {
                    Case = c,
                    Score = searchTokens.Count(t => c.Title.ToLower().Contains(t) || c.CaseNumber.ToLower().Contains(t) || c.TemplateText.ToLower().Contains(t) || c.FinalResolution.ToLower().Contains(t))
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .Select(x => x.Case)
                .ToList();

            if (matchedResults.Count == 0)
            {
                string lowerQuery = query.ToLower();
                return allCases.Where(c => c.Title.ToLower().Contains(lowerQuery) || c.CaseNumber.ToLower().Contains(lowerQuery) || c.TemplateText.ToLower().Contains(lowerQuery) || c.FinalResolution.ToLower().Contains(lowerQuery)).ToList();
            }

            return matchedResults;
        }

        public static string FindLegalPrecedents(string text)
        {
            var tokens = Tokenize(text);
            if (tokens.Count == 0) return "Токены не распознаны.";
            StringBuilder sb = new StringBuilder("⚖️ Найденные нормы права:\n");
            try
            {
                using (SqlConnection conn = new SqlConnection(connString))
                {
                    conn.Open();
                    string query = "SELECT LawSource, ArticleNumber, Title FROM Diplom_LegalBase WHERE " + string.Join(" OR ", tokens.Select((t, i) => $"Keywords LIKE @t{i}"));
                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        int i = 0;
                        foreach (var t in tokens) cmd.Parameters.AddWithValue($"@t{i++}", $"%{t}%");
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read()) sb.AppendLine($"📌 {reader["LawSource"]} Статья {reader["ArticleNumber"]} - {reader["Title"]}");
                        }
                    }
                }
            }
            catch { }
            return sb.Length > 26 ? sb.ToString() : "Совпадений со статьями кодекса не обнаружено.";
        }

    }

}