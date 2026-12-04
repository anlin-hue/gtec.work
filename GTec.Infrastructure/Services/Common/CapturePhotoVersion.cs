using System.Security.Cryptography;
using System.Text.Json;

namespace GTec.Infrastructure.Services.Common;

public sealed record CapturePhotoVersionRow(long Id, int Order, bool Primary, string? Caption, DateTime? Updated)
{
    public static string Calculate(IEnumerable<CapturePhotoVersionRow> rows)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(rows.OrderBy(row => row.Id));
        return Convert.ToHexString(SHA256.HashData(data));
    }

    public static void Require(string expected, IEnumerable<CapturePhotoVersionRow> rows)
    {
        if (!string.Equals(expected, Calculate(rows), StringComparison.Ordinal))
            throw new CapturePhotoConflictException();
    }
}

public sealed class CapturePhotoConflictException()
    : InvalidOperationException("照片清單已變更，請重新整理後再試。");

public sealed class CapturePhotoUnavailableException(string message) : InvalidOperationException(message);
