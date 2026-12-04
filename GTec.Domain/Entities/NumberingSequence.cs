
using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 通用編號規則主檔 md.NumberingSequence
    /// </summary>
    public class NumberingSequence
    {
        public int Id { get; set; }

        public string DocType { get; set; } = null!;

        public string? Prefix { get; set; }

        public int Year { get; set; }

        public int CurrentNo { get; set; }

        public int Padding { get; set; } = 4;

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }
}
