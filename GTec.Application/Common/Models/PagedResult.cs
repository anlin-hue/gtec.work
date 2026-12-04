namespace GTec.Application.Common.Models
{
    public class PagedResult<T>
    {
        public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
        public int TotalCount { get; init; }
        public int PageIndex { get; init; }
        public int PageSize { get; init; }

        public int TotalPages => PageSize <= 0
            ? 0
            : (int)System.Math.Ceiling(TotalCount / (double)PageSize);
    }
}
