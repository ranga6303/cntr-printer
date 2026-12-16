using System.Globalization;

namespace PrintManagement.Printing.Preparation;

public static class PageSelectionParser
{
    public static ImmutableArray<int> Parse(PageSelection selection, int count)
    {
        if (count <= 0 || !Enum.IsDefined(selection.Mode) || !Enum.IsDefined(selection.Parity)
            || !Enum.IsDefined(selection.Order)) throw new ArgumentException("Invalid selection or page count.");
        int Number(string text)
        {
            if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n)
                || n < 1 || n > count) throw new ArgumentException($"Expected page 1 through {count}.");
            return n;
        }
        IEnumerable<int> Expand(string expression)
        {
            foreach (string item in expression.Split(','))
            {
                var bounds = item.Split('-');
                int start = Number(bounds[0]), end = Number(bounds[^1]);
                if (bounds.Length > 2 || end < start) throw new ArgumentException("Invalid page range.");
                foreach (int page in Enumerable.Range(start, end - start + 1)) yield return page;
            }
        }

        var included = selection.Mode switch
        {
            PageSelectionMode.ALL when selection.Include == null => Enumerable.Range(1, count),
            PageSelectionMode.CUSTOM when selection.Include != null => Expand(selection.Include),
            _ => throw new ArgumentException("Include is required only for CUSTOM.")
        };
        var excluded = selection.Exclude == null ? [] : Expand(selection.Exclude).ToHashSet();
        var seen = new HashSet<int>();
        var pages = included.Where(p => seen.Add(p) && !excluded.Contains(p) &&
            (selection.Parity == PageParity.ALL || (p % 2 == 1) == (selection.Parity == PageParity.ODD))).ToList();
        if (pages.Count == 0) throw new ArgumentException("No selected pages.");
        if (selection.Order == PageOrder.REVERSE) pages.Reverse();
        return [.. pages];
    }
}
