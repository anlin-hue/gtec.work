using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Data;
using GTec.Application.Common.Authorization;
using GTec.Application.Common.Models;
using GTec.Application.Procurement.PR;
using GTec.Application.Procurement.PR.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GTec.Infrastructure.Services.Procurement.PR
{
    public class PurchaseRequestService : IPurchaseRequestService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<PurchaseRequestService> _logger;

        public PurchaseRequestService(
            ApplicationDbContext db,
            ILogger<PurchaseRequestService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public Task<PagedResult<PurchaseRequestListItemDto>> GetListAsync(
            PurchaseRequestListFilterDto filter,
            string currentUserId,
            CancellationToken cancellationToken = default)
        {
            return GetListAsync(
                filter,
                currentUserId,
                new ProjectDataAccessContext { UserId = currentUserId, HasGlobalAccess = true },
                cancellationToken);
        }

        public async Task<PagedResult<PurchaseRequestListItemDto>> GetListAsync(
            PurchaseRequestListFilterDto filter,
            string currentUserId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default)
        {
            filter ??= new PurchaseRequestListFilterDto();
            access ??= new ProjectDataAccessContext { UserId = currentUserId };

            var query = ApplyDataAccess(
                _db.PurchaseRequests.AsNoTracking().Where(x => x.IsActive),
                access,
                currentUserId);

            if (filter.ProjectId.HasValue)
            {
                query = query.Where(x => x.ProjectId == filter.ProjectId.Value);
            }

            if (filter.RequestDateFrom.HasValue)
            {
                query = query.Where(x => x.RequestDate >= filter.RequestDateFrom.Value);
            }

            if (filter.RequestDateTo.HasValue)
            {
                query = query.Where(x => x.RequestDate <= filter.RequestDateTo.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                query = query.Where(x => x.Status == filter.Status);
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.RequestNo.Contains(keyword) ||
                    (x.Description != null && x.Description.Contains(keyword)) ||
                    (x.Remark != null && x.Remark.Contains(keyword)));
            }

            var pageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            var pageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var totalCount = await query.CountAsync(cancellationToken);

            var basePageQuery = query
                .OrderByDescending(x => x.RequestDate)
                .ThenByDescending(x => x.Id)
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize);

            var list = await (
                from pr in basePageQuery
                join project in _db.Projects.AsNoTracking()
                    on pr.ProjectId equals (int?)project.Id into projectJoin
                from project in projectJoin.DefaultIfEmpty()
                join user in _db.Users.AsNoTracking()
                    on pr.RequesterId equals user.Id into userJoin
                from user in userJoin.DefaultIfEmpty()
                join profile in _db.UserProfiles.AsNoTracking()
                    on pr.RequesterId equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in _db.Employees.AsNoTracking()
                    on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                select new { pr, project, user, profile, employee }
            ).ToListAsync(cancellationToken);

            var items = list.Select(x => new PurchaseRequestListItemDto
            {
                Id = x.pr.Id,
                PRNumber = x.pr.RequestNo,
                RequestDate = x.pr.RequestDate,
                ProjectId = x.pr.ProjectId,
                ProjectCode = x.project?.ProjectNo ?? x.pr.AccountingCode ?? string.Empty,
                ProjectName = x.project?.ProjectNameCN ?? x.pr.AccountingName ?? string.Empty,
                CompanyName = string.Empty,
                RequestedByUserId = x.pr.RequesterId,
                RequestedByUserName = x.employee?.DisplayName ?? x.profile?.DisplayNameOverride ?? x.user?.UserName ?? x.user?.Email ?? string.Empty,
                CanEdit = (IsSameUserId(x.pr.RequesterId, currentUserId) || access.CanViewOtherUsersDrafts) && PurchaseRequestStatusCodes.IsEditableByOwner(x.pr.Status),
                Status = x.pr.Status,
                StatusDisplayName = MapStatusDisplayName(x.pr.Status),
                TotalAmount = x.pr.TotalAmount
            }).ToList();

            return new PagedResult<PurchaseRequestListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = pageIndex,
                PageSize = pageSize
            };
        }

        public Task<PurchaseRequestDto?> GetByIdAsync(
            int id,
            string currentUserId,
            CancellationToken cancellationToken = default)
        {
            return GetByIdAsync(
                id,
                currentUserId,
                new ProjectDataAccessContext { UserId = currentUserId, HasGlobalAccess = true },
                cancellationToken);
        }

        public async Task<PurchaseRequestDto?> GetByIdAsync(
            int id,
            string currentUserId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default)
        {
            return await BuildDtoAsync(id, currentUserId, access, cancellationToken);
        }

        public async Task<PurchaseRequestDto> CreateHeaderDraftAsync(
            PurchaseRequestCreateDto dto,
            string currentUserId,
            CancellationToken cancellationToken = default)
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));

            var accounting = await ResolveAccountingAsync(dto, cancellationToken);
            ValidateAccounting(accounting);
            var requestDate = dto.RequestDate == default ? DateTime.Today : dto.RequestDate.Date;
            var numberingCode = NormalizeRequestNumberAccountingCode(accounting.TypeCode, accounting.Code);

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var requestNo = await GenerateRequestNoAsync(numberingCode, requestDate, cancellationToken);

            var pr = new PurchaseRequest
            {
                RequestNo = requestNo,
                ProjectId = accounting.ProjectId,
                RequesterId = currentUserId,
                DepartmentId = dto.DepartmentId,
                AccountingTypeCode = accounting.TypeCode,
                AccountingSourceCode = accounting.SourceCode,
                AccountingDepartmentId = accounting.DepartmentId,
                AccountingCode = accounting.Code,
                AccountingName = accounting.Name,
                RequestDate = requestDate,
                CurrencyCode = string.IsNullOrWhiteSpace(dto.CurrencyCode) ? "TWD" : dto.CurrencyCode!,
                Description = dto.Description,
                Priority = dto.Priority,
                RequestCategoryCode = string.IsNullOrWhiteSpace(dto.RequestCategoryCode) ? "OTHER" : dto.RequestCategoryCode,
                BudgetAmount = dto.BudgetAmount,
                RequiredDate = dto.RequiredDate,
                DeliveryLocationCode = dto.DeliveryLocationCode,
                DeliveryLocation = dto.DeliveryLocation,
                Remark = dto.Remark,
                TotalAmount = 0m,
                Status = PurchaseRequestStatusCodes.Draft,
                IsActive = true,
                CreatedById = currentUserId,
                CreatedAt = DateTime.UtcNow
            };

            _db.PurchaseRequests.Add(pr);
            await _db.SaveChangesAsync(cancellationToken);

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = string.Empty,
                NewStatus = PurchaseRequestStatusCodes.Draft,
                Action = "CreateDraft",
                StepName = "申請人",
                ChangedById = currentUserId,
                ChangedAt = DateTime.UtcNow,
                Remark = "開始新增明細／建議廠商，自動建立草稿"
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (await BuildDtoAsync(pr.Id, cancellationToken))!;
        }

        public async Task<PurchaseRequestDto> CreateDraftAsync(
            PurchaseRequestCreateDto dto,
            string currentUserId,
            CancellationToken cancellationToken = default)
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));

            var validItems = FilterValidItems(dto.Items);
            if (validItems.Count == 0) throw new InvalidOperationException("至少需輸入一筆有效的採購明細。");
            ValidateItems(validItems);

            var accounting = await ResolveAccountingAsync(dto, cancellationToken);
            ValidateAccounting(accounting);
            var requestDate = dto.RequestDate == default ? DateTime.Today : dto.RequestDate.Date;
            var numberingCode = NormalizeRequestNumberAccountingCode(accounting.TypeCode, accounting.Code);

            // 自動取號與新增必須位於同一個 Serializable Transaction，避免多人同時新增取得相同序號。
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var skuIds = validItems.Select(x => x.ProductSkuId).OfType<int>().Distinct().ToArray();
            if (await _db.SelectableProductSkus.CountAsync(x => skuIds.Contains(x.Id), cancellationToken) != skuIds.Length)
                throw new InvalidOperationException("請購含已刪除、停用或不存在的品項。");
            var requestNo = await GenerateRequestNoAsync(numberingCode, requestDate, cancellationToken);

            var pr = new PurchaseRequest
            {
                RequestNo = requestNo,
                ProjectId = accounting.ProjectId,
                RequesterId = currentUserId,
                DepartmentId = dto.DepartmentId,
                AccountingTypeCode = accounting.TypeCode,
                AccountingSourceCode = accounting.SourceCode,
                AccountingDepartmentId = accounting.DepartmentId,
                AccountingCode = accounting.Code,
                AccountingName = accounting.Name,
                RequestDate = requestDate,
                CurrencyCode = string.IsNullOrWhiteSpace(dto.CurrencyCode) ? "TWD" : dto.CurrencyCode!,
                Description = dto.Description,
                Priority = dto.Priority,
                RequestCategoryCode = string.IsNullOrWhiteSpace(dto.RequestCategoryCode) ? "OTHER" : dto.RequestCategoryCode,
                BudgetAmount = dto.BudgetAmount,
                RequiredDate = dto.RequiredDate,
                DeliveryLocationCode = dto.DeliveryLocationCode,
                DeliveryLocation = dto.DeliveryLocation,
                Remark = dto.Remark,
                Status = PurchaseRequestStatusCodes.Draft,
                IsActive = true,
                CreatedById = currentUserId,
                CreatedAt = DateTime.UtcNow
            };

            _db.PurchaseRequests.Add(pr);
            await _db.SaveChangesAsync(cancellationToken);

            var totalAmount = 0m;
            var lineNoSeed = 10;

            foreach (var item in validItems)
            {
                var lineNo = item.LineNo ?? lineNoSeed;

                var entityItem = new PurchaseRequestItem
                {
                    PurchaseRequestId = pr.Id,
                    LineNo = lineNo,
                    ProductSkuId = item.ProductSkuId,
                    Description = item.Description,
                    Spec = item.Spec,
                    UnitId = item.UnitId,
                    Unit = item.Unit,
                    Quantity = item.Quantity ?? 0m,
                    UnitPrice = item.UnitPrice,
                    Amount = item.UnitPrice.HasValue && item.Quantity.HasValue
                        ? item.UnitPrice.Value * item.Quantity.Value
                        : (decimal?)null,
                    BudgetAmount = item.BudgetAmount,
                    RequiredDate = item.RequiredDate,
                    DeliveryLocationCode = item.DeliveryLocationCode,
                    DeliveryLocation = item.DeliveryLocation,
                    Remark = item.Remark,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                if (entityItem.Amount.HasValue)
                {
                    totalAmount += entityItem.Amount.Value;
                }

                lineNoSeed = lineNo + 10;
                _db.PurchaseRequestItems.Add(entityItem);
            }

            pr.TotalAmount = totalAmount;
            await ReplaceSuggestedVendorsAsync(pr.Id, dto.SuggestedVendors, cancellationToken);

            // 寫入狀態日誌
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = string.Empty,
                NewStatus = PurchaseRequestStatusCodes.Draft,
                Action = "CreateDraft",
                StepName = "申請人",
                ChangedById = currentUserId,
                ChangedAt = DateTime.UtcNow,
                Remark = "建立草稿"
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (await BuildDtoAsync(pr.Id, cancellationToken))!;
        }

        public async Task<PurchaseRequestDto> UpdateDraftAsync(
            int id,
            PurchaseRequestCreateDto dto,
            string currentUserId,
            bool allowOwnerOverride = false,
            CancellationToken cancellationToken = default)
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));

            var pr = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (pr == null) throw new KeyNotFoundException("找不到指定的採購申請單。");

            if (!allowOwnerOverride && !string.Equals(pr.RequesterId?.Trim(), currentUserId?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("只有填單本人可以修改草稿；系統管理員可依管理權限代為處理。");
            }

            if (!PurchaseRequestStatusCodes.IsEditableByOwner(pr.Status))
            {
                throw new InvalidOperationException("只有草稿或退回狀態可以修改。");
            }

            // 939：RequestNo 產生後即鎖定費用歸屬，避免文件編號中的成本中心／專案編號與資料主檔脫鉤。
            // Controller 已做 UI/POST 防呆，Service 再做最後一道資料一致性保護。
            if (string.IsNullOrWhiteSpace(pr.RequestNo))
            {
                var accounting = await ResolveAccountingAsync(dto, cancellationToken);
                ValidateAccounting(accounting);
                pr.ProjectId = accounting.ProjectId;
                pr.AccountingTypeCode = accounting.TypeCode;
                pr.AccountingSourceCode = accounting.SourceCode;
                pr.AccountingDepartmentId = accounting.DepartmentId;
                pr.AccountingCode = accounting.Code;
                pr.AccountingName = accounting.Name;
            }

            pr.DepartmentId = dto.DepartmentId;
            pr.RequestDate = dto.RequestDate == default ? pr.RequestDate : dto.RequestDate;
            pr.RequiredDate = dto.RequiredDate;
            pr.DeliveryLocationCode = dto.DeliveryLocationCode;
            pr.DeliveryLocation = dto.DeliveryLocation;
            pr.RequestCategoryCode = string.IsNullOrWhiteSpace(dto.RequestCategoryCode) ? "OTHER" : dto.RequestCategoryCode;
            pr.BudgetAmount = dto.BudgetAmount;
            pr.CurrencyCode = string.IsNullOrWhiteSpace(dto.CurrencyCode) ? pr.CurrencyCode : dto.CurrencyCode!;
            pr.Description = dto.Description;
            pr.Priority = dto.Priority;
            pr.Remark = dto.Remark;
            pr.UpdatedById = currentUserId;
            pr.UpdatedAt = DateTime.UtcNow;

            // 828：明細與建議廠商改為即時 CRUD。
            // 更新草稿時僅更新表頭，不再刪除／重建子資料，避免覆蓋已即時儲存的明細。
            pr.TotalAmount = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == pr.Id && x.IsActive)
                .SumAsync(x => x.Amount ?? 0m, cancellationToken);

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = pr.Status,
                NewStatus = pr.Status,
                Action = PurchaseRequestStatusCodes.IsReturned(pr.Status) ? "UpdateReturned" : "UpdateDraft",
                StepName = "申請人",
                ChangedById = currentUserId,
                ChangedAt = DateTime.UtcNow,
                Remark = PurchaseRequestStatusCodes.IsReturned(pr.Status)
                    ? "申請人修改退回的請採購單"
                    : "更新草稿"
            });

            await _db.SaveChangesAsync(cancellationToken);
            return (await BuildDtoAsync(pr.Id, cancellationToken))!;
        }

        public async Task SubmitAsync(int id, string currentUserId, bool allowOwnerOverride = false, CancellationToken cancellationToken = default)
        {
            var pr = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (pr == null) throw new KeyNotFoundException("找不到指定的採購申請單。");
            if (!allowOwnerOverride && !string.Equals(pr.RequesterId?.Trim(), currentUserId?.Trim(), StringComparison.OrdinalIgnoreCase)) throw new UnauthorizedAccessException("只有填單本人可以送審草稿；系統管理員可依管理權限代為處理。");

            if (!PurchaseRequestStatusCodes.IsEditableByOwner(pr.Status))
                throw new InvalidOperationException("目前狀態不可送審。");

            if (!pr.DepartmentId.HasValue)
                throw new InvalidOperationException("請先選擇請購單位，再送出紙本簽核。");
            if (!pr.RequiredDate.HasValue)
                throw new InvalidOperationException("請先選擇需求日期，再送出紙本簽核。");
            if (string.IsNullOrWhiteSpace(pr.DeliveryLocationCode))
                throw new InvalidOperationException("請先選擇交貨地點，再送出紙本簽核。");
            if (string.IsNullOrWhiteSpace(pr.CurrencyCode))
                throw new InvalidOperationException("請先選擇幣別，再送出紙本簽核。");
            if (pr.AccountingTypeCode == "PROJECT" && !pr.ProjectId.HasValue)
                throw new InvalidOperationException("請先選擇費用歸屬專案，再送出紙本簽核。");
            if (pr.AccountingTypeCode == "COST_CENTER"
                && (string.IsNullOrWhiteSpace(pr.AccountingCode) || string.IsNullOrWhiteSpace(pr.AccountingName)))
                throw new InvalidOperationException("請先選擇成本中心，再送出紙本簽核。");
            if (string.IsNullOrWhiteSpace(pr.AccountingTypeCode)
                || string.IsNullOrWhiteSpace(pr.AccountingCode)
                || string.IsNullOrWhiteSpace(pr.AccountingName))
                throw new InvalidOperationException("請先完成費用歸屬設定，再送出紙本簽核。");

            var submitItems = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == pr.Id && x.IsActive)
                .OrderBy(x => x.LineNo)
                .Select(x => new { x.Description, x.Quantity })
                .ToListAsync(cancellationToken);
            if (submitItems.Count == 0)
                throw new InvalidOperationException("沒有明細資料，不可送審。");
            for (var i = 0; i < submitItems.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(submitItems[i].Description))
                    throw new InvalidOperationException($"第 {i + 1} 筆明細缺少品名，不可送審。");
                if (submitItems[i].Quantity <= 0)
                    throw new InvalidOperationException($"第 {i + 1} 筆明細數量必須大於 0，才可送審。");
            }

            var oldStatus = pr.Status;
            pr.Status = PurchaseRequestStatusCodes.Submitted;
            pr.UpdatedById = currentUserId;
            pr.UpdatedAt = DateTime.UtcNow;

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = oldStatus,
                NewStatus = pr.Status,
                Action = PurchaseRequestStatusCodes.IsReturned(oldStatus) ? "Resubmit" : "Submit",
                StepName = "申請人",
                ChangedById = currentUserId,
                ChangedAt = DateTime.UtcNow,
                Remark = PurchaseRequestStatusCodes.IsReturned(oldStatus) ? "申請人修改後重新送出紙本簽核" : "申請人送出紙本簽核"
            });

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task ConfirmPaperApprovalAsync(int id, string currentUserId, string? comment, CancellationToken cancellationToken = default)
        {
            var pr = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (pr == null) throw new KeyNotFoundException("找不到指定的採購申請單。");

            if (!PurchaseRequestStatusCodes.IsSubmitted(pr.Status)) throw new InvalidOperationException("只有紙本簽核中的請採購單可以確認紙本簽核完成。");

            var oldStatus = pr.Status;
            pr.Status = PurchaseRequestStatusCodes.Approved;
            pr.PaperApprovedAt = DateTime.UtcNow;
            pr.PaperApprovedBy = currentUserId;
            pr.UpdatedById = currentUserId;
            pr.UpdatedAt = DateTime.UtcNow;

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = oldStatus,
                NewStatus = pr.Status,
                Action = "ConfirmPaperApproval",
                StepName = "紙本簽核",
                ChangedById = currentUserId,
                ChangedAt = DateTime.UtcNow,
                Remark = string.IsNullOrWhiteSpace(comment) ? "確認紙本簽核完成，等待採購人員接手" : comment
            });

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task ReturnPaperApprovalAsync(int id, string currentUserId, string reason, CancellationToken cancellationToken = default)
        {
            var pr = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (pr == null) throw new KeyNotFoundException("找不到指定的採購申請單。");

            if (!PurchaseRequestStatusCodes.IsSubmitted(pr.Status)) throw new InvalidOperationException("只有紙本簽核中的請採購單可以退回申請人。");

            var oldStatus = pr.Status;
            pr.Status = PurchaseRequestStatusCodes.Rejected;
            pr.UpdatedById = currentUserId;
            pr.UpdatedAt = DateTime.UtcNow;

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = oldStatus,
                NewStatus = pr.Status,
                Action = "ReturnPaperApproval",
                StepName = "紙本簽核",
                ChangedById = currentUserId,
                ChangedAt = DateTime.UtcNow,
                Remark = string.IsNullOrWhiteSpace(reason) ? "紙本簽核退回申請人" : reason
            });

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task CancelAsync(int id, string currentUserId, string? reason, CancellationToken cancellationToken = default)
        {
            var pr = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (pr == null) throw new KeyNotFoundException("找不到指定的採購申請單。");

            if (!PurchaseRequestStatusCodes.IsDraft(pr.Status) && !PurchaseRequestStatusCodes.IsSubmitted(pr.Status))
                throw new InvalidOperationException("只有草稿或已送審狀態可以作廢。");

            var oldStatus = pr.Status;
            pr.Status = PurchaseRequestStatusCodes.Cancelled;
            pr.UpdatedById = currentUserId;
            pr.UpdatedAt = DateTime.UtcNow;

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = oldStatus,
                NewStatus = pr.Status,
                Action = "Cancel",
                StepName = "請採購單",
                ChangedById = currentUserId,
                ChangedAt = DateTime.UtcNow,
                Remark = string.IsNullOrWhiteSpace(reason) ? "作廢" : reason
            });

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<ProcurementStartResultDto> AcceptProcurementAsync(
            int id,
            string currentUserId,
            CancellationToken cancellationToken = default)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

            var pr = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (pr == null) throw new KeyNotFoundException("找不到指定的請採購單。");

            var existing = await _db.ProcurementCases.AsNoTracking()
                .FirstOrDefaultAsync(x => x.PurchaseRequestId == id && x.IsActive, cancellationToken);
            if (existing != null)
            {
                if (!PurchaseRequestStatusCodes.IsProcurementStarted(pr.Status))
                {
                    pr.Status = PurchaseRequestStatusCodes.ProcurementStarted;
                    pr.UpdatedById = currentUserId;
                    pr.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(cancellationToken);
                }

                await tx.CommitAsync(cancellationToken);
                return new ProcurementStartResultDto
                {
                    ProcurementCaseId = existing.Id,
                    ProcurementNo = existing.ProcurementNo
                };
            }

            if (!PurchaseRequestStatusCodes.IsApproved(pr.Status))
                throw new InvalidOperationException("只有紙本已核准、等待採購接手的請採購單可以接手採購。");

            var now = DateTime.UtcNow;
            var procurementCase = new ProcurementCase
            {
                ProcurementNo = BuildProcurementCaseNo(pr.RequestDate, pr.RequestNo),
                PurchaseRequestId = pr.Id,
                Status = "PROCUREMENT_OPEN",
                BuyerUserId = currentUserId,
                StartedAt = now,
                StartedByUserId = currentUserId,
                IsActive = true,
                CreatedAt = now
            };
            _db.ProcurementCases.Add(procurementCase);

            var oldStatus = pr.Status;
            pr.Status = PurchaseRequestStatusCodes.ProcurementStarted;
            pr.UpdatedById = currentUserId;
            pr.UpdatedAt = now;

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PR",
                DocId = pr.Id,
                OldStatus = oldStatus,
                NewStatus = pr.Status,
                Action = "AcceptProcurement",
                StepName = "採購",
                ChangedById = currentUserId,
                ChangedAt = now,
                Remark = $"採購人員接手：{procurementCase.ProcurementNo}"
            });

            await _db.SaveChangesAsync(cancellationToken);

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE",
                DocId = procurementCase.Id,
                OldStatus = string.Empty,
                NewStatus = procurementCase.Status,
                Action = "AcceptProcurement",
                StepName = "採購接手",
                ChangedById = currentUserId,
                ChangedAt = now,
                Remark = $"由請採購單 {pr.RequestNo} 建立採購案件"
            });
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return new ProcurementStartResultDto
            {
                ProcurementCaseId = procurementCase.Id,
                ProcurementNo = procurementCase.ProcurementNo
            };
        }

        private static List<PurchaseRequestCreateItemDto> FilterValidItems(IEnumerable<PurchaseRequestCreateItemDto>? items)
        {
            return (items ?? new List<PurchaseRequestCreateItemDto>())
                .Where(x => x != null && (!string.IsNullOrWhiteSpace(x.Description) || x.ProductSkuId.HasValue || (x.Quantity.HasValue && x.Quantity.Value > 0)))
                .ToList();
        }

        private static void ValidateItems(IReadOnlyList<PurchaseRequestCreateItemDto> items)
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (string.IsNullOrWhiteSpace(item.Description))
                {
                    throw new InvalidOperationException($"第 {i + 1} 筆明細：請輸入品名。");
                }

                if (!item.Quantity.HasValue || item.Quantity.Value <= 0)
                {
                    throw new InvalidOperationException($"第 {i + 1} 筆明細：數量必須大於 0。");
                }

                if (item.UnitPrice.HasValue && item.UnitPrice.Value < 0)
                {
                    throw new InvalidOperationException($"第 {i + 1} 筆明細：預估單價不可小於 0。");
                }

                if (item.BudgetAmount.HasValue && item.BudgetAmount.Value < 0)
                {
                    throw new InvalidOperationException($"第 {i + 1} 筆明細：預算金額不可小於 0。");
                }
            }
        }

        private static void ValidateAccounting(
            (string? TypeCode, string? SourceCode, int? ProjectId, int? DepartmentId, string? Code, string? Name) accounting)
        {
            if (accounting.TypeCode == "PROJECT" && !accounting.ProjectId.HasValue)
            {
                throw new InvalidOperationException("請重新選擇費用歸屬專案。");
            }

            if (accounting.TypeCode == "COST_CENTER"
                && (string.IsNullOrWhiteSpace(accounting.Code) || string.IsNullOrWhiteSpace(accounting.Name)))
            {
                throw new InvalidOperationException("請重新選擇成本中心。");
            }

            if (string.IsNullOrWhiteSpace(accounting.TypeCode)
                || string.IsNullOrWhiteSpace(accounting.Code)
                || string.IsNullOrWhiteSpace(accounting.Name))
            {
                throw new InvalidOperationException("請完成費用歸屬設定。");
            }
        }

        private async Task<string> GenerateRequestNoAsync(
            string accountingCode,
            DateTime requestDate,
            CancellationToken cancellationToken)
        {
            // PR 流水號為「全公司每日唯一流水號」，不依成本中心／專案分開重算。
            // 例如同日已有 PR-005260-20260812-106，下一張即使是 24J003 也必須為 ...-107。
            var dateToken = $"-{requestDate:yyyyMMdd}-";
            var dayRequestNos = await _db.PurchaseRequests
                .AsNoTracking()
                .Where(x => x.RequestNo.StartsWith("PR-") && x.RequestNo.Contains(dateToken))
                .Select(x => x.RequestNo)
                .ToListAsync(cancellationToken);

            var nextSequence = dayRequestNos
                .Select(x => x.LastIndexOf('-') >= 0 ? x[(x.LastIndexOf('-') + 1)..] : string.Empty)
                .Select(x => int.TryParse(x, out var sequence) ? sequence : 0)
                .DefaultIfEmpty(0)
                .Max() + 1;

            return $"PR-{accountingCode}-{requestDate:yyyyMMdd}-{nextSequence:000}";
        }

        private static string BuildProcurementCaseNo(DateTime requestDate, string requestNo)
        {
            var separatorIndex = requestNo.LastIndexOf('-');
            if (separatorIndex < 0 || separatorIndex == requestNo.Length - 1)
                throw new InvalidOperationException("請採購單編號格式錯誤，無法產生採購案件編號。");

            var sequenceText = requestNo[(separatorIndex + 1)..];
            if (!int.TryParse(sequenceText, out var sequence))
                throw new InvalidOperationException("請採購單流水號格式錯誤，無法產生採購案件編號。");

            return $"NO{requestDate:yyMMdd}{sequence:000}";
        }

        private static string NormalizeRequestNumberAccountingCode(string? accountingTypeCode, string? accountingCode)
        {
            var typeCode = NormalizeAccountingType(accountingTypeCode);
            var code = NormalizeText(accountingCode)?.ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(code))
            {
                throw new InvalidOperationException("新增請採購單前，請先選擇成本中心或專案。");
            }

            if (typeCode == "COST_CENTER")
            {
                if (code.Length > 6)
                {
                    throw new InvalidOperationException("成本中心代碼不可超過 6 碼。");
                }

                return code.PadLeft(6, '0');
            }

            if (typeCode == "PROJECT")
            {
                if (code.Length != 6)
                {
                    throw new InvalidOperationException("專案編號必須為 6 碼，才能自動產生請採購編號。");
                }

                return code;
            }

            throw new InvalidOperationException("請先選擇正確的歸帳類型。");
        }

        private Task<PurchaseRequestDto?> BuildDtoAsync(int id, CancellationToken cancellationToken)
        {
            return BuildDtoAsync(
                id,
                string.Empty,
                new ProjectDataAccessContext
                {
                    HasGlobalAccess = true,
                    CanViewOtherUsersDrafts = true
                },
                cancellationToken);
        }

        private async Task<PurchaseRequestDto?> BuildDtoAsync(
            int id,
            string currentUserId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken)
        {
            access ??= new ProjectDataAccessContext { UserId = currentUserId };
            var accessibleRequests = ApplyDataAccess(
                _db.PurchaseRequests.AsNoTracking().Where(x => x.IsActive),
                access,
                currentUserId);

            var headerQuery =
                from pr in accessibleRequests
                where pr.Id == id
                join project in _db.Projects.AsNoTracking() on pr.ProjectId equals (int?)project.Id into projectJoin
                from project in projectJoin.DefaultIfEmpty()
                join user in _db.Users.AsNoTracking() on pr.RequesterId equals user.Id into userJoin
                from user in userJoin.DefaultIfEmpty()
                join profile in _db.UserProfiles.AsNoTracking() on pr.RequesterId equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                join department in _db.Departments.AsNoTracking() on pr.DepartmentId equals department.Id into departmentJoin
                from department in departmentJoin.DefaultIfEmpty()
                select new { pr, project, user, profile, employee, department };

            var header = await headerQuery.FirstOrDefaultAsync(cancellationToken);
            if (header == null) return null;

            // *** 關鍵修正：加入 Unit 表的關聯查詢 ***
            var itemsQuery =
                from item in _db.PurchaseRequestItems.AsNoTracking()
                where item.PurchaseRequestId == header.pr.Id && item.IsActive

                // 關聯品項 SKU 與品項主檔
                join sku in _db.ProductSkus.AsNoTracking()
                    on item.ProductSkuId equals sku.Id into skuJoin
                from sku in skuJoin.DefaultIfEmpty()
                join product in _db.Products.AsNoTracking()
                    on sku.ProductId equals product.Id into productJoin
                from product in productJoin.DefaultIfEmpty()
                join unit in _db.Units.AsNoTracking()
                    on sku.BaseUnitId equals unit.Id into unitJoin
                from skuUnit in unitJoin.DefaultIfEmpty()

                orderby item.LineNo
                select new PurchaseRequestItemDto
                {
                    Id = item.Id,
                    PurchaseRequestId = item.PurchaseRequestId,
                    LineNo = item.LineNo,
                    ProductSkuId = item.ProductSkuId,
                    MaterialCode = sku != null ? sku.SkuCode : string.Empty,
                    MaterialName = product != null ? product.ProductName : string.Empty,
                    Description = item.Description,
                    // 優先使用明細規格，沒有則使用品項規格摘要
                    Spec = item.Spec ?? (product != null ? product.SpecificationSummary : null),
                    // 優先使用明細單位，沒有則使用 SKU 基本單位
                    UnitId = item.UnitId,
                    Unit = item.Unit ?? (skuUnit != null ? skuUnit.UnitName : null),
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    Amount = item.Amount,
                    BudgetAmount = item.BudgetAmount,
                    RequiredDate = item.RequiredDate,
                    DeliveryLocationCode = item.DeliveryLocationCode,
                    DeliveryLocation = item.DeliveryLocation,
                    Remark = item.Remark
                };

            var itemList = await itemsQuery.ToListAsync(cancellationToken);

            var procurementCase = await _db.ProcurementCases.AsNoTracking()
                .FirstOrDefaultAsync(x => x.PurchaseRequestId == id && x.IsActive, cancellationToken);

            var suggestedVendors = await _db.PurchaseRequestSuggestedVendors.AsNoTracking()
                .Where(x => x.PurchaseRequestId == id && x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                .Take(3)
                .Select(x => new PurchaseRequestSuggestedVendorDto
                {
                    Id = x.Id, VendorId = x.VendorId, VendorNameSnapshot = x.VendorNameSnapshot,
                    VendorShortNameSnapshot = x.VendorShortNameSnapshot, ContactPerson = x.ContactPerson,
                    ContactPhone = x.ContactPhone, Quantity = x.Quantity, UnitPrice = x.UnitPrice,
                    Amount = x.Amount, Remark = x.Remark, IsPreferred = x.IsPreferred, SortOrder = x.SortOrder
                }).ToListAsync(cancellationToken);

            return new PurchaseRequestDto
            {
                Id = header.pr.Id,
                PRNumber = header.pr.RequestNo,
                RequestDate = header.pr.RequestDate,
                RequiredDate = header.pr.RequiredDate,
                DeliveryLocationCode = header.pr.DeliveryLocationCode,
                DeliveryLocation = header.pr.DeliveryLocation,
                DepartmentId = header.pr.DepartmentId,
                DepartmentName = header.department != null ? header.department.DepartmentName : null,
                RequestCategoryCode = header.pr.RequestCategoryCode,
                CompanyId = 0,
                CompanyName = string.Empty,
                ProjectId = header.pr.ProjectId,
                ProjectCode = header.project?.ProjectNo ?? header.pr.AccountingCode ?? string.Empty,
                ProjectName = header.project?.ProjectNameCN ?? header.pr.AccountingName ?? string.Empty,
                AccountingTypeCode = header.pr.AccountingTypeCode,
                AccountingSourceCode = header.pr.AccountingSourceCode,
                AccountingDepartmentId = header.pr.AccountingDepartmentId,
                AccountingCode = header.pr.AccountingCode,
                AccountingName = header.pr.AccountingName,
                RequestedByUserId = header.pr.RequesterId,
                RequestedByUserName = header.employee?.DisplayName ?? header.profile?.DisplayNameOverride ?? header.user?.UserName ?? header.user?.Email ?? string.Empty,
                Status = header.pr.Status,
                StatusDisplayName = MapStatusDisplayName(header.pr.Status),
                Priority = header.pr.Priority,
                CurrencyCode = header.pr.CurrencyCode,
                BudgetAmount = header.pr.BudgetAmount,
                TotalAmount = header.pr.TotalAmount,
                Description = header.pr.Description,
                Remark = header.pr.Remark,
                PaperApprovalNo = header.pr.PaperApprovalNo,
                PaperApprovedAt = header.pr.PaperApprovedAt,
                PaperApprovedBy = header.pr.PaperApprovedBy,
                ProcurementCaseId = procurementCase?.Id,
                ProcurementNo = procurementCase?.ProcurementNo,
                Items = itemList,
                SuggestedVendors = suggestedVendors
            };
        }


        private async Task ReplaceSuggestedVendorsAsync(int purchaseRequestId, IEnumerable<PurchaseRequestSuggestedVendorInputDto>? rows, CancellationToken cancellationToken)
        {
            var oldRows = await _db.PurchaseRequestSuggestedVendors.Where(x => x.PurchaseRequestId == purchaseRequestId).ToListAsync(cancellationToken);
            if (oldRows.Count > 0) _db.PurchaseRequestSuggestedVendors.RemoveRange(oldRows);
            await AddSuggestedVendorsAsync(purchaseRequestId, rows, cancellationToken);
        }

        private async Task AddSuggestedVendorsAsync(int purchaseRequestId, IEnumerable<PurchaseRequestSuggestedVendorInputDto>? rows, CancellationToken cancellationToken)
        {
            var input = (rows ?? Array.Empty<PurchaseRequestSuggestedVendorInputDto>())
                .Where(x => x != null && x.VendorId.HasValue && x.VendorId.Value > 0)
                .Take(4)
                .ToList();
            if (input.Count > 3) throw new InvalidOperationException("建議廠商最多只能加入三筆。");
            if (input.Count == 0) return;

            var ids = input.Select(x => x.VendorId!.Value).Distinct().ToList();
            var vendors = await _db.Vendors.AsNoTracking()
                .Where(x => ids.Contains(x.Id) && x.IsActive)
                .Select(x => new { x.Id, x.VendorName, x.ShortName })
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            if (vendors.Count != ids.Count) throw new InvalidOperationException("部分建議廠商不存在或已停用，請重新選取。");

            for (var i = 0; i < input.Count; i++)
            {
                var row = input[i];
                var vendor = vendors[row.VendorId!.Value];
                var quantity = row.Quantity;
                var unitPrice = row.UnitPrice;
                _db.PurchaseRequestSuggestedVendors.Add(new PurchaseRequestSuggestedVendor
                {
                    PurchaseRequestId = purchaseRequestId, VendorId = vendor.Id, VendorNameSnapshot = vendor.VendorName,
                    VendorShortNameSnapshot = vendor.ShortName, ContactPerson = NormalizeText(row.ContactPerson),
                    ContactPhone = NormalizeText(row.ContactPhone), Quantity = quantity, UnitPrice = unitPrice,
                    Amount = quantity.HasValue && unitPrice.HasValue ? quantity.Value * unitPrice.Value : row.Amount,
                    Remark = NormalizeText(row.Remark), IsPreferred = i == 0 || row.IsPreferred,
                    SortOrder = (i + 1) * 10, IsActive = true, CreatedAt = DateTime.UtcNow
                });
            }
        }

        private async Task<(string? TypeCode, string? SourceCode, int? ProjectId, int? DepartmentId, string? Code, string? Name)> ResolveAccountingAsync(
            PurchaseRequestCreateDto dto,
            CancellationToken cancellationToken)
        {
            var type = NormalizeAccountingType(dto.AccountingTypeCode);
            var source = NormalizeAccountingSource(dto.AccountingSourceCode);
            if (type == null) return (null, null, null, null, null, null);

            // 458 起費用歸屬只允許從主檔選取；保留來源欄位供既有資料相容。
            source = "SELECTED";
            if (source == "SELECTED" && type == "PROJECT" && dto.ProjectId.HasValue)
            {
                var project = await _db.Projects.AsNoTracking()
                    .Where(x => x.Id == dto.ProjectId.Value)
                    .Select(x => new { x.Id, x.ProjectNo, x.ProjectNameCN })
                    .FirstOrDefaultAsync(cancellationToken);
                if (project != null) return (type, source, project.Id, null, project.ProjectNo, project.ProjectNameCN);
            }

            if (source == "SELECTED" && type == "COST_CENTER" && dto.AccountingDepartmentId.HasValue)
            {
                // 組織表尚未定案前，DTO 的 AccountingDepartmentId 暫承接 cmn.CodeList(COST_CENTER).Id；
                // PurchaseRequest 實體不保存此暫存 Id，只保存 AccountingCode / AccountingName 快照。
                var costCenter = await _db.CommonCodes.AsNoTracking()
                    .Where(x => x.Id == dto.AccountingDepartmentId.Value && x.IsActive && x.CodeType == "COST_CENTER")
                    .Select(x => new { x.Code, x.Name })
                    .FirstOrDefaultAsync(cancellationToken);
                if (costCenter != null) return (type, source, null, null, costCenter.Code, costCenter.Name);
            }

            // 選取結果無效時不接受手動歸帳值，避免產生不存在的成本中心或專案編號。
            return (type, source, null, null, null, null);
        }

        private static string? NormalizeText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string? NormalizeAccountingType(string? value)
        {
            var normalized = NormalizeText(value)?.ToUpperInvariant();
            return normalized switch
            {
                "PROJECT" => "PROJECT",
                "COST_CENTER" => "COST_CENTER",
                // 相容 457 已建立的部門歸帳資料。
                "DEPARTMENT" => "COST_CENTER",
                _ => null
            };
        }

        private static string? NormalizeAccountingSource(string? value)
        {
            var normalized = NormalizeText(value)?.ToUpperInvariant();
            return normalized is "SELECTED" or "MANUAL" ? normalized : null;
        }

        private static bool IsSameUserId(string? left, string? right)
        {
            return !string.IsNullOrWhiteSpace(left) &&
                   !string.IsNullOrWhiteSpace(right) &&
                   string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static IQueryable<PurchaseRequest> ApplyDataAccess(
            IQueryable<PurchaseRequest> query,
            ProjectDataAccessContext access,
            string currentUserId)
        {
            var userId = string.IsNullOrWhiteSpace(access.UserId) ? currentUserId : access.UserId;

            // 請採購資料範圍由 auth.Permission / auth.RolePermission 決定，不再以角色名稱或專案成員身分判斷：
            // 1. SYSTEM_ADMINISTRATOR：所有人的所有紀錄，包含草稿。
            // 2. Scope.SubmittedAll：所有已送出紀錄 + 自己的草稿；不可查看其他人的草稿。
            // 3. Scope.Own：只看自己的所有紀錄。
            if (access.HasGlobalAccess)
            {
                if (access.CanViewOtherUsersDrafts)
                {
                    return query;
                }

                return query.Where(x =>
                    x.RequesterId == userId ||
                    (x.Status != PurchaseRequestStatusCodes.Draft && x.Status != "DRAFT"));
            }

            if (!access.CanViewOwnRecords)
            {
                return query.Where(x => false);
            }

            return query.Where(x => x.RequesterId == userId);
        }

        private static string MapStatusDisplayName(string status)
        {
            return status switch
            {
                PurchaseRequestStatusCodes.Draft => "草稿",
                "DRAFT" => "草稿",
                PurchaseRequestStatusCodes.Submitted => "紙本簽核中",
                "SUBMITTED" => "紙本簽核中",
                "PENDING_PAPER_APPROVAL" => "紙本簽核中",
                PurchaseRequestStatusCodes.Approved => "紙本已核准",
                "APPROVED" => "紙本已核准",
                PurchaseRequestStatusCodes.ProcurementStarted => "採購辦理中",
                "PROCUREMENT_STARTED" => "採購辦理中",
                "PR_PROCUREMENT_PROCESSING" => "採購辦理中",
                PurchaseRequestStatusCodes.Rejected => "已退回申請人",
                "RETURNED" => "已退回申請人",
                "REJECTED" => "已退回申請人",
                PurchaseRequestStatusCodes.Cancelled => "已作廢",
                _ => status
            };
        }
    }
}
