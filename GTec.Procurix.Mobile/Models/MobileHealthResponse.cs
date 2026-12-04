namespace GTec.Procurix.Mobile.Models;

public sealed record MobileHealthResponse(string Status, string Service, DateTimeOffset ServerTimeUtc);
