using System;

namespace Diplom3._0
{
    /// <summary>
    /// Модель данных судебного дела, доступная во всем проекте
    /// </summary>
    public class CourtCase
    {
        public string CaseNumber { get; set; }
        public string Title { get; set; }
        public string DateReceived { get; set; }
    }
}