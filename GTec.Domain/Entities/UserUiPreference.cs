namespace GTec.Domain.Entities;

public class UserUiPreference
{
    public int Id { get; set; }
    public string UserId { get; set; } = null!;
    public string Scope { get; set; } = null!;
    public string PreferenceKey { get; set; } = null!;
    public string ValueType { get; set; } = "Json";
    public string? PreferenceValue { get; set; }
    public int SchemaVersion { get; set; } = 1;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
