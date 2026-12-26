using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Marketing;

/// <summary>Kampaniyanın dəyişməsi verilmiş sifarişlərə təsir etmir: sifarişdə qiymət ayrıca saxlanır.</summary>
public class CampaignService
{
    private readonly ApplicationDbContext _db;

    public CampaignService(ApplicationDbContext db) => _db = db;

    public Task<List<CampaignRow>> GetListAsync(CancellationToken cancellationToken) => _db.Campaigns.OrderByDescending(c => c.EndsAt).ThenByDescending(c => c.Id)
        .Select(c => new CampaignRow(c.Id, c.Name, c.DiscountType, c.DiscountValue, c.StartsAt, c.EndsAt, c.IsActive, c.Products.Count)).ToListAsync(cancellationToken);

    public async Task<CampaignForm?> GetFormAsync(int id, CancellationToken cancellationToken)
    {
        var campaign = await _db.Campaigns.AsNoTracking().Include(c => c.Products).SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (campaign == null) return null;
        var form = new CampaignForm
        {
            Id = campaign.Id, Name = campaign.Name, Description = campaign.Description, DiscountType = campaign.DiscountType, DiscountValue = campaign.DiscountValue,
            StartsAt = StoreClock.ToLocal(campaign.StartsAt), EndsAt = StoreClock.ToLocal(campaign.EndsAt), IsActive = campaign.IsActive,
            ProductIds = campaign.Products.Select(p => p.ProductId).ToList()
        };
        await FillAsync(form, cancellationToken);
        return form;
    }

    /// <summary>Seçim siyahısı. Kampaniyada olan arxiv məhsulu da göstərilir ki, yadda saxlayanda səssizcə itməsin.</summary>
    public async Task FillAsync(CampaignForm form, CancellationToken cancellationToken) =>
        form.Products = await _db.Products.Where(p => !p.IsDeleted || form.ProductIds.Contains(p.Id)).OrderBy(p => p.Category.Name).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new CampaignProductOption(p.Id, p.Name, p.Category.Name, p.Gender, p.Price, p.OldPrice, p.IsActive && !p.IsDeleted)).ToListAsync(cancellationToken);

    public async Task<OperationResult> SaveAsync(CampaignForm form, Guid adminId)
    {
        var campaign = form.Id == 0 ? new Campaign() : await _db.Campaigns.Include(c => c.Products).SingleOrDefaultAsync(c => c.Id == form.Id);
        if (campaign == null) return OperationResult.Fail("Kampaniya tapılmadı.");

        var ids = form.ProductIds.Distinct().ToList();
        var products = await _db.Products.Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.Name, Regular = p.OldPrice ?? p.Price }).ToListAsync();
        if (products.Count != ids.Count) return OperationResult.Fail("Seçilmiş məhsullardan biri artıq yoxdur. Siyahını yoxlayın.", nameof(form.ProductIds));
        if (form.DiscountType == DiscountType.FixedAmount && products.Where(p => p.Regular <= form.DiscountValue).OrderBy(p => p.Regular).FirstOrDefault() is { } cheap)
            return OperationResult.Fail($"Endirim \"{cheap.Name}\" məhsulunun qiymətindən kiçik olmalıdır.", nameof(form.DiscountValue));

        campaign.Name = form.Name!.Trim();
        campaign.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
        campaign.DiscountType = form.DiscountType!.Value;
        campaign.DiscountValue = form.DiscountValue!.Value;
        campaign.StartsAt = StoreClock.ToUtc(form.StartsAt!.Value);
        campaign.EndsAt = StoreClock.ToUtc(form.EndsAt!.Value);
        campaign.IsActive = form.IsActive;
        campaign.Products.RemoveAll(p => !ids.Contains(p.ProductId));
        campaign.Products.AddRange(ids.Except(campaign.Products.Select(p => p.ProductId)).Select(id => new CampaignProduct { ProductId = id }));
        if (form.Id == 0) _db.Campaigns.Add(campaign);
        try
        {
            await using var transaction = await _db.Database.BeginTransactionAsync();
            await _db.SaveChangesAsync(); // yeni kampaniyanın Id-si audit üçün lazımdır
            await _db.AddAuditAsync(adminId, form.Id == 0 ? "CampaignCreated" : "CampaignUpdated", nameof(Campaign), campaign.Id,
                new { campaign.Name, Type = campaign.DiscountType.ToString(), campaign.DiscountValue, campaign.StartsAt, campaign.EndsAt, campaign.IsActive, Products = ids.Count });
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException || exception.IsUniqueViolation() || exception.IsForeignKeyViolation())
        {
            return OperationResult.Fail("Kampaniya və ya məhsul bu arada dəyişib. Səhifəni yeniləyib yenidən cəhd edin.");
        }
        return OperationResult.Success;
    }

    public async Task<OperationResult> DeleteAsync(int id, Guid adminId)
    {
        var campaign = await _db.Campaigns.FindAsync(id);
        if (campaign == null) return OperationResult.Fail("Kampaniya tapılmadı.");
        _db.Campaigns.Remove(campaign);
        await _db.AddAuditAsync(adminId, "CampaignDeleted", nameof(Campaign), id, new { campaign.Name, Type = campaign.DiscountType.ToString(), campaign.DiscountValue });
        await _db.SaveChangesAsync();
        return OperationResult.Success;
    }
}
