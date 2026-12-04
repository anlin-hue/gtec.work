namespace GTec.Application.Masters.Dtos
{
    public class EmployeeSyncResultDto
    {
        public int TotalCount { get; set; }
        public int CreatedCount { get; set; }
        public int UpdatedCount { get; set; }
        public int DeactivatedCount { get; set; }
        public DateTime SyncedAt { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
