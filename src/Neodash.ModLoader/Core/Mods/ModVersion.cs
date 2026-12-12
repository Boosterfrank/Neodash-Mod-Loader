namespace Neodash_Mod_Loader;

public static class ModVersion
{
    public static int? Compare(string? left, string? right)
    {
        if (!TryParse(left, out var a, out var aPre) || !TryParse(right, out var b, out var bPre))
            return null;

        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            int result = CompareDigits(i < a.Length ? a[i] : "0", i < b.Length ? b[i] : "0");
            if (result != 0) return result;
        }
        return ComparePrerelease(aPre, bPre);
    }

    // Numeric identifiers have no fixed width. Compare magnitude without converting to a machine integer.
    private static int CompareDigits(string left, string right)
    {
        var a = left.AsSpan().TrimStart('0');
        var b = right.AsSpan().TrimStart('0');
        return a.Length != b.Length ? a.Length.CompareTo(b.Length) : a.SequenceCompareTo(b);
    }

    private static int ComparePrerelease(string[] left, string[] right)
    {
        if (left.Length == 0) return right.Length == 0 ? 0 : 1;
        if (right.Length == 0) return -1;
        for (int i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            int result = ComparePrereleaseIdentifier(left[i], right[i]);
            if (result != 0) return result;
        }
        return left.Length.CompareTo(right.Length);
    }

    private static int ComparePrereleaseIdentifier(string left, string right)
    {
        bool leftNumeric = IsNumeric(left);
        bool rightNumeric = IsNumeric(right);
        if (leftNumeric && rightNumeric) return CompareDigits(left, right);
        if (leftNumeric != rightNumeric) return leftNumeric ? -1 : 1;
        return string.CompareOrdinal(left, right);
    }

    private static bool TryParse(string? value, out string[] numbers, out string[] prerelease)
    {
        numbers = [];
        prerelease = [];
        if (string.IsNullOrWhiteSpace(value)) return false;
        string text = value.Trim();
        if (text[0] is 'v' or 'V') text = text[1..];

        int metadata = text.IndexOf('+');
        if (metadata >= 0)
        {
            if (!text[(metadata + 1)..].Split('.').All(IsIdentifier)) return false;
            text = text[..metadata];
        }

        string[] parts = text.Split('-', 2);
        numbers = parts[0].Split('.');
        if (parts.Length == 2) prerelease = parts[1].Split('.');
        return numbers.All(IsNumeric) && prerelease.All(IsIdentifier);
    }

    private static bool IsNumeric(string value) => value.Length > 0 && value.All(char.IsAsciiDigit);

    private static bool IsIdentifier(string value) =>
        value.Length > 0 && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
}
