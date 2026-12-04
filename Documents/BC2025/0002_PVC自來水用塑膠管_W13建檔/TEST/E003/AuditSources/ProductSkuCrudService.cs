using System.Data;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Procurement.PR;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Products;

/// <summary>Shared guards for Desktop product/SKU mutations; callers must authorize each action.</summary>
public sealed partial class ProductSkuCrudService(ApplicationDbContext db, IAuditLogService audit)
{
    public const string DifferentBaseUnit = "來源品項與目標產品的基本單位不同，無法直接移轉。請先透過正式單位轉換／主檔修正流程處理。";

    public sealed record AttributeInput(int AttributeId, string? Text, decimal? Number, bool? Boolean, DateTime? Date);
    public sealed record EditInput(string Name, string? ModelNumber, string? Description, string? ManufacturerPartNumber,
        int CategoryId, int? BrandId, int BaseUnitId, int? PurchaseUnitId, int? SalesUnitId,
        DateTime? ExpectedUpdatedAt, IReadOnlyList<AttributeInput> Attributes, string? NamingConfirmation = null);

    public async Task SaveAsync(int id, bool isSku, EditInput input, string actor, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var sku = isSku ? await db.LiveProductSkus.Include(x => x.Product).SingleAsync(x => x.Id == id, ct) : null;
        var product = sku?.Product ?? await db.LiveProducts.SingleAsync(x => x.Id == id, ct);
        if ((sku == null ? product.UpdatedAt : sku.UpdatedAt) != input.ExpectedUpdatedAt)
            throw new InvalidOperationException("資料已被其他操作更新，請重新載入後再儲存。");
        var rename = sku == null && !string.Equals(product.ProductName.Trim(), input.Name?.Trim(), StringComparison.Ordinal);
        var naming = rename ? await BuildRenamePreviewAsync(product, input, ct) : null;
        if (naming != null && naming.Rows.Count > 0 && naming.Stamp != input.NamingConfirmation)
            throw new InvalidOperationException("品項名稱預覽已過期或尚未確認，請重新檢查差異。");
        var categoryChanged = sku == null && product.ProductCategoryId != input.CategoryId;
        var old = sku == null ? (object)new { product.ProductName, product.ModelNumber, product.Description, product.ProductCategoryId, product.ProductBrandId, product.BaseUnitId }
            : new { sku.SkuName, sku.ManufacturerPartNumber, sku.PurchaseUnitId, sku.SalesUnitId };
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 200) throw new InvalidOperationException("名稱為必填，最多 200 字。");
        if (sku == null)
        {
            var ids = await db.LiveProductSkus.Where(x => x.ProductId == id).Select(x => x.Id).ToArrayAsync(ct);
            if (product.BaseUnitId != input.BaseUnitId && await HasHistoryAsync(ids, ct))
                throw new InvalidOperationException("產品旗下已有庫存或歷史資料，無法直接修改基本單位。");
            product.ProductName = input.Name.Trim(); product.ModelNumber = input.ModelNumber?.Trim(); product.Description = input.Description?.Trim();
            product.ProductCategoryId = input.CategoryId; product.ProductBrandId = input.BrandId;
            product.ProductTypeId = await db.ProductCategories.Where(x => x.Id == input.CategoryId && x.IsActive).Select(x => x.ProductTypeId).SingleOrDefaultAsync(ct);
            if (product.BaseUnitId != input.BaseUnitId)
                foreach (var child in await db.LiveProductSkus.Where(x => x.ProductId == id).ToListAsync(ct))
                {
                    var oldUnit = child.BaseUnitId; child.BaseUnitId = input.BaseUnitId; child.UpdatedAt = DateTime.UtcNow;
                    await AuditAsync("Edit", "ProductSku", child.Id, actor, new { BaseUnitId = oldUnit }, new { child.BaseUnitId }, "Product base unit synchronized; no history", ct);
                }
            product.BaseUnitId = input.BaseUnitId; product.UpdatedAt = DateTime.UtcNow; product.UpdatedBy = actor;
            await ValidateProductAsync(product, ct);
        }
        else
        {
            var skuRename = await PreviewSkuRenameAsync(sku, input, ct);
            if (skuRename != null && skuRename.Stamp != input.NamingConfirmation)
                throw new InvalidOperationException("品項名稱差異尚未確認，請重新預覽。");
            foreach (var unit in new[] { input.PurchaseUnitId, input.SalesUnitId }.Where(x => x.HasValue))
                if (!await db.Units.AnyAsync(x => x.Id == unit && x.IsActive, ct)) throw new InvalidOperationException("單位主檔無效。");
            sku.SkuName = skuRename?.NewName ?? sku.SkuName; sku.ManufacturerPartNumber = input.ManufacturerPartNumber?.Trim();
            sku.PurchaseUnitId = input.PurchaseUnitId; sku.SalesUnitId = input.SalesUnitId; sku.UpdatedAt = DateTime.UtcNow;
        }
        await SaveAttributesAsync(product.Id, sku?.Id, input.Attributes, actor, ct);
        await ValidateAttributeIntegrityAsync(product, sku?.Id, ct);
        if (categoryChanged && !rename)
            foreach (var child in await db.LiveProductSkus.Where(x => x.ProductId == product.Id).ToListAsync(ct))
                try
                {
                    await ValidateAttributeIntegrityAsync(product, child.Id, ct);
                    var namingError = GTec.Domain.Products.SkuNameFormatter.Validate(child.SkuName ?? "",
                        await new ProductSkuNamingService(db).InputAsync(product, child.Id, ct));
                    if (!string.IsNullOrWhiteSpace(child.SkuName) && namingError != null) throw new InvalidOperationException(namingError);
                }
                catch (InvalidOperationException ex) { throw new InvalidOperationException($"SKU {child.SkuCode} / {child.SkuName}：{ex.Message}", ex); }
        await db.SaveChangesAsync(ct);
        if (sku != null && old is not null && !string.IsNullOrWhiteSpace(sku.SkuName))
        {
            var oldName = JsonSerializer.SerializeToElement(old).GetProperty("SkuName").GetString();
            if (!string.Equals(oldName, sku.SkuName, StringComparison.Ordinal))
            {
                var error = GTec.Domain.Products.SkuNameFormatter.Validate(sku.SkuName, await new ProductSkuNamingService(db).InputAsync(product, sku.Id, ct));
                if (error != null) throw new InvalidOperationException(error);
            }
        }
        var correlation = naming != null ? Guid.NewGuid().ToString("N") : null;
        if (naming != null)
        {
            foreach (var row in naming.Rows.Where(row => row.OldName != row.NewName))
            {
                var child = await db.ProductSkus.FindAsync([row.Id], ct)
                    ?? throw new InvalidOperationException("品項已變動，請重新檢查差異。");
                child.SkuName = row.NewName;
                child.UpdatedAt = DateTime.UtcNow;
                await AuditAsync("RenameFromProduct", "ProductSku", child.Id, actor, new { SkuName = row.OldName },
                    new { child.ProductId, child.SkuCode, child.SkuName, row.WasOverride, CorrelationId = correlation,
                        ChangedAt = child.UpdatedAt }, null, ct);
            }
        }
        else if (sku == null)
        {
            var children = await db.LiveProductSkus.Where(x => x.ProductId == product.Id).ToListAsync(ct);
            foreach (var child in children.Where(x => string.IsNullOrWhiteSpace(x.SkuName)))
                child.SkuName = await new ProductSkuNamingService(db).ResolveAsync(product, child.Id, null, false, ct);
            foreach (var child in children)
                _ = await SuggestedNameAsync(product.Id, child.Id, null, ct); // Recompute suggestions without overwriting protected names.
            if (children.GroupBy(x => x.SkuName?.Trim(), StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
                throw new InvalidOperationException("同一產品已有相同 SKU 名稱，請先修正。");
        }
        await AuditAsync("Edit", isSku ? "ProductSku" : "Product", id, actor, old,
            sku == null ? new { product.ProductName, product.ModelNumber, product.Description, product.ProductCategoryId, product.ProductBrandId, product.BaseUnitId, CorrelationId = correlation }
                : (object)new { sku.SkuName, sku.ManufacturerPartNumber, sku.PurchaseUnitId, sku.SalesUnitId }, null, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }

    private async Task SaveAttributesAsync(int productId, int? skuId, IReadOnlyList<AttributeInput> inputs, string actor, CancellationToken ct)
    {
        if (inputs.Count > 100 || inputs.Select(x => x.AttributeId).Distinct().Count() != inputs.Count)
            throw new InvalidOperationException("不可重複加入同一屬性。");
        var existing = await db.ProductAttributeValues.Where(x => x.ProductId == productId && x.ProductSkuId == skuId).ToListAsync(ct);
        foreach (var removed in existing.Where(x => inputs.All(i => i.AttributeId != x.ProductAttributeId)))
        {
            await AuditAsync("AttributeRemove", skuId.HasValue ? "ProductSku" : "Product", skuId ?? productId, actor,
                new { removed.ProductAttributeId, removed.ValueText, removed.ValueNumber, removed.ValueBoolean, removed.ValueDate }, null, null, ct);
            db.ProductAttributeValues.Remove(removed);
        }
        foreach (var input in inputs)
        {
            var master = await db.ProductAttributes.SingleOrDefaultAsync(x => x.Id == input.AttributeId && x.IsActive, ct)
                ?? throw new InvalidOperationException("屬性主檔無效。");
            var row = existing.SingleOrDefault(x => x.ProductAttributeId == input.AttributeId);
            var before = row == null ? null : new { row.ValueText, row.ValueNumber, row.ValueBoolean, row.ValueDate };
            var added = row == null;
            row ??= new ProductAttributeValue { ProductId = productId, ProductSkuId = skuId, ProductAttributeId = master.Id };
            ApplyAttributeInput(row, master, input);
            if (added) db.ProductAttributeValues.Add(row);
            var after = new { row.ValueText, row.ValueNumber, row.ValueBoolean, row.ValueDate };
            if (added || JsonSerializer.Serialize(before) != JsonSerializer.Serialize(after))
                await AuditAsync(added ? "AttributeAdd" : "AttributeEdit", skuId.HasValue ? "ProductSku" : "Product", skuId ?? productId,
                    actor, new { AttributeId = master.Id, Value = before }, new { AttributeId = master.Id, Value = after }, null, ct);
        }
    }

    private static void ApplyAttributeInput(ProductAttributeValue row, ProductAttribute master, AttributeInput input)
    {
        if (input.Text?.Length > 1000) throw new InvalidOperationException("屬性內容過長。");
        var type = master.DataType.ToUpperInvariant();
        if (type == "OPTION" && !AttributeOptions(master).Contains(input.Text?.Trim() ?? "", StringComparer.Ordinal))
            throw new InvalidOperationException("請從屬性主檔既有選項選取內容。");
        row.ValueText = type is "TEXT" or "OPTION" ? input.Text?.Trim() : null;
        row.ValueNumber = type is "NUMBER" or "DECIMAL" or "INTEGER" ? input.Number : null;
        if (row.ValueNumber is { } amount &&
            (amount is < -999999999999.999999m or > 999999999999.999999m || decimal.Round(amount, 6) != amount))
            throw new InvalidOperationException("數值規格最多十二位整數與六位小數。");
        row.ValueBoolean = type is "BOOLEAN" or "BOOL" ? input.Boolean : null;
        row.ValueDate = type is "DATE" or "DATETIME" ? input.Date : null;
    }

    public static IReadOnlyList<string> AttributeOptions(ProductAttribute master)
    {
        if (string.IsNullOrWhiteSpace(master.AllowedValuesJson)) return [];
        try { return JsonSerializer.Deserialize<string[]>(master.AllowedValuesJson)?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray() ?? []; }
        catch (JsonException) { return []; }
    }

    public async Task ValidateAttributeIntegrityAsync(Product product, int? skuId, CancellationToken ct)
    {
        var required = await db.CategoryAttributes.AsNoTracking().Include(x => x.ProductAttribute)
            .Where(x => x.ProductCategoryId == product.ProductCategoryId && x.IsRequired && x.IsSkuAttribute == skuId.HasValue).ToListAsync(ct);
        // Target product values plus the existing SKU's values simulate the post-transfer state.
        var stored = await db.ProductAttributeValues.Include(x => x.ProductAttribute)
            .Where(x => (x.ProductId == product.Id && x.ProductSkuId == null) || (skuId != null && x.ProductSkuId == skuId)).ToListAsync(ct);
        var values = stored.Concat(db.ProductAttributeValues.Local).Distinct()
            .Where(x => db.Entry(x).State != EntityState.Deleted &&
                ((x.ProductId == product.Id && x.ProductSkuId == null) || (skuId != null && x.ProductSkuId == skuId))).ToList();
        var masters = await db.ProductAttributes.ToDictionaryAsync(x => x.Id, ct);
        ValidateAttributeValues(required, values, masters);
    }

    private static void ValidateAttributeValues(IEnumerable<CategoryAttribute> required, IReadOnlyList<ProductAttributeValue> values, Dictionary<int, ProductAttribute> masters)
    {
        if (values.GroupBy(x => new { x.ProductSkuId, x.ProductAttributeId }).Any(x => x.Count() > 1))
            throw new InvalidOperationException("規格包含重複屬性關聯。");
        foreach (var value in values)
        {
            if (!masters.TryGetValue(value.ProductAttributeId, out var master) || !master.IsActive)
                throw new InvalidOperationException("規格包含無效或停用屬性。");
            var type = master.DataType.ToUpperInvariant();
            var valid = type switch
            {
                "TEXT" => !value.ValueNumber.HasValue && !value.ValueBoolean.HasValue && !value.ValueDate.HasValue,
                "OPTION" => !value.ValueNumber.HasValue && !value.ValueBoolean.HasValue && !value.ValueDate.HasValue && AttributeOptions(master).Contains(value.ValueText ?? ""),
                "NUMBER" or "DECIMAL" => value.ValueText == null && !value.ValueBoolean.HasValue && !value.ValueDate.HasValue,
                "INTEGER" => value.ValueText == null && !value.ValueBoolean.HasValue && !value.ValueDate.HasValue && (!value.ValueNumber.HasValue || decimal.Truncate(value.ValueNumber.Value) == value.ValueNumber.Value),
                "BOOL" or "BOOLEAN" => value.ValueText == null && !value.ValueNumber.HasValue && !value.ValueDate.HasValue,
                "DATE" or "DATETIME" => value.ValueText == null && !value.ValueNumber.HasValue && !value.ValueBoolean.HasValue,
                _ => false
            };
            if (!valid) throw new InvalidOperationException($"規格 {master.AttributeName} 的資料型態或選項不符合主檔。");
        }
        foreach (var rule in required)
        {
            if (!rule.ProductAttribute.IsActive) throw new InvalidOperationException($"必要規格主檔已停用：{rule.ProductAttribute.AttributeName}");
            var value = values.Where(x => x.ProductAttributeId == rule.ProductAttributeId).OrderByDescending(x => x.ProductSkuId.HasValue).FirstOrDefault();
            if (value == null || string.IsNullOrWhiteSpace(value.ValueText) && !value.ValueNumber.HasValue && !value.ValueBoolean.HasValue && !value.ValueDate.HasValue)
                throw new ProductSkuValidationException("Attribute:" + rule.ProductAttributeId, "請填寫必要規格：" + rule.ProductAttribute.AttributeName);
        }
    }

    public async Task<string> SuggestedNameAsync(int productId, int? skuId, EditInput? proposed, CancellationToken ct)
    {
        var product = await db.LiveProducts.AsNoTracking().SingleAsync(x => x.Id == productId, ct);
        var input = await new ProductSkuNamingService(db).InputAsync(product, skuId, ct);
        if (proposed == null) return GTec.Domain.Products.SkuNameFormatter.Build(input);
        if (skuId == null)
        {
            product.ProductName = proposed.Name; product.ModelNumber = proposed.ModelNumber;
            product.ProductCategoryId = proposed.CategoryId; product.ProductBrandId = proposed.BrandId;
            input = await new ProductSkuNamingService(db).InputAsync(product, null, ct);
        }
        var masters = await db.ProductAttributes.AsNoTracking().Include(x => x.Unit).ToListAsync(ct);
        var existing = await db.ProductAttributeValues.AsNoTracking().Where(x => x.ProductId == productId).ToListAsync(ct);
        var values = new Dictionary<int, AttributeInput>();
        // Product preview overlays product values; SKU preview overlays the SKU's values.
        foreach (var row in existing.Where(x => x.ProductSkuId == null))
            values[row.ProductAttributeId] = new(row.ProductAttributeId, row.ValueText, row.ValueNumber, row.ValueBoolean, row.ValueDate);
        if (skuId == null) values.Clear();
        foreach (var row in proposed.Attributes) values[row.AttributeId] = row;
        var attributes = new List<GTec.Domain.Products.SkuNameFormatter.Attribute>();
        foreach (var pair in values)
        {
            var master = masters.SingleOrDefault(x => x.Id == pair.Key); if (master == null) continue;
            var raw = pair.Value.Text?.Trim() ?? pair.Value.Number?.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var unit = master.Unit?.DisplaySymbol ?? master.Unit?.UnitCode;
            if (pair.Value.Number.HasValue && !string.IsNullOrWhiteSpace(unit) && master.AttributeName is not ("芯數" or "對數" or "孔數" or "層數")) raw += " " + unit;
            attributes.Add(new(master.AttributeName, raw, master.SortOrder, master.AttributeCode, master.DataType));
        }
        return GTec.Domain.Products.SkuNameFormatter.Build(input with { Attributes = attributes });
    }

    public async Task<bool> HasStockAsync(int[] skuIds, CancellationToken ct) =>
        await db.InventoryBalances.AnyAsync(x => skuIds.Contains(x.ProductSkuId) && x.Quantity != 0, ct);

    public async Task SaveVendorAsync(int skuId, int vendorId, string? partNumber, string? remark, bool active, string actor, CancellationToken ct, long? existingId = null)
    {
        if (partNumber?.Length > 100 || remark?.Length > 1000) throw new InvalidOperationException("供應商料號或備註過長。");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var sku = await db.LiveProductSkus.Include(x => x.Product).SingleAsync(x => x.Id == skuId, ct);
        var row = await db.ProductSkuVendors.SingleOrDefaultAsync(x => x.ProductSkuId == skuId && x.VendorId == vendorId, ct);
        if (existingId.HasValue && (row == null || row.Id != existingId.Value)) throw new InvalidOperationException("供應商關聯不存在或識別已變更。");
        if (!existingId.HasValue && row?.IsActive == true) throw new InvalidOperationException("同一品項已存在此供應商關聯。");
        var added = row == null;
        if ((added || row?.IsActive == false && active) && (!sku.IsActive || !sku.Product.IsActive))
            throw new InvalidOperationException("請先啟用產品與品項，才能新增或重新啟用關聯。");
        var maintainingExisting = row != null && (row.IsActive || !active);
        if (!await db.Vendors.AnyAsync(x => x.Id == vendorId && (x.IsActive || maintainingExisting), ct))
            throw new InvalidOperationException("停用供應商不允許新增或重新啟用關聯。");
        var old = row == null ? null : new { row.VendorId, row.VendorProductCode, row.Remark, row.IsActive };
        row ??= new ProductSkuVendor { ProductSkuId = skuId, VendorId = vendorId, PurchaseUnitId = sku.PurchaseUnitId ?? sku.BaseUnitId, CreatedAt = DateTime.UtcNow };
        row.VendorProductCode = partNumber?.Trim(); row.Remark = remark?.Trim(); row.IsActive = active; row.UpdatedAt = DateTime.UtcNow;
        if (added) db.ProductSkuVendors.Add(row);
        await AuditAsync(added ? "VendorAdd" : old!.IsActive != active ? active ? "VendorEnable" : "VendorDisable" : "VendorUpdate",
            "ProductSku", skuId, actor, old, new { row.VendorId, row.VendorProductCode, row.Remark, row.IsActive }, null, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }

    public async Task<bool> HasHistoryAsync(int[] skuIds, CancellationToken ct) =>
        await db.InventoryBalances.AnyAsync(x => skuIds.Contains(x.ProductSkuId), ct) ||
        await db.InventoryTransactions.AnyAsync(x => skuIds.Contains(x.ProductSkuId), ct) ||
        await db.OpeningBalanceItems.AnyAsync(x => x.ProductSkuId.HasValue && skuIds.Contains(x.ProductSkuId.Value), ct);

    public async Task<bool> HasPendingAsync(int[] skuIds, CancellationToken ct)
    {
        // Receiving and acceptance belong to the PO lifecycle; only its terminal statuses release the reference.
        if (await (from line in db.PurchaseOrderItems join order in db.PurchaseOrders on line.PurchaseOrderId equals order.Id
            where line.IsActive && line.ProductSkuId.HasValue && skuIds.Contains(line.ProductSkuId.Value)
                && order.Status != PurchaseOrderStatusCodes.Completed && order.Status != PurchaseOrderStatusCodes.Cancelled
            select line.Id).AnyAsync(ct)) return true;
        if (await (from line in db.PurchaseRequestItems join request in db.PurchaseRequests on line.PurchaseRequestId equals request.Id
            where line.IsActive && request.IsActive && line.ProductSkuId.HasValue && skuIds.Contains(line.ProductSkuId.Value)
                && request.Status != PurchaseRequestStatusCodes.Completed && request.Status != PurchaseRequestStatusCodes.Cancelled
            select line.Id).AnyAsync(ct)) return true;
        // Opening/receiving drafts retain SKU references until posting or cancellation.
        return await (from line in db.OpeningBalanceItems join batch in db.OpeningBalanceBatches on line.OpeningBalanceBatchId equals batch.Id
            where line.ProductSkuId.HasValue && skuIds.Contains(line.ProductSkuId.Value) && batch.PostedAt == null
            && batch.Status != "Cancelled" && line.Status != "Excluded" select line.Id).AnyAsync(ct);
    }

    public async Task ValidateProductAsync(Product p, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(p.ProductName)) throw new InvalidOperationException("請填寫產品名稱。");
        if (!await db.ProductCategories.AnyAsync(x => x.Id == p.ProductCategoryId && x.IsActive, ct) ||
            !await db.ProductTypes.AnyAsync(x => x.Id == p.ProductTypeId && x.IsActive, ct) ||
            !await db.Units.AnyAsync(x => x.Id == p.BaseUnitId && x.IsActive, ct) ||
            (p.ProductBrandId.HasValue && !await db.ProductBrands.AnyAsync(x => x.Id == p.ProductBrandId && x.IsActive, ct)))
            throw new InvalidOperationException("分類、類型、品牌或基本單位主檔無效。");
        await new ProductSkuNamingService(db).ValidateProductAsync(p, ct);
    }

    public async Task ChangeStatusAsync(int id, bool sku, bool active, string actor, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var productId = sku ? await db.LiveProductSkus.Where(x => x.Id == id).Select(x => x.ProductId).SingleAsync(ct) : id;
        var product = await db.LiveProducts.Include(x => x.Skus.Where(s => !s.IsDeleted)).SingleAsync(x => x.Id == productId, ct);
        var target = sku ? product.Skus.Single(x => x.Id == id) : null;
        var ids = sku ? new[] { id } : product.Skus.Select(x => x.Id).ToArray();
        var before = new { product.IsActive, Skus = product.Skus.Select(x => new { x.Id, x.IsActive }).ToArray() };
        if (!active)
        {
            if (target?.IsDefault == true) throw new InvalidOperationException("請先人工指定另一個預設 SKU。");
            if (await HasStockAsync(ids, ct)) throw new InvalidOperationException("仍有非零帳面庫存，無法停用。");
            if (await HasPendingAsync(ids, ct)) throw new InvalidOperationException("仍有未完成業務單據，無法停用。");
        }
        else
        {
            await ValidateProductAsync(product, ct);
            await ValidateAttributeIntegrityAsync(product, target?.Id, ct);
            var inactiveAttributes = await (from relation in db.ProductAttributeValues join master in db.ProductAttributes
                on relation.ProductAttributeId equals master.Id where relation.ProductId == product.Id && !master.IsActive select relation.Id).AnyAsync(ct);
            if (inactiveAttributes) throw new InvalidOperationException("規格包含停用屬性，請先修正主檔關聯。");
            if (product.Skus.GroupBy(x => x.SkuName?.Trim(), StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
                throw new InvalidOperationException("同一產品已有相同 SKU 名稱。");
            if (product.Skus.Any(x => x.BaseUnitId != product.BaseUnitId || string.IsNullOrWhiteSpace(x.SkuName)))
                throw new InvalidOperationException("旗下 SKU 名稱或基本單位不完整，請先修正。");
            if (product.Skus.Count > 0 && product.Skus.Count(x => x.IsDefault) != 1)
                throw new InvalidOperationException("請先修正產品的唯一預設 SKU。");
            if (sku && !product.IsActive) throw new InvalidOperationException("請先啟用所屬產品。");
            if (target != null)
            {
                if (target.BaseUnitId != product.BaseUnitId) throw new InvalidOperationException("品項基本單位與產品不一致。");
                if (string.IsNullOrWhiteSpace(target.SkuName))
                    target.SkuName = await new ProductSkuNamingService(db).ResolveAsync(product, target.Id, null, false, ct);
                if (target.SkuName.Length > 200) throw new InvalidOperationException("SKU 名稱不可超過 200 字。");
                if (product.Skus.Count(x => x.IsDefault) != 1) throw new InvalidOperationException("請先修正產品預設 SKU。");
            }
        }
        if (target != null) { target.IsActive = active; target.UpdatedAt = DateTime.UtcNow; }
        else
        {
            product.IsActive = active; product.UpdatedAt = DateTime.UtcNow;
            if (!active) foreach (var child in product.Skus) { child.IsActive = false; child.UpdatedAt = DateTime.UtcNow; }
        }
        await AuditAsync(active ? "Enable" : "Disable", sku ? "ProductSku" : "Product", id, actor, before,
            new { product.IsActive, Skus = product.Skus.Select(x => new { x.Id, x.IsActive }).ToArray() }, null, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }

    public async Task SetDefaultAsync(int skuId, string actor, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var sku = await db.LiveProductSkus.Include(x => x.Product).SingleAsync(x => x.Id == skuId, ct);
        // Explicit default selection repairs incomplete masters without implicitly enabling a product/SKU.
        // An inactive default already exists after the specified Product-disable/enable lifecycle.
        var children = await db.LiveProductSkus.Where(x => x.ProductId == sku.ProductId).ToListAsync(ct);
        var old = children.Where(x => x.IsDefault).Select(x => x.Id).ToArray();
        foreach (var child in children) child.IsDefault = false;
        await db.SaveChangesAsync(ct); // Release the filtered unique index before assigning the new default.
        sku.IsDefault = true; sku.UpdatedAt = DateTime.UtcNow;
        await AuditAsync("SetDefault", "ProductSku", skuId, actor, old, new { skuId }, null, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }

    public async Task TransferAsync(int skuId, int targetId, string? reason, bool confirmCrossCategory, string actor, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) throw new InvalidOperationException("請填寫移轉原因（最多 500 字）。");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var sku = await db.LiveProductSkus.Include(x => x.Product).SingleAsync(x => x.Id == skuId, ct);
        var source = sku.Product;
        var target = await db.LiveProducts.SingleAsync(x => x.Id == targetId, ct);
        if (target.Id == source.Id || !target.IsActive) throw new InvalidOperationException("請選擇其他啟用中的產品。");
        if (sku.BaseUnitId != target.BaseUnitId) throw new InvalidOperationException(DifferentBaseUnit);
        await ValidateProductAsync(target, ct);
        await ValidateAttributeIntegrityAsync(target, skuId, ct);
        var cross = source.ProductTypeId != target.ProductTypeId || source.ProductCategoryId != target.ProductCategoryId;
        if (cross && !confirmCrossCategory) throw new InvalidOperationException("跨分類／類型移轉，請再次確認。");
        if (sku.IsDefault && await db.LiveProductSkus.AnyAsync(x => x.ProductId == source.Id && x.Id != skuId, ct))
            throw new InvalidOperationException("請先人工指定來源產品的另一個預設 SKU。");
        var targets = await db.LiveProductSkus.Where(x => x.ProductId == targetId).ToListAsync(ct);
        if (targets.Count > 0 && targets.Count(x => x.IsDefault) != 1) throw new InvalidOperationException("目標產品缺少唯一預設 SKU，請先人工修正。");
        var old = new { sku.Id, sku.ProductId, source.ProductCode, source.ProductName, sku.SkuCode, sku.SkuName, sku.IsDefault };
        sku.SkuCode = await ProductSkuCodeGenerator.NextAsync(db, targetId, ct);
        var namingInput = await new ProductSkuNamingService(db).InputAsync(target, skuId, ct);
        var chosenName = GTec.Domain.Products.SkuNameFormatter.Build(namingInput);
        var namingError = GTec.Domain.Products.SkuNameFormatter.Validate(chosenName, namingInput);
        if (namingError != null) throw new InvalidOperationException(namingError);
        if (await db.ProductSkus.AnyAsync(x => x.ProductId == targetId && x.SkuName == chosenName, ct))
            throw new InvalidOperationException("目標產品已有相同 SKU 名稱（含已刪除品項）。");
        sku.SkuName = chosenName; sku.ProductId = targetId; sku.Product = target; sku.IsDefault = targets.Count == 0; sku.UpdatedAt = DateTime.UtcNow;
        var attributes = await db.ProductAttributeValues.Where(x => x.ProductSkuId == skuId).ToListAsync(ct);
        foreach (var attribute in attributes) attribute.ProductId = targetId;
        if (!await db.LiveProductSkus.AnyAsync(x => x.ProductId == source.Id && x.Id != skuId, ct))
        {
            var wasActive = source.IsActive; source.IsActive = false; source.UpdatedAt = DateTime.UtcNow;
            if (wasActive) await AuditAsync("Disable", "Product", source.Id, actor, new { IsActive = true }, new { IsActive = false }, "Last SKU transferred", ct);
        }
        await AuditAsync("Transfer", "ProductSku", skuId, actor, old,
            new { sku.Id, sku.ProductId, target.ProductCode, target.ProductName, sku.SkuCode, sku.SkuName, sku.IsDefault, CrossCategoryType = cross }, reason, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }

    public async Task AuditAsync(string action, string type, int id, string actor, object? old, object? current, string? reason, CancellationToken ct)
    {
        var sku = type == "ProductSku" ? await db.ProductSkus.FindAsync([id], ct) : null;
        var product = type == "Product" ? await db.Products.FindAsync([id], ct) : null;
        var oldJson = JsonSerializer.SerializeToElement(old);
        var newJson = JsonSerializer.SerializeToElement(current);
        var fields = new HashSet<string>();
        if (oldJson.ValueKind == JsonValueKind.Object) foreach (var field in oldJson.EnumerateObject()) fields.Add(field.Name);
        if (newJson.ValueKind == JsonValueKind.Object) foreach (var field in newJson.EnumerateObject()) fields.Add(field.Name);
        await audit.AddPendingAsync(new AuditLogCreateDto { Action = action, TargetType = type, TargetId = id.ToString(), ActorUserId = actor,
            TargetCode = sku?.SkuCode ?? product?.ProductCode, TargetName = sku?.SkuName ?? product?.ProductName,
            Summary = $"{type} {action}", OldValuesJson = JsonSerializer.Serialize(old), NewValuesJson = JsonSerializer.Serialize(current),
            ChangedFieldsJson = JsonSerializer.Serialize(fields.Where(field =>
                !(oldJson.ValueKind == JsonValueKind.Object && oldJson.TryGetProperty(field, out var oldValue) &&
                  newJson.ValueKind == JsonValueKind.Object && newJson.TryGetProperty(field, out var newValue) && oldValue.GetRawText() == newValue.GetRawText()))),
            Remark = reason }, ct);
    }
}

public sealed class ProductSkuValidationException(string field, string message) : InvalidOperationException(message)
{
    public string Field { get; } = field;
}
