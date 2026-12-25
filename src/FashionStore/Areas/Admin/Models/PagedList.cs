using Microsoft.EntityFrameworkCore;

namespace FashionStore.Areas.Admin.Models;

public interface IPagedList
{
    int Page { get; }
    int PageCount { get; }
    int Total { get; }
}

public record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageCount, int Total) : IPagedList
{
    public static async Task<PagedList<T>> CreateAsync(IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (total + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 1, pageCount);
        return new PagedList<T>(await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken), page, pageCount, total);
    }
}
