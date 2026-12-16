using System.Text.RegularExpressions;

namespace GemstoneRoPresence;

public sealed record OcrWord(string Text, double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public double CenterX => X + (Width / 2);

    public double CenterY => Y + (Height / 2);

    public double Area => Width * Height;
}

public enum PanelParseStatus
{
    Ok,
    PanelNotFound,
    Incomplete,
}

public sealed record ParsedCharacter(string Name, string Job, int BaseLevel, int JobLevel);

public sealed record PanelParseResult(PanelParseStatus Status, ParsedCharacter? Character)
{
    public static PanelParseResult NotFound() => new(PanelParseStatus.PanelNotFound, null);

    public static PanelParseResult Incomplete() => new(PanelParseStatus.Incomplete, null);

    public static PanelParseResult Ok(ParsedCharacter character) => new(PanelParseStatus.Ok, character);
}

public static class BasicInfoParser
{
    public static PanelParseResult Parse(IReadOnlyList<OcrWord> words, double cropWidth)
    {
        if (cropWidth <= 0 || words.Count == 0)
        {
            return PanelParseResult.NotFound();
        }

        var lines = GroupLines(words);
        if (!TryFindHeader(lines, out var headerLine))
        {
            return PanelParseResult.NotFound();
        }

        List<OcrWord>? nameLine = null;
        for (var index = headerLine + 1; index < lines.Count; index++)
        {
            if (lines[index].Any(word => ContainsLetter(word.Text)))
            {
                nameLine = lines[index];
                break;
            }
        }

        if (nameLine is null || !TrySplitNameJob(nameLine, out var name, out var job))
        {
            return PanelParseResult.Incomplete();
        }

        if (!CharacterSnapshot.IsPersonText(name) || !CharacterSnapshot.IsPersonText(job))
        {
            return PanelParseResult.Incomplete();
        }

        var nameBottom = nameLine
            .Where(word => ContainsLetter(word.Text))
            .Max(word => word.Bottom);
        var baseLabel = FindLabel(words, nameBottom, "BASE");
        var jobLabel = FindLabel(words, nameBottom, "JOB");
        if (baseLabel is null || jobLabel is null)
        {
            return PanelParseResult.Incomplete();
        }

        if (!TryPickLevels(words, baseLabel, jobLabel, out var baseWord, out var jobWord))
        {
            return PanelParseResult.Incomplete();
        }

        if (!TryReadLevel(baseWord.Text, out var baseLevel) || !TryReadLevel(jobWord.Text, out var jobLevel))
        {
            return PanelParseResult.Incomplete();
        }

        if (!CharacterSnapshot.IsLevel(baseLevel) || !CharacterSnapshot.IsLevel(jobLevel))
        {
            return PanelParseResult.Incomplete();
        }

        return PanelParseResult.Ok(new ParsedCharacter(name, job, baseLevel, jobLevel));
    }

    static List<List<OcrWord>> GroupLines(IReadOnlyList<OcrWord> words)
    {
        var ordered = words
            .Where(word => !string.IsNullOrWhiteSpace(word.Text))
            .OrderBy(word => word.CenterY)
            .ThenBy(word => word.X)
            .ToList();
        var lines = new List<List<OcrWord>>();
        foreach (var word in ordered)
        {
            var line = lines.LastOrDefault(candidate => Overlaps(candidate, word));
            if (line is null)
            {
                lines.Add([word]);
                continue;
            }

            line.Add(word);
        }

        return lines;
    }

    static bool Overlaps(IReadOnlyList<OcrWord> line, OcrWord word)
    {
        var top = line.Min(item => item.Y);
        var bottom = line.Max(item => item.Bottom);
        var overlap = Math.Min(bottom, word.Bottom) - Math.Max(top, word.Y);
        var shorter = Math.Min(bottom - top, word.Height);
        return shorter > 0 && overlap >= shorter * 0.4;
    }

    static bool TryFindHeader(List<List<OcrWord>> lines, out int headerLine)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            if (IsHeaderText(LineText(lines[index])))
            {
                headerLine = index;
                return true;
            }
        }

        for (var index = 0; index < lines.Count - 1; index++)
        {
            var combined = LineText(lines[index]) + " " + LineText(lines[index + 1]);
            if (!IsHeaderText(combined))
            {
                continue;
            }

            var gap = lines[index + 1].Min(word => word.Y) - lines[index].Max(word => word.Bottom);
            var height = Math.Max(1, lines[index].Average(word => word.Height));
            if (gap > height)
            {
                continue;
            }

            headerLine = index + 1;
            return true;
        }

        headerLine = -1;
        return false;
    }

    static bool TrySplitNameJob(List<OcrWord> line, out string name, out string job)
    {
        name = "";
        job = "";
        var lettered = line
            .Where(word => ContainsLetter(word.Text) && !TryReadLevel(word.Text, out _))
            .OrderBy(word => word.X)
            .ToList();
        if (lettered.Count < 2)
        {
            return false;
        }

        var gaps = new List<(int Index, double Size)>();
        for (var index = 0; index < lettered.Count - 1; index++)
        {
            gaps.Add((index, lettered[index + 1].X - lettered[index].Right));
        }

        var widest = gaps.OrderByDescending(gap => gap.Size).First();
        var textHeight = lettered.Average(word => word.Height);
        // A normal word space is smaller than the text. The name and job sit much farther apart.
        if (widest.Size < textHeight)
        {
            return false;
        }

        if (gaps.Count > 1)
        {
            var second = gaps.OrderByDescending(gap => gap.Size).Skip(1).First().Size;
            if (widest.Size < second * 2)
            {
                return false;
            }
        }

        name = JoinWords(lettered.Take(widest.Index + 1));
        job = JoinWords(lettered.Skip(widest.Index + 1));
        return name.Length > 0 && job.Length > 0;
    }

    static OcrWord? FindLabel(IReadOnlyList<OcrWord> words, double nameBottom, string label)
    {
        return words
            .Where(word => word.CenterY > nameBottom && IsLabelToken(word.Text, label))
            .OrderBy(word => word.Y)
            .FirstOrDefault();
    }

    static bool IsLabelToken(string text, string label)
    {
        var token = text.Trim().Trim('.', ':', ',');
        return token.Equals(label, StringComparison.OrdinalIgnoreCase)
            || token.StartsWith(label, StringComparison.OrdinalIgnoreCase);
    }

    static bool TryPickLevels(
        IReadOnlyList<OcrWord> words,
        OcrWord baseLabel,
        OcrWord jobLabel,
        out OcrWord baseWord,
        out OcrWord jobWord)
    {
        var separation = Math.Abs(baseLabel.CenterX - jobLabel.CenterX);
        var reach = Math.Max(separation * 0.65, Math.Max(baseLabel.Height, jobLabel.Height) * 4);
        var floor = Math.Max(baseLabel.Bottom, jobLabel.Bottom);
        OcrWord? bestBase = null;
        OcrWord? bestJob = null;
        foreach (var word in words)
        {
            if (!TryReadLevel(word.Text, out _) || word.CenterY >= floor)
            {
                continue;
            }

            var toBase = Math.Abs(word.CenterX - baseLabel.CenterX);
            var toJob = Math.Abs(word.CenterX - jobLabel.CenterX);
            if (toBase <= toJob && toBase <= reach)
            {
                if (bestBase is null || word.Area > bestBase.Area)
                {
                    bestBase = word;
                }

                continue;
            }

            if (toJob < toBase && toJob <= reach && (bestJob is null || word.Area > bestJob.Area))
            {
                bestJob = word;
            }
        }

        if (bestBase is null || bestJob is null)
        {
            baseWord = null!;
            jobWord = null!;
            return false;
        }

        baseWord = bestBase;
        jobWord = bestJob;
        return true;
    }

    static string LineText(IEnumerable<OcrWord> line) => JoinWords(line.OrderBy(word => word.X));

    static string JoinWords(IEnumerable<OcrWord> words) =>
        CharacterSnapshot.Normalize(string.Join(" ", words.Select(word => word.Text)));

    static bool IsHeaderText(string text) =>
        text.Contains("Basic", StringComparison.OrdinalIgnoreCase)
        && text.Contains("Info", StringComparison.OrdinalIgnoreCase);

    static bool ContainsLetter(string text) => text.Any(char.IsLetter);

    static bool TryReadLevel(string text, out int level)
    {
        var trimmed = text.Trim().Trim('(', ')', '[', ']', '.', ',', ':');
        if (Regex.IsMatch(trimmed, @"^\d{1,4}$") && int.TryParse(trimmed, out level))
        {
            return true;
        }

        level = 0;
        return false;
    }
}
