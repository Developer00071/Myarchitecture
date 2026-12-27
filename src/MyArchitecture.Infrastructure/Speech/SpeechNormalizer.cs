using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MyArchitecture.Infrastructure.Speech;

/// <summary>
/// Приводит фразу к виду, удобному для поиска: нижний регистр, транслит → кириллица,
/// числительные → цифры («двухэтажный» → «2 этажный», «на пятом» → «на 5-й»).
/// </summary>
internal static partial class SpeechNormalizer
{
    private static readonly (string From, string To)[] Translit =
    [
        ("shch", "щ"), ("sch", "щ"), ("yo", "е"), ("zh", "ж"), ("kh", "х"), ("ch", "ч"), ("sh", "ш"), ("ts", "ц"),
        ("yu", "ю"), ("ya", "я"), ("ye", "е"), ("iy", "ий"), ("a", "а"), ("b", "б"), ("c", "ц"), ("d", "д"), ("e", "е"),
        ("f", "ф"), ("g", "г"), ("h", "х"), ("i", "и"), ("j", "ж"), ("k", "к"), ("l", "л"), ("m", "м"), ("n", "н"),
        ("o", "о"), ("p", "п"), ("q", "к"), ("r", "р"), ("s", "с"), ("t", "т"), ("u", "у"), ("v", "в"), ("w", "в"),
        ("x", "х"), ("z", "з"), ("'", "ь")
    ];

    private static readonly Dictionary<string, double> Cardinals = Build(
        (1, "один одна одну одно одного одной"), (2, "два две двух двумя"), (3, "три трех тремя"), (4, "четыре четырех"),
        (5, "пять пяти"), (6, "шесть шести"), (7, "семь семи"), (8, "восемь восьми"), (9, "девять девяти"), (10, "десять десяти"),
        (11, "одиннадцать"), (12, "двенадцать"), (13, "тринадцать"), (14, "четырнадцать"), (15, "пятнадцать"), (16, "шестнадцать"),
        (17, "семнадцать"), (18, "восемнадцать"), (19, "девятнадцать"), (20, "двадцать двадцати"), (30, "тридцать тридцати"),
        (40, "сорок сорока"), (50, "пятьдесят пятидесяти"), (60, "шестьдесят шестидесяти"), (70, "семьдесят"), (80, "восемьдесят"),
        (90, "девяносто"), (100, "сто ста"), (200, "двести"), (300, "триста"), (400, "четыреста"), (500, "пятьсот"), (600, "шестьсот"),
        (700, "семьсот"), (800, "восемьсот"), (900, "девятьсот"), (1.5, "полтора полторы"));

    private static readonly Dictionary<string, double> Prefixes = Build(
        (1, "одно"), (2, "двух двух"), (3, "трех"), (4, "четырех"), (5, "пяти"), (6, "шести"), (7, "семи"), (8, "восьми"), (9, "девяти"));

    private static readonly (string Stem, int Value)[] Ordinals =
    [
        ("одиннадцат", 11), ("двенадцат", 12), ("тринадцат", 13), ("четырнадцат", 14), ("пятнадцат", 15), ("шестнадцат", 16),
        ("семнадцат", 17), ("восемнадцат", 18), ("девятнадцат", 19), ("двадцат", 20), ("тридцат", 30),
        ("перв", 1), ("втор", 2), ("трет", 3), ("четверт", 4), ("пят", 5), ("шест", 6), ("седьм", 7), ("восьм", 8), ("девят", 9), ("десят", 10)
    ];

    private static Dictionary<string, double> Build(params (double Value, string Forms)[] rows) =>
        rows
        // В транслите мягкий знак обычно теряется: «pyat» → «пят».
        .SelectMany(r => r.Forms.Split(' ').SelectMany(f => new[] { f, f.Replace("ь", "") }).Distinct().Select(f => (Form: f, r.Value)))
        .ToDictionary(p => p.Form, p => p.Value);

    public static string Normalize(string text)
    {
        var s = text.ToLowerInvariant().Replace('ё', 'е');
        s = LatinSquareMeters().Replace(s, "$1 м2");
        s = LatinWord().Replace(s, m => ToCyrillic(m.Value));
        s = DecimalComma().Replace(s, "$1.$2");
        s = DigitAdjective().Replace(s, "$1 $2");
        s = WordAdjective().Replace(s, m => $"{Format(Prefixes[m.Groups[1].Value])} {m.Groups[2].Value}");
        s = DigitOrdinal().Replace(s, "$1-й");
        s = Punctuation().Replace(s, " , ");
        s = DigitThenLetter().Replace(s, "$1 $2");
        s = ReplaceNumbers(s.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return OnFloor().Replace(s, "на $1-й $2");
    }

    private static string ReplaceNumbers(string[] words)
    {
        var result = new List<string>();
        for (var i = 0; i < words.Length; i++)
        {
            double sum = 0, last = double.MaxValue;
            var used = 0;
            var ordinal = false;
            while (i + used < words.Length)
            {
                var word = words[i + used];
                if (Cardinals.TryGetValue(word, out var value) && value < Magnitude(last))
                {
                    sum += value;
                    last = value;
                    used++;
                }
                else if (OrdinalValue(word) is { } order && order < Magnitude(last))
                {
                    sum += order;
                    used++;
                    ordinal = true;
                    break;
                }
                else break;
            }
            if (used == 0)
            {
                if (i + 1 < words.Length && words[i] == "с" && words[i + 1].StartsWith("половин") && result.Count > 0
                    && double.TryParse(result[^1], CultureInfo.InvariantCulture, out var whole))
                {
                    result[^1] = Format(whole + 0.5);
                    i++;
                    continue;
                }
                result.Add(words[i]);
                continue;
            }
            result.Add(Format(sum) + (ordinal ? "-й" : ""));
            i += used - 1;
        }
        return string.Join(' ', result);

        // После «сто» можно «двадцать», после «двадцать» — «пять», после «пять» — ничего.
        static double Magnitude(double last) => last switch { double.MaxValue => double.MaxValue, >= 100 => 100, >= 20 => 10, _ => 0 };
    }

    private static int? OrdinalValue(string word)
    {
        foreach (var (stem, value) in Ordinals)
            if (word.StartsWith(stem) && OrdinalEnding().IsMatch(word[stem.Length..])) return value;
        return null;
    }

    private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string ToCyrillic(string word)
    {
        var result = new StringBuilder();
        for (var i = 0; i < word.Length;)
        {
            if (word[i] == 'y' && !(i + 1 < word.Length && word[i + 1] is 'a' or 'o' or 'u' or 'e'))
            {
                var afterVowel = i > 0 && "aeiouy".Contains(word[i - 1]);
                result.Append(afterVowel ? 'й' : 'ы');
                i++;
                continue;
            }
            var rule = Translit.FirstOrDefault(t => string.CompareOrdinal(word, i, t.From, 0, t.From.Length) == 0);
            if (rule.From is null) { result.Append(word[i++]); continue; }
            result.Append(rule.To);
            i += rule.From.Length;
        }
        if (word[0] == 'e') result[0] = 'э';
        return result.ToString().Replace("етаж", "этаж");
    }

    [GeneratedRegex(@"(\d)\s*(?:m2|m²|sqm|kv\.?\s?m\b)")] private static partial Regex LatinSquareMeters();
    [GeneratedRegex(@"[a-z][a-z']*")] private static partial Regex LatinWord();
    [GeneratedRegex(@"(\d),(\d)")] private static partial Regex DecimalComma();
    [GeneratedRegex(@"(\d+)\s*-?\s*(?:[хм]\s*-?\s*)?((?:этаж|комнат|уров|спаль?н)\w*)")] private static partial Regex DigitAdjective();
    [GeneratedRegex(@"\b(одно|двух|трех|четырех|пяти|шести|семи|восьми|девяти)((?:этаж|комнат|уров|спаль?н|ярус)\w*)")] private static partial Regex WordAdjective();
    [GeneratedRegex(@"\b(\d+)\s*-\s*(?:й|я|м|ом|ый|ой|ем|го|е)\b")] private static partial Regex DigitOrdinal();
    // «Сауна на 2 этаже» — это второй этаж, а «дом на 2 этажа» — их число.
    [GeneratedRegex(@"(?<!\bдом\w* )\bна (\d+) (этаже?)\b")] private static partial Regex OnFloor();
    [GeneratedRegex(@"[,;:!?()""«»]|\.(?!\d)")] private static partial Regex Punctuation();
    [GeneratedRegex(@"(\d)(сот|кв|м2|м²)")] private static partial Regex DigitThenLetter();
    [GeneratedRegex(@"^(?:ый|ий|ой|ом|ем|ьем|ого|его|ьего|ая|ья|ую|ью|ое|ье|ей|ьей|ым|ьим)$")] private static partial Regex OrdinalEnding();
}
