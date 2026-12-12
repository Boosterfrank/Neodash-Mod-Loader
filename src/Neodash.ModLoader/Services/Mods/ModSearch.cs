namespace Neodash_Mod_Loader.Services;

public static class ModSearch
{
    public static IEnumerable<T> Matching<T>(this IEnumerable<T> items, string? text, Func<T, string> name, Func<T, string> detail)
    {
        string? query = text?.Trim();
        if (string.IsNullOrEmpty(query)) return items;

        return items.Where(item => name(item).Contains(query, StringComparison.OrdinalIgnoreCase)
            || detail(item).Contains(query, StringComparison.OrdinalIgnoreCase));
    }
}
