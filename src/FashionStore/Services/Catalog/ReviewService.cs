using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Catalog;

/// <summary>
/// Rəyi yalnız məhsulu hesabı ilə alıb təhvil götürmüş müştəri yaza bilər, hər məhsula bir dəfə.
/// Yeni və dəyişdirilmiş rəy admin təsdiqləyənə qədər saytda görünmür.
/// </summary>
public class ReviewService
{
    private const int PageSize = 5;
    private const int AdminPageSize = 20;

    private readonly ApplicationDbContext _db;

    public ReviewService(ApplicationDbContext db) => _db = db;

    public async Task<ReviewSection> GetSectionAsync(int productId, Guid? userId, int page, ReviewForm? form, CancellationToken cancellationToken)
    {
        var approved = _db.Reviews.Where(r => r.ProductId == productId && r.Status == ReviewStatus.Approved);
        var average = await approved.AverageAsync(r => (double?)r.Rating, cancellationToken) ?? 0;
        var rows = await PagedList<ReviewRow>.CreateAsync(approved.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Select(r => new ReviewRow(r.User.FullName, r.Rating, r.Comment, r.CreatedAt)), page, PageSize, cancellationToken);
        rows = rows with { Items = rows.Items.Select(r => r with { Author = ShortName(r.Author) }).ToList() };

        if (userId is not { } id) return new ReviewSection(average, rows, ReviewAccess.SignedOut, null, new ReviewForm());
        var own = await _db.Reviews.Where(r => r.ProductId == productId && r.UserId == id).Select(r => new OwnReview(r.Rating, r.Comment, r.Status)).SingleOrDefaultAsync(cancellationToken);
        var access = await HasReceivedAsync(id, productId, cancellationToken) ? ReviewAccess.Allowed : ReviewAccess.NotBought;
        return new ReviewSection(average, rows, access, own, form ?? new ReviewForm { Rating = own?.Rating, Comment = own?.Comment });
    }

    public async Task<OperationResult> SaveAsync(int productId, Guid userId, ReviewForm form)
    {
        if (!await HasReceivedAsync(userId, productId, default)) return OperationResult.Fail("Rəyi yalnız bu məhsulu hesabı ilə alıb təhvil götürmüş müştəri yaza bilər.");
        var comment = string.IsNullOrWhiteSpace(form.Comment) ? null : form.Comment.Trim();
        // Paralel göndərmə ikinci rəy yaratmır; dəyişən mətn yenidən yoxlamaya düşür
        await _db.Database.ExecuteSqlInterpolatedAsync($@"
INSERT INTO ""Reviews"" (""UserId"", ""ProductId"", ""Rating"", ""Comment"", ""Status"", ""CreatedAt"") VALUES ({userId}, {productId}, {form.Rating!.Value}, {comment}, 'Pending', {DateTime.UtcNow})
ON CONFLICT (""UserId"", ""ProductId"") DO UPDATE SET ""Rating"" = EXCLUDED.""Rating"", ""Comment"" = EXCLUDED.""Comment"", ""Status"" = 'Pending', ""CreatedAt"" = EXCLUDED.""CreatedAt"", ""ModeratedAt"" = NULL
WHERE ""Reviews"".""Rating"" <> EXCLUDED.""Rating"" OR ""Reviews"".""Comment"" IS DISTINCT FROM EXCLUDED.""Comment""");
        return OperationResult.Success;
    }

    private Task<bool> HasReceivedAsync(Guid userId, int productId, CancellationToken cancellationToken) =>
        _db.OrderItems.AnyAsync(i => i.ProductId == productId && i.Order.UserId == userId && i.Order.Status == OrderStatus.Delivered, cancellationToken);

    /// <summary>"Aysel Məmmədova" -> "Aysel M."; tam ad saytda göstərilmir.</summary>
    private static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 ? $"{parts[0]} {parts[^1][0]}." : fullName;
    }

    public async Task<ReviewListViewModel> GetListAsync(ReviewStatus status, int page, CancellationToken cancellationToken)
    {
        var counts = await _db.Reviews.GroupBy(r => r.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        var query = _db.Reviews.Where(r => r.Status == status);
        // Gözləyənlərdə növbə, yoxlanmışlarda isə ən yenilər əvvəldədir
        query = status == ReviewStatus.Pending ? query.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id) : query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id);
        var rows = query.Select(r => new AdminReviewRow(r.Id, r.Product.Name, r.Product.Slug, r.User.FullName, r.User.Email!, r.Rating, r.Comment, r.CreatedAt));
        return new ReviewListViewModel(status, counts, await PagedList<AdminReviewRow>.CreateAsync(rows, page, AdminPageSize, cancellationToken));
    }

    public async Task<OperationResult> ModerateAsync(int id, ReviewDecision decision)
    {
        var status = (decision.Approve ? ReviewStatus.Approved : ReviewStatus.Rejected).ToString();
        var version = new DateTime(Math.Clamp(decision.Version, 0, DateTime.MaxValue.Ticks), DateTimeKind.Utc);
        var changed = await _db.Database.ExecuteSqlInterpolatedAsync(
            $@"UPDATE ""Reviews"" SET ""Status"" = {status}, ""ModeratedAt"" = {DateTime.UtcNow} WHERE ""Id"" = {id} AND ""CreatedAt"" = {version}");
        return changed == 1 ? OperationResult.Success : OperationResult.Fail("Müştəri bu rəyi dəyişib. Yeni mətni oxuyub yenidən qərar verin.");
    }
}
