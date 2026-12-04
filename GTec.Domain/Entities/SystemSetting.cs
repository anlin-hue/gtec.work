namespace GTec.Domain.Entities
{
    public class SystemSetting
    {
        public int Id { get; set; }
        public string SettingGroup { get; set; } = null!;
        public string SettingKey { get; set; } = null!;
        public string SettingName { get; set; } = null!;
        public string? SettingValue { get; set; }
        public string ValueType { get; set; } = "String";
        public string? Description { get; set; }
        public bool IsEncrypted { get; set; }
        public bool IsSystem { get; set; } = true;
        public bool IsEditable { get; set; } = true;
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedById { get; set; }
    }
}
