using System.Text;

namespace Strand.Mcp;

/// <summary>
/// Word search for catalog_search. Agents write queries the way people talk ("key pressed",
/// "turn the lid", "show a message"), so a word matches the start of a word in the node's id,
/// title, description or guide page, after removing common endings, or one of a few synonyms.
/// Nodes that match more of the words come first.
/// </summary>
static class NodeSearch
{
    static readonly string[][] Synonyms =
    [
        ["press", "push", "hit", "tap", "down"],
        ["key", "keyboard", "button"],
        ["show", "display"],
        ["message", "popup", "toast"],
        ["rotate", "turn", "spin"],
        ["destroy", "delete", "remove"],
        ["add", "increase", "increment", "plus", "sum"],
        ["subtract", "decrease", "decrement", "minus"],
        ["sound", "audio", "sfx"],
        ["move", "translate", "slide"],
        ["wait", "delay", "pause"],
        ["repeat", "loop"],
        ["start", "begin"],
        ["collision", "collide", "touch", "bump"],
        ["hide", "deactivate"],
        ["variable", "var"],
        ["random", "chance"],
        ["fade", "alpha"],
        ["scale", "resize", "grow", "shrink"],
    ];

    /// <summary>The words of a query, each with its stem and its synonyms' stems.</summary>
    public static List<string[]> Terms(string query)
    {
        var terms = new List<string[]>();
        foreach (var word in Words(query))
        {
            var forms = new List<string> { Stem(word) };
            foreach (var group in Synonyms)
                if (group.Any(g => Stem(g) == forms[0]))
                    forms.AddRange(group.Select(Stem).Where(s => s != forms[0]));
            terms.Add(forms.ToArray());
        }
        return terms;
    }

    /// <summary>The searchable text of a node: id, title, description and guide page.</summary>
    public sealed class Text(string id, string title, string description, string page)
    {
        readonly string[] idWords = Words(id.Replace('.', ' ').Replace('-', ' ').Split('@')[0]).ToArray();
        readonly string[] titleWords = Words(title).ToArray();
        readonly string[] descriptionWords = Words(description).ToArray();
        readonly string[] pageWords = Words(page).ToArray();

        public string Id { get; } = id;

        /// <summary>How many terms matched, and a score that prefers id and title matches.</summary>
        public (int Matched, int Score) Match(List<string[]> terms)
        {
            int matched = 0, score = 0;
            foreach (var forms in terms)
            {
                int best = 0;
                for (int i = 0; i < forms.Length; i++)
                {
                    int weight = i == 0 ? 2 : 1; // the word itself counts more than a synonym
                    int s = (Has(idWords, forms[i]) ? 40 : 0) + (Has(titleWords, forms[i]) ? 30 : 0)
                          + (Has(descriptionWords, forms[i]) ? 10 : 0) + (Has(pageWords, forms[i]) ? 2 : 0);
                    best = Math.Max(best, s * weight);
                }
                if (best > 0) { matched++; score += best; }
            }
            return (matched, score);
        }

        static bool Has(string[] words, string stem)
        {
            foreach (var w in words)
                if (w.StartsWith(stem, StringComparison.Ordinal) || Stem(w) == stem) return true;
            return false;
        }
    }

    static IEnumerable<string> Words(string text)
    {
        var sb = new StringBuilder();
        foreach (char c in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c)) { sb.Append(c); continue; }
            if (sb.Length > 0) { yield return sb.ToString(); sb.Clear(); }
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    /// <summary>Removes common English endings: pressed → press, moving → mov, keys → key.</summary>
    static string Stem(string word)
    {
        if (word.Length > 5 && word.EndsWith("ing", StringComparison.Ordinal)) return word[..^3];
        if (word.Length > 4 && word.EndsWith("ed", StringComparison.Ordinal)) return word[..^2];
        if (word.Length > 4 && word.EndsWith("es", StringComparison.Ordinal) && !word.EndsWith("ses", StringComparison.Ordinal)) return word[..^1];
        if (word.Length > 3 && word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal)) return word[..^1];
        return word;
    }
}
