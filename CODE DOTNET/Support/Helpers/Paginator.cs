
namespace TruckLink.Support.Helpers;


public class Paginator<T>
{
    public List<T> Items { get; }
    public int Total { get; }
    public int PerPage { get; }
    public int CurrentPage { get; }
    public int LastPage => Math.Max(1, (int)Math.Ceiling(Total / (double)PerPage));
    public bool HasPages => LastPage > 1;
    public int FirstItem => Total == 0 ? 0 : (CurrentPage - 1) * PerPage + 1;
    public int LastItem => Total == 0 ? 0 : FirstItem + Items.Count - 1;

    public Paginator(List<T> items, int total, int perPage, int currentPage)
    {
        Items = items; Total = total; PerPage = perPage; CurrentPage = currentPage;
    }

    public static Paginator<T> Paginate(IQueryable<T> query, int page, int perPage = 15)
    {
        page = Math.Max(1, page);
        var total = query.Count();
        var items = query.Skip((page - 1) * perPage).Take(perPage).ToList();
        return new Paginator<T>(items, total, perPage, page);
    }

    
    public static Paginator<T> Paginate(IEnumerable<T> source, int page, int perPage = 15)
    {
        var all = source.ToList();
        page = Math.Max(1, page);
        return new Paginator<T>(all.Skip((page - 1) * perPage).Take(perPage).ToList(), all.Count, perPage, page);
    }
}
