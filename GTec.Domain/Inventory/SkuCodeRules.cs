using System.Globalization;
namespace GTec.Domain.Inventory;

// 662: the sole formatting/parsing contract for every SKU, including the first one.
public static class SkuCodeRules
{
    public const int MaximumSequence = 99999;
    public static string Format(string productCode, int sequence)
    {
        if (string.IsNullOrWhiteSpace(productCode) || productCode != productCode.Trim() || productCode.Length > 50)
            throw new InvalidOperationException("品項代碼無效，無法產生 SKU 代碼。");
        if (sequence < 1 || sequence > MaximumSequence)
            throw new InvalidOperationException("SKU 五碼流水號已超出可用範圍。");
        return productCode + "-" + sequence.ToString("D5", CultureInfo.InvariantCulture);
    }
    public static int Sequence(string productCode, string skuCode)
    {
        var prefix = productCode + "-";
        if (!skuCode.StartsWith(prefix, StringComparison.Ordinal) || skuCode.Length != prefix.Length + 5)
            throw new InvalidOperationException("既有 SKU 尚未符合新編碼規則，請先執行 662 重編碼 SQL。");
        var suffix = skuCode.AsSpan(prefix.Length);
        foreach (var ch in suffix) if (ch < '0' || ch > '9')
            throw new InvalidOperationException("既有 SKU 流水號無效，請先執行 662 重編碼 SQL。");
        var number = int.Parse(suffix, NumberStyles.None, CultureInfo.InvariantCulture);
        if (number < 1) throw new InvalidOperationException("SKU 流水號必須從 00001 開始。");
        return number;
    }
    public static string Next(string productCode, IEnumerable<string> existing)
    {
        var maximum = existing.Select(code => Sequence(productCode, code)).DefaultIfEmpty(0).Max();
        return Format(productCode, checked(maximum + 1));
    }
}
