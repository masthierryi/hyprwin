namespace HyprWin.Core;

/// <summary>Search as in a launcher: "vsc" finds "Visual Studio Code".</summary>
public static class Fuzzy
{
    /// <summary>How well a name matches; higher is better. Null if the letters do not occur in this order.</summary>
    public static int? Score(string query, string name)
    {
        if (query.Length == 0) return 0;
        int whole = name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
        if (whole >= 0) return (whole == 0 ? 3000 : IsWordStart(name, whole) ? 2000 : 1000) - name.Length;

        int score = 0, at = 0;
        foreach (char c in query.Where(c => c != ' '))
        {
            // Prefer the start of a word, so that "vsc" does not get stuck inside "Visual".
            int start = -1;
            for (int i = at; i < name.Length && start < 0; i++)
                if (Same(name[i], c) && IsWordStart(name, i)) start = i;
            int next = start >= 0 ? start : name.IndexOf(c.ToString(), at, StringComparison.CurrentCultureIgnoreCase);
            if (next < 0) return null;
            score += start >= 0 ? 50 : 1;
            at = next + 1;
        }
        return score - name.Length;
    }

    private static bool IsWordStart(string name, int i) => i == 0 || !char.IsLetterOrDigit(name[i - 1]) || (char.IsUpper(name[i]) && char.IsLower(name[i - 1]));

    private static bool Same(char a, char b) => char.ToUpperInvariant(a) == char.ToUpperInvariant(b);
}
