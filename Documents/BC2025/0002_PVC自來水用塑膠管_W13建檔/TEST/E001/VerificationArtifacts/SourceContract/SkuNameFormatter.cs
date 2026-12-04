using System.Globalization;
using System.Text.RegularExpressions;

namespace GTec.Domain.Products;

/// <summary>Display-only naming. Never changes attribute values or persisted master data.</summary>
public static class SkuNameFormatter
{
    public sealed record Attribute(string Name, string? Value, int DisplayOrder = 0, string? Code = null, string? DataType = null);
    public sealed record Input(string ProductName, IEnumerable<Attribute> Attributes, string? Model = null,
        string? Category = null, string? Type = null, string? Brand = null);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string Clean(string? s) => Regex.Replace(s?.Trim() ?? "", @"\s+", " ");
    private static string Official(string s) => s.Replace("白鐵", "不鏽鋼").Replace("外牙護口", "外牙護套").Replace("絕緣護口", "絕緣型管口護線套");
    private static bool Contains(string a, string b) => a.Contains(b, StringComparison.OrdinalIgnoreCase);
    private static bool IsEmpty(string s) => s.Length == 0 || s is "-" or "未知" or "待確認";
    private static bool Any(string s, params string[] terms) => terms.Any(t => Contains(s, t));
    private static string Key(Attribute a)
    {
        var name = Clean(a.Name); var code = Clean(a.Code).Replace("_", "").Replace("-", "").ToLowerInvariant();
        if (Regex.IsMatch(name, @"^(接口尺寸|公稱尺寸|管徑|口徑|接管尺寸)\d*$") || Regex.IsMatch(code, @"^(portsize|connectionsize|nominaldiameter)\d*$")) return "port";
        return name switch
        {
            "孔徑" => "hole", "尺寸" => "size", "厚度" or "壁厚" => "thickness", "長度" => "length",
            "芯數" => "cores", "截面積" or "導體截面積" or "線徑平方" => "area", "對數" => "pairs",
            "孔數" => "holes", "層數" => "layers", "材質" or "本體材質" => "material", "材質等級" => "materialgrade",
            "角度" => "angle", "表面處理" => "surface", "顏色" => "color", "耐熱溫度" or "耐溫" => "temperature",
            "工程等級" or "工程規格等級" or "規格等級" or "壓力等級" or "管厚等級" => "grade",
            "型號" or "Model" => "model", "核心規格" or "額定電壓" or "電壓" => "voltage",
            "馬力" or "功率" or "額定功率" => "power", "線規" => "awg", "網路等級" or "網路規格" => "cat",
            "螺紋規格" => "thread", "焊條直徑" or "焊絲直徑" or "直徑" => "diameter",
            "焊材等級" or "焊條型號" or "焊材型號" => "weld", "結構型式" or "接頭型式" => "structure",
            "功能特性" => "feature",
            _ => code switch
            {
                "diameter" => "diameter", "holesize" or "holediameter" => "hole", "size" => "size", "thickness" => "thickness",
                "length" => "length", "corecount" or "cores" => "cores", "crosssection" or "crosssectionarea" or "area" => "area",
                "paircount" or "pairs" => "pairs", "holecount" => "holes", "layercount" => "layers", "material" => "material",
                "materialgrade" => "materialgrade", "angle" => "angle", "surfacefinish" or "surfacetreatment" => "surface",
                "color" => "color", "temperaturerating" => "temperature", "schedule" or "pressurerating" or "grade" => "grade",
                "model" or "modelnumber" => "model", "voltage" or "corespecification" => "voltage", "power" or "horsepower" => "power",
                "awg" => "awg", "cat" or "cablecategory" => "cat", "thread" => "thread", "weldinggrade" => "weld", _ => ""
            }
        };
    }
    private static string Number(decimal n) => n.ToString("0.################", Inv);
    public static string Dimension(string raw)
    {
        var s = Clean(raw);
        s = Regex.Replace(s, @"\s*(mm²|mm2)\b", " mm²", RegexOptions.IgnoreCase);
        var inch = Regex.Match(s, "^(?<n>\\d+(?:\\.\\d+)?|\\d+[- ]\\d+/\\d+|\\d+/\\d+)\\s*(?:in(?:ch(?:es)?)?|吋|英吋|[\"″])$", RegexOptions.IgnoreCase);
        if (inch.Success)
        {
            var n = inch.Groups["n"].Value.Replace(' ', '-');
            if (decimal.TryParse(n, NumberStyles.Number, Inv, out var d))
            {
                var whole = decimal.Floor(d); var fraction = d - whole;
                var parts = new Dictionary<decimal,string>{{0.5m,"1/2"},{0.25m,"1/4"},{0.75m,"3/4"},{0.125m,"1/8"},{0.375m,"3/8"},{0.625m,"5/8"},{0.875m,"7/8"}};
                if (fraction == 0) n = Number(whole);
                else if (parts.TryGetValue(fraction, out var f)) n = whole == 0 ? f : Number(whole) + "-" + f;
                else throw new InvalidOperationException("英吋尺寸無法安全轉成標準分數，請確認 Attribute。");
            }
            return n + "吋";
        }
        s = Regex.Replace(s, @"\s*(mm|cm)\b", m => " " + m.Value.Trim().ToLowerInvariant(), RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"(?<=\d)\s*[xX×]\s*(?=\d)", " × ");
        return s;
    }
    private static string Length(string raw)
    {
        var m = Regex.Match(Clean(raw), @"^(\d+(?:\.\d+)?)\s*(mm|cm|m)$", RegexOptions.IgnoreCase);
        if (!m.Success) return Dimension(raw);
        var n = decimal.Parse(m.Groups[1].Value, Inv) * (m.Groups[2].Value.ToLowerInvariant() switch { "m" => 1000m, "cm" => 10m, _ => 1m });
        return n >= 1000 ? Number(n / 1000) + " M" : n >= 100 ? Number(n / 10) + " cm" : Number(n) + " mm";
    }
    private static string Engineering(string value)
    {
        var s = Official(Dimension(value));
        s = Regex.Replace(s, @"\b(sch|pn|sus)\s*(\d+)\b", m => m.Groups[1].Value.ToUpperInvariant() + m.Groups[2].Value, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\bclass\s*(\d+)", "Class $1", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\bcat\.?\s*(\d+)", "Cat.$1", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(\d+)\s*k([ab]?)\b", m => m.Groups[1].Value + "K" + m.Groups[2].Value.ToUpperInvariant(), RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(pvc|rsg|ent|awg)\b", m => m.Value.ToUpperInvariant(), RegexOptions.IgnoreCase);
        if(Regex.IsMatch(s,@"^(?:ac|dc)?\d+(?:v)?(?:/\d+)?v$",RegexOptions.IgnoreCase))s=s.ToUpperInvariant();
        s = Regex.Replace(s, @"\s*hp\b", " HP", RegexOptions.IgnoreCase);
        return s;
    }
    public static string Build(Input input)
    {
        var product = Clean(input.ProductName);
        var error = ValidateProductName(product, input.Brand);
        if (error != null) throw new InvalidOperationException(error);
        var family = product + " " + input.Category + " " + input.Type;
        var cable = Any(family, "電線", "電纜", "WIRE", "CABLE");
        var equipment = Any(family, "設備", "機具", "機械", "電焊機", "泵浦", "車牙機", "EQUIPMENT", "MACHINE", "PUMP");
        var segments = new List<(int Rank,int Order,string Value)>();
        void Add(int rank,int order,string value) { value = Clean(value); if (!IsEmpty(value) && !Contains(product,value)) segments.Add((rank,order,value)); }
        var attrs = input.Attributes.Where(x=>!Any(x.DataType??"", "bool", "date")).OrderBy(x=>x.DisplayOrder).ThenBy(x=>x.Name,StringComparer.Ordinal).Select(x=>(Attr:x,Key:Key(x),Value:Engineering(Clean(x.Value)))).Where(x=>!IsEmpty(x.Value)).ToList();
        var ports = attrs.Where(x=>x.Key=="port").Select(x=>x.Value).ToArray();
        if (ports.Distinct(StringComparer.OrdinalIgnoreCase).Count()==1) ports=[ports[0]];
        if (ports.Length>0) Add(10,0,string.Join(" × ", ports));
        var model = Clean(input.Model);
        if (equipment && IsEmpty(model)) model = attrs.FirstOrDefault(x=>x.Key=="model").Value ?? "";
        if (equipment && !IsEmpty(model)) Add(5,0,model);
        var cores = attrs.FirstOrDefault(x=>x.Key=="cores").Value;
        var area = attrs.FirstOrDefault(x=>x.Key=="area").Value;
        if (cable && !string.IsNullOrEmpty(cores) && !string.IsNullOrEmpty(area)) Add(10,0,cores.TrimEnd('C','c').Trim() + "C × " + area);
        foreach (var (a,key,value) in attrs)
        {
            switch(key)
            {
                case "port": case "model": break;
                case "cores" when cable: if (string.IsNullOrEmpty(area)) Add(10,a.DisplayOrder,value.TrimEnd('C','c').Trim()+"C"); break;
                case "area": if (!cable || string.IsNullOrEmpty(cores)) Add(10,a.DisplayOrder,value); break;
                case "pairs" when cable: Add(30,a.DisplayOrder,value.TrimEnd('P','p').Trim()+"P"); break;
                case "hole": Add(10,a.DisplayOrder,"孔徑="+value); break;
                case "size": Add(10,a.DisplayOrder,"尺寸="+value); break;
                case "diameter": Add(10,a.DisplayOrder,value); break;
                case "grade": case "weld": case "awg": case "cat": Add(20,a.DisplayOrder,value); break;
                case "holes": Add(30,a.DisplayOrder,"孔數="+value); break;
                case "layers": Add(30,a.DisplayOrder,"層數="+value); break;
                case "thickness": Add(30,a.DisplayOrder,"厚度="+value); break;
                case "length": Add(30,a.DisplayOrder,"長度="+Length(value)); break;
                case "structure": case "thread": Add(30,a.DisplayOrder,value); break;
                case "material": if(!Contains(product,value)) Add(40,a.DisplayOrder,value); break;
                case "materialgrade": Add(40,a.DisplayOrder,value); break;
                case "surface": Add(50,a.DisplayOrder,value); break;
                case "color" when cable: Add(60,a.DisplayOrder,value); break;
                case "angle": case "temperature": Add(70,a.DisplayOrder,value); break;
                case "voltage" when equipment: case "power" when equipment: Add(10,a.DisplayOrder,value); break;
                case "feature": if (Any(value,"防水","防爆","阻燃","耐熱","遮蔽")) Add(70,a.DisplayOrder,value); break;
                // Explicit allowlist: unknown, location, packaging, brand, inventory and transaction attributes are never emitted.
            }
        }
        var result = string.Join(" / ", new[]{product}.Concat(segments.OrderBy(x=>x.Rank).ThenBy(x=>x.Order).Select(x=>x.Value).Distinct(StringComparer.OrdinalIgnoreCase)));
        error = Validate(result,input);
        if(error != null) throw new InvalidOperationException(error);
        return result;
    }
    public static string? ValidateProductName(string product, string? brand = null)
    {
        if (string.IsNullOrWhiteSpace(product)) return "請輸入正式產品名稱。";
        if (Official(product)!=product) return "產品名稱請使用正式詞彙：不鏽鋼、外牙護套、絕緣型管口護線套；俗稱請放 ProductAlias。";
        if (!string.IsNullOrWhiteSpace(brand) && Contains(product,brand)) return "品牌請填獨立欄位，不可加入正式名稱。";
        if (Regex.IsMatch(product,@"\b(?:SCH\d+|PN\d+|\d+K[AB]?|Class\s*\d+|\d+\s*HP)\b|\d\s*(?:吋|英吋|mm\b|in\b)|[（(].*(?:白鐵|舊稱|俗稱)",RegexOptions.IgnoreCase)) return "尺寸與工程等級請填規格欄位，不可加入 ProductName。";
        return Forbidden(product);
    }
    private static string? Forbidden(string value)
    {
        if (Regex.IsMatch(value,@"Warehouse|Location|\bBin\b|Supplier|Vendor|Serial|AssetNo|WH-[A-Z]|BIN-\d|箱號|包裝|單位\s*[=:：]|價格|成本|採購日期|批號|序號|來源地點|原稿|現場確認|照片辨識|期初|補登|專業級|頂級|豪華型|高效能|散裝|拆包|半捲|新品|二手|已使用|良品|堪用|待修|故障|停用|大園|萬大|嘉義",RegexOptions.IgnoreCase) || Regex.IsMatch(value,@"(?:^| / )(?:\d+\s*)?(?:包|綑|捲|棧板|盒)(?:$| / |[=：:])")) return "名稱不可包含位置、交易、包裝、狀態、來源或行銷資訊。";
        return null;
    }
    public static string? Validate(string name, Input input)
    {
        name = name.Trim(); var product = Clean(input.ProductName);
        if (name.Length>200) return "SKU 名稱不可超過 200 個字元。";
        if (name!=product && !name.StartsWith(product+" / ",StringComparison.Ordinal)) return "SKU 名稱必須以正式 ProductName 開頭，使用「 / 」分隔規格。";
        var productError=ValidateProductName(product,input.Brand); if(productError!=null)return productError;
        if (Official(name)!=name) return "SKU 名稱請使用正式詞彙；俗稱請放 ProductAlias。";
        if (!string.IsNullOrWhiteSpace(input.Brand) && Contains(name,input.Brand)) return "品牌不可加入 SKU 名稱。";
        var forbidden=Forbidden(name); if(forbidden!=null)return forbidden;
        var suffix = name.Length==product.Length ? "" : name[(product.Length+3)..];
        if(Engineering(suffix)!=suffix)return "請使用標準工程代號、正式材質與尺寸格式。";
        if(Regex.IsMatch(suffix,@"(?:^| / )(?:-|未知|待確認)(?:$| / )| /\s*(?:/|$)|\d\s*(?:in\b|[""″])|\d\s*[xX]\s*\d|\d+\.\d+吋|\bMM\b|\b\w+-\w+-\d{5}-\d{5}\b")) return "請使用標準尺寸、×、有效規格與分隔符號，不可用代碼或空白片段。";
        if(Regex.IsMatch(suffix,@"\d+吋 / \d+吋|(?<! )×|×(?! )|\d+\s+吋|[$＄￥]|\d+\s*元"))return "多尺寸請使用「 × 」；價格不可加入名稱。";
        if(name.EndsWith('/') || name.Contains("//") || Regex.IsMatch(name,@"\s{2,}"))return "名稱不可有空白片段或多餘分隔符號。";
        foreach(var segment in Regex.Split(suffix,@" / "))
        {
            if(segment.Contains('=') && !Regex.IsMatch(segment,@"^(孔徑|孔數|尺寸|厚度|長度|層數)=[^=]+$"))return "不可使用 AttributeName=Value 堆疊格式。";
            if(segment.Length>0 && Contains(product,segment))return "ProductName 已包含的資訊不可重複。";
        }
        return null;
    }
}
