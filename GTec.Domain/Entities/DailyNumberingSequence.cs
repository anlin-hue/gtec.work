using System;

namespace GTec.Domain.Entities
{
    public class DailyNumberingSequence
    {
        public int Id { get; set; }
        public string DocType { get; set; } = null!;
        public DateTime SequenceDate { get; set; }
        public int CurrentNo { get; set; }
        public int Padding { get; set; } = 3;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
