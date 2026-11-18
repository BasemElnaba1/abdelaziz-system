namespace HossamFullAuth.ViewModels.Pagination;

public sealed record PaginationModel(int CurrentPage, int PageSize, int TotalRecords)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalRecords / (double)PageSize));
    public int FirstRecord => TotalRecords == 0 ? 0 : (CurrentPage - 1) * PageSize + 1;
    public int LastRecord => Math.Min(CurrentPage * PageSize, TotalRecords);
}
