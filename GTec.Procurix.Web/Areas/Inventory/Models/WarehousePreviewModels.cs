namespace GTec.Procurix.Web.Areas.Inventory.Models;

// UI catalog only. Does not define domain transaction types or inventory policies.
public sealed record WarehouseFeature(string Key,string Title,string Policy,string? ExistingUrl,string Description)
{
    public string PreviewUrl=>Key=="overview"?"/Inventory/Preview":"/Inventory/Preview/Feature/"+Key;
    public string EntryUrl=>SelectBatch?"/Inventory/OpeningBalances/Index":ExistingUrl??PreviewUrl;
    public bool SelectBatch=>Key is "image" or "capture" or "pending-images" or "pending-review";
}
public sealed record WarehouseGroup(string Key,string Title,string Icon,IReadOnlyList<WarehouseFeature> Features);
public sealed class WarehouseNavigationState
{
    public IReadOnlyDictionary<string,bool> Permissions {get;init;}=new Dictionary<string,bool>();
    public string Selected {get;init;}="overview";
    public bool CanEnter=>Permissions.Any(x=>x.Key!="Masters.Units.View"&&x.Value);
    public bool Allowed(WarehouseFeature feature)=>feature.Policy=="Warehouse"?CanEnter:Permissions.GetValueOrDefault(feature.Policy);
}
public sealed class WarehouseFeatureModel
{
    public WarehouseNavigationState Navigation {get;init;}=new();
    public WarehouseFeature Feature {get;init;}=null!;
    public WarehouseGroup Group {get;init;}=null!;
}
public static class WarehouseNavigation
{
    public static readonly IReadOnlyList<string> Policies=Array.AsReadOnly(new[]{"Inventory.StockLookup.Use","Inventory.Foundation.Manage","Product.Products.View","Product.Categories.Manage","Product.Brands.Manage","Product.Types.Manage","Masters.Units.View","Inventory.Capture.Use"});
    public static readonly IReadOnlyList<WarehouseGroup> Groups=Array.AsReadOnly(new WarehouseGroup[]
    {
        new("overview","倉儲總覽","ki-home-2",Array.AsReadOnly(new WarehouseFeature[]{
            new("overview","倉儲總覽","Warehouse",null,"集中查看入庫、用料、盤點與庫存資料。")
        })),
        new("receive","入庫作業","ki-package",Array.AsReadOnly(new WarehouseFeature[]{
            new("receive","一般入庫","Inventory.Foundation.Manage","/Inventory/SingleReceive/Index","單筆物料／品項選取、草稿與正式入庫。"),
            new("batch","批次入庫","Inventory.Foundation.Manage","/Inventory/OpeningBalances/Index","從既有批次清單開啟批次作業。"),
            new("release","入庫整理與放行","Inventory.Foundation.Manage",null,"跨批次整理與放行尚未開放。"),
            new("excel","Excel 入庫","Inventory.Foundation.Manage","/Inventory/OpeningExcelImport/Index","保存 Excel 原始來源、建立收集 Session 與待整理資料；不建立入庫批次。"),
            new("image","圖片 AI 辨識","Inventory.Foundation.Manage",null,"先選 Draft 批次；上傳保存與 AI 辨識分開，候選仍經人工確認及 Validation。"),
            new("capture","PWA／手機拍照","Inventory.Foundation.Manage",null,"先選 Draft 批次；現場只拍照／上傳或離線暫存，回辦公室再辨識。"),
            new("pending-images","待辨識資料","Inventory.Foundation.Manage",null,"選擇批次查看圖片狀態，再勾選待辨識圖片。此入口不新增跨批次佇列。"),
            new("office-capture","Office Capture Review","Inventory.Capture.Use","/Inventory/CaptureOffice","Capture review, assignment and readiness."),
            new("pending-review","待確認資料","Inventory.Foundation.Manage",null,"選擇批次進入圖片 Preview／物料判斷，修正後再匯入 Draft。")
        })),
        new("issue","用料／出庫","ki-arrow-right",Array.AsReadOnly(new WarehouseFeature[]{
            new("issue","領料出庫","Inventory.Foundation.Manage",null,"出庫需歸屬專案；公司內部用途可使用內部專案。完整流程尚未實作。"),
            new("return","退料","Inventory.Foundation.Manage",null,"可退回不同倉庫／儲位；原領料單關聯預留，完整流程尚未實作。"),
            new("replenish","補料","Inventory.Foundation.Manage",null,"依專案／用料需求補料，完整流程後續實作。"),
            new("adjust","庫存調整","Inventory.Foundation.Manage",null,"差異經人工覆核後再調整庫存，完整作業功能預留。"),
            new("transfer","倉庫調撥","Inventory.Foundation.Manage",null,"跨倉庫正式調撥流程預留。"),
            new("relocate","儲位異動","Inventory.Foundation.Manage",null,"同倉庫儲位異動不必走跨倉庫正式調撥流程；作業功能預留。")
        })),
        new("count","盤點作業","ki-notepad",Array.AsReadOnly(new WarehouseFeature[]{
            new("count-create","建立盤點批次","Inventory.Foundation.Manage",null,"一般盤點批次流程預留；與既有期初批次入庫區分。"),
            new("count-field","現場盤點","Inventory.Foundation.Manage",null,"核對帳面與實盤數量；本版不建立一般盤點 Workflow。"),
            new("count-result","盤點結果","Inventory.Foundation.Manage",null,"呈現實盤結果的正式頁面預留。"),
            new("count-difference","盤點差異","Inventory.Foundation.Manage",null,"帳面數量與實盤數量比較，形成差異。"),
            new("count-review","差異覆核","Inventory.Foundation.Manage",null,"差異需人工覆核，覆核後才能正式調整庫存。"),
            new("count-gainloss","盤盈／盤虧","Inventory.Foundation.Manage",null,"依覆核結果建立正式調整；本版不執行調整。")
        })),
        new("query","庫存查詢","ki-chart-simple",Array.AsReadOnly(new WarehouseFeature[]{
            new("stock","綜合查詢","Inventory.StockLookup.Use","/Inventory/StockLookup","依 SKU、層位或箱子查詢帳面庫存。"),
            new("stock-admin","庫存明細管理","Inventory.StockLookup.Use","/Inventory/InventoryAdmin/Index","檢視與管理單筆帳面庫存。"),
            new("stock-warehouse","各倉庫庫存","Inventory.Foundation.Manage",null,"依倉庫查詢的正式頁面預留。"),
            new("stock-location","各儲位庫存","Inventory.Foundation.Manage",null,"依儲位查詢的正式頁面預留。"),
            new("stock-item","品項庫存","Inventory.Foundation.Manage",null,"依 Item／SKU 查詢的正式頁面預留。"),
            new("movement","庫存異動","Inventory.Foundation.Manage",null,"庫存異動查詢頁預留；不新增一般入出庫 Ledger。"),
            new("ledger","庫存明細帳","Inventory.Foundation.Manage",null,"完整庫存明細帳頁預留；既有批次明細可查看該來源流水。"),
            new("lot-trace","Lot / Batch 追溯","Inventory.Foundation.Manage",null,"完整 Lot／Batch 查詢頁預留。"),
            new("serial-trace","Serial 追溯","Inventory.Foundation.Manage",null,"Serial 查詢頁預留，不改既有 Tracking。"),
            new("source-trace","來源單據追溯","Inventory.Foundation.Manage","/Inventory/OpeningBalances/Index","先開啟批次，從明細三點操作查看既有 Draft／匯入來源追溯。"),
            new("project-stock","專案庫存查詢","Inventory.Foundation.Manage",null,"專案庫存查詢頁預留。")
        })),
        new("materials","物料管理","ki-category",Array.AsReadOnly(new WarehouseFeature[]{
            new("duplicates","重複物料審查","Inventory.Foundation.Manage","/Inventory/MaterialReview/Index?onlySuspected=true","沿用 642 規則候選，系統提示、人工決定，不自動 Merge。"),
            new("matching","物料比對","Inventory.Foundation.Manage","/Inventory/MaterialReview/Index","沿用共用 Matching 與候選比較。"),
            new("aliases","別名對照","Inventory.Foundation.Manage","/Inventory/MaterialReview/Aliases","沿用人工確認的精確來源對照。"),
            new("alternate-codes","舊料號／替代料號","Inventory.Foundation.Manage",null,"舊料號／替代料號管理頁預留，來源別名先使用既有對照。"),
            new("cleanup","主檔資料清理","Inventory.Foundation.Manage","/Inventory/MaterialReview/Index","沿用人工確認後基本清理；主檔寫入仍依既有權限。"),
            new("names","品名／規格整理","Inventory.Foundation.Manage","/Inventory/MaterialReview/Index","沿用候選比較與保守格式清理，不修改歷史庫存。")
        })),
        new("masters","基本資料","ki-setting-2",Array.AsReadOnly(new WarehouseFeature[]{
            new("warehouses","倉庫管理","Inventory.Foundation.Manage","/Inventory/Foundation/Index?mode=Warehouse","查看倉庫清單，再使用既有建立表單。"),
            new("locations","儲位管理","Inventory.Foundation.Manage","/Inventory/Foundation/Index?mode=Location","查看 Zone／Rack／Level 清單，再使用既有建立表單。"),
            new("bins","箱子管理","Inventory.Foundation.Manage","/Inventory/WarehouseBins","管理獨立可移動箱子、所在層位與異動歷史。"),
            new("units","單位管理","Masters.Units.View","/Masters/Units/Index","沿用既有單位主檔與權限。"),
            new("lot-settings","Lot / Batch 設定","Inventory.Foundation.Manage",null,"批號與批次的設定頁預留。"),
            new("serial-settings","Serial Number 設定","Inventory.Foundation.Manage",null,"序號管理設定頁預留。"),
            new("tracking","Inventory Tracking 設定","Inventory.Foundation.Manage",null,"庫存、批號與序號追蹤設定頁預留。"),
            new("foundation","倉儲核心基礎","Inventory.Foundation.Manage","/Inventory/Foundation/Index","沿用現有基礎入口，不修改正式庫存核心。"),
            new("categories","物料分類","Product.Categories.Manage","/Product/ProductCategories/Index","保留既有品項分類入口。"),
            new("brands","品牌管理","Product.Brands.Manage","/Product/ProductBrands/Index","保留既有品牌入口。"),
            new("types","物料類型","Product.Types.Manage","/Product/ProductTypes/Index","保留既有品項類型入口。")
        }))
    });
    public static WarehouseFeature? Find(string key)=>Groups.SelectMany(x=>x.Features).SingleOrDefault(x=>x.Key==key);
    public static string Selected(string path,string? key,string? queryMode,bool onlySuspected=false)
    {
        if(path.StartsWith("/Inventory/SingleReceive",StringComparison.OrdinalIgnoreCase))return "receive";
        if(path.StartsWith("/Inventory/InventoryAdmin",StringComparison.OrdinalIgnoreCase))return "stock-admin";
        if(path.StartsWith("/Inventory/StockLookup",StringComparison.OrdinalIgnoreCase)||path.StartsWith("/Pwa/StockLookup",StringComparison.OrdinalIgnoreCase))return "stock";
        if(path.StartsWith("/Inventory/CaptureOffice",StringComparison.OrdinalIgnoreCase))return "release";
        if(path.StartsWith("/Inventory/Preview/Feature/",StringComparison.OrdinalIgnoreCase))return key??path.TrimEnd('/').Split('/').Last();
        if(path.StartsWith("/Inventory/Preview",StringComparison.OrdinalIgnoreCase))return "overview";
        if(path.StartsWith("/Inventory/OpeningExcelImport",StringComparison.OrdinalIgnoreCase))return "batch";
        if(path.StartsWith("/Inventory/OpeningImageImport",StringComparison.OrdinalIgnoreCase))return "batch";
        if(path.StartsWith("/Inventory/OpeningBalances/Trace",StringComparison.OrdinalIgnoreCase))return "source-trace";
        if(path.StartsWith("/Inventory/OpeningBalances",StringComparison.OrdinalIgnoreCase))return "batch";
        if(path.StartsWith("/Inventory/MaterialReview/Aliases",StringComparison.OrdinalIgnoreCase))return "aliases";
        if(path.StartsWith("/Inventory/MaterialReview",StringComparison.OrdinalIgnoreCase))return onlySuspected?"duplicates":"matching";
        if(path.StartsWith("/Inventory/WarehouseBins",StringComparison.OrdinalIgnoreCase))return "bins";
        if(path.StartsWith("/Inventory/Foundation",StringComparison.OrdinalIgnoreCase))
        {
            if(string.Equals(queryMode,"Location",StringComparison.OrdinalIgnoreCase))return "locations";
            if(string.Equals(queryMode,"Warehouse",StringComparison.OrdinalIgnoreCase)||
                (string.IsNullOrEmpty(queryMode)&&(path.TrimEnd('/').Equals("/Inventory/Foundation",StringComparison.OrdinalIgnoreCase)||
                    path.TrimEnd('/').EndsWith("/Index",StringComparison.OrdinalIgnoreCase)||
                    path.TrimEnd('/').EndsWith("/Create",StringComparison.OrdinalIgnoreCase))))return "warehouses";
            return "foundation";
        }
        if(path.StartsWith("/Masters/Units",StringComparison.OrdinalIgnoreCase)||path.StartsWith("/Masters/Unit/",StringComparison.OrdinalIgnoreCase))return "units";
        if(path.StartsWith("/Pwa/OpeningCapture",StringComparison.OrdinalIgnoreCase))return "batch";
        return "";
    }
}
