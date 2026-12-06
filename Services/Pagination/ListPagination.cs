using HossamFullAuth.ViewModels.Pagination;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Pagination;

// Opt in at list-query boundaries only. Never paginate lookups, exports or mutation queries.
public sealed class ListPagination(IHttpContextAccessor accessor)
{
    public PaginationModel? Model { get; private set; }
    public string Value(string key) => accessor.HttpContext?.Request.Query[key].ToString().Trim() ?? "";
    public int? Number(string key) => int.TryParse(Value(key), out var value) ? value : null;
    public DateTime? Date(string key) => DateTime.TryParseExact(Value(key), "yyyy-MM-dd",
        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var value) ? value : null;
    public decimal? Amount(string key) => decimal.TryParse(Value(key), System.Globalization.NumberStyles.Number,
        System.Globalization.CultureInfo.InvariantCulture, out var value) && value >= 0 ? value : null;
    public int PageSize => Number("pageSize") is 20 or 50 or 100 ? Number("pageSize")!.Value : 100;
    public bool HasRequest => accessor.HttpContext != null;
    public IQueryable<T> Apply<T>(IOrderedQueryable<T> query)
    {
        var count = query.Count();
        Set(count);
        return query.Skip((Model!.CurrentPage - 1) * Model.PageSize).Take(Model.PageSize);
    }
    public async Task<IQueryable<T>> ApplyAsync<T>(IOrderedQueryable<T> query, CancellationToken cancellationToken = default)
    {
        Set(await query.CountAsync(cancellationToken));
        return query.Skip((Model!.CurrentPage - 1) * Model.PageSize).Take(Model.PageSize);
    }
    public void Set(int count)
    {
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        Model = new(Math.Clamp(Number("page") ?? 1, 1, pages), PageSize, count);
    }
}
