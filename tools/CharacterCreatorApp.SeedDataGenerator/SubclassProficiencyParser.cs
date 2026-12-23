using System.Text.RegularExpressions;

using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;

namespace CharacterCreatorApp.SeedDataGenerator;

/// <summary>
/// Reads the proficiencies a subclass feature gives from its text, sentence by sentence, since
/// 5etools records them nowhere else: "You gain proficiency with heavy armor", "one of the
/// following skills of your choice", "If you already have this proficiency, you gain...". A
/// sentence that gives one and cannot be read is collected and reported instead of being dropped.
/// ClassSeedDataTests pins what every subclass gives.
/// </summary>
internal sealed partial class SubclassProficiencyParser(ProficiencyIndex proficiencies)
{
    private readonly ProficiencyIndex _proficiencies = proficiencies;

    public SortedSet<string> Unread { get; } = [];

    /// <summary>
    /// What the feature gives from this level. The class's skill ids are what its class picks from,
    /// "the skills available to Fighters".
    /// </summary>
    public List<SubclassProficiencyGrant> Parse(string featureId, int level, string featureText, IReadOnlyCollection<string> classSkillIds)
    {
        var grants = new List<SubclassProficiencyGrant>();
        var previous = string.Empty;

        foreach (var sentence in SentenceEnd().Split(featureText).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            // "Choose one of the following skills: ... You have proficiency in that skill."
            var text = NamedBefore().IsMatch(sentence) ? $"{previous} {sentence}" : sentence;
            previous = sentence;

            if (DoublesTheBonus().IsMatch(sentence))
            {
                grants.ForEach(g => g.GivesExpertise = true);
                continue;
            }

            // A Cavalier's or Samurai's language in place of the skill just offered
            if (LanguageInstead().Match(sentence) is { Success: true } instead)
            {
                if (grants.FindLast(g => g.Choice is not null) is { } offered)
                {
                    offered.LanguagesInstead = CountOf(instead.Groups["count"].Value);
                }
                else
                {
                    Unread.Add($"{featureId}: {sentence}");
                }

                continue;
            }

            if (!GivesProficiency().IsMatch(sentence) || LeftOut().IsMatch(sentence))
            {
                continue;
            }

            var (choices, remaining) = ChoicesIn(text, classSkillIds);

            if (KnownAlready().IsMatch(sentence))
            {
                if (choices.Count > 0 && grants.FindLast(g => g.ProficiencyIds.Count > 0) is { } replaced)
                {
                    replaced.ReplacementOptions = choices[0].Options;
                    continue;
                }

                Unread.Add($"{featureId}: {sentence}");
                continue;
            }

            var named = _proficiencies.IdsNamedIn(remaining);

            if (named.Count == 0 && choices.Count == 0)
            {
                Unread.Add($"{featureId}: {sentence}");
                continue;
            }

            grants.Add(new SubclassProficiencyGrant { Level = level, ProficiencyIds = named, Choice = choices.FirstOrDefault() });
            grants.AddRange(choices.Skip(1).Select(choice => new SubclassProficiencyGrant { Level = level, Choice = choice }));
        }

        // What is doubled is an ability check of the feature's skills, never its tool (the 2024 Knowledge domain's)
        foreach (var grant in grants.Where(g => !IsAllSkills(g)))
        {
            grant.GivesExpertise = false;
        }

        return grants;
    }

    /// <summary>The picks a sentence offers, in its order, and the sentence without them, which names what comes without a pick.</summary>
    private (List<ToolChoice> Choices, string Remaining) ChoicesIn(string text, IReadOnlyCollection<string> classSkillIds)
    {
        var found = new List<(int Index, ToolChoice Choice)>();

        Take(FollowingSkills(), m => _proficiencies.IdsNamedIn(m.Groups["list"].Value));
        Take(ClassSkills(), m => [.. classSkillIds.Union(_proficiencies.IdsNamedIn(m.Groups["or"].Value)).Order(StringComparer.Ordinal)]);
        Take(AnySkills(), _ => [.. _proficiencies.Skills.Select(p => p.Id).Order(StringComparer.Ordinal)]);
        Take(OneOfKind(), m => _proficiencies.IdsOfKind(m.Groups["kind"].Value)!);
        Take(OneOfNamed(), m => _proficiencies.IdsNamedIn(m.Groups["list"].Value));

        return (found.OrderBy(f => f.Index).Select(f => f.Choice).ToList(), text);

        // Blanked out rather than cut, so the indexes stay those of the sentence
        void Take(Regex pattern, Func<Match, List<string>> options)
        {
            foreach (Match match in pattern.Matches(text))
            {
                found.Add((match.Index, new ToolChoice { Count = CountOf(match.Groups["count"].Value), Options = options(match) }));
            }

            text = pattern.Replace(text, m => new string(' ', m.Length));
        }
    }

    private bool IsAllSkills(SubclassProficiencyGrant grant)
    {
        var skills = _proficiencies.Skills.Select(p => p.Id).ToHashSet();

        return grant.ProficiencyIds.Concat(grant.Choice?.Options ?? []).All(skills.Contains);
    }

    private static int CountOf(string word) => word.ToUpperInvariant() switch
    {
        "TWO" => 2,
        "THREE" => 3,
        _ => 1,
    };

    [GeneratedRegex(@"(?<=\.)\s+|\n+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\b(?:gains? (?:proficiency|training)|becomes? proficient|have proficiency (?:with|in) (?:them|this|that))\b", RegexOptions.IgnoreCase)]
    private static partial Regex GivesProficiency();

    [GeneratedRegex(@"\bhave proficiency (?:with|in) (?:this|that) ", RegexOptions.IgnoreCase)]
    private static partial Regex NamedBefore();

    // Saving throws are not proficiencies of the character (#180); the app has no weapon to pick
    // (#33), so a Kensei's are not asked for; and a Totem Warrior's two skills "from the following
    // list" are one of its animals, which the app does not ask for either
    [GeneratedRegex(@"\bsaving throws?\b|\bthese weapons\b|\bfrom the following list\b", RegexOptions.IgnoreCase)]
    private static partial Regex LeftOut();

    [GeneratedRegex(@"^If you (?:already have|are already proficient)\b", RegexOptions.IgnoreCase)]
    private static partial Regex KnownAlready();

    // "Alternatively, you learn one language of your choice", after the skills it replaces
    [GeneratedRegex(@"^Alternatively, you learn (?<count>one|two|three) languages? of your choice\b", RegexOptions.IgnoreCase)]
    private static partial Regex LanguageInstead();

    // Not the draconic sorcerer's Charisma checks with dragons, which no skill of its feature stands for
    [GeneratedRegex(@"\bdoubled for any ability check you make that uses\b|^You have Expertise in those\b", RegexOptions.IgnoreCase)]
    private static partial Regex DoublesTheBonus();

    // "one of the following skills of your choice: ...", "your choice of two of the following skills: ..."
    [GeneratedRegex(@"(?:\byour choice of )?\b(?<count>one|two|three) of (?:the following|these) skills(?: of your choice)?: (?<list>[^.]+)", RegexOptions.IgnoreCase)]
    private static partial Regex FollowingSkills();

    // "the Arcana skill or one skill of your choice from the skills available to Clerics"
    [GeneratedRegex(@"(?:\bthe (?<or>[\w ]+?) skill or )?\b(?<count>one|a different) skill of your choice from the skills available to \w+", RegexOptions.IgnoreCase)]
    private static partial Regex ClassSkills();

    [GeneratedRegex(@"\b(?<count>one|two|three) skills? of your choice\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnySkills();

    [GeneratedRegex(@"\bone (?:other )?(?:type of )?(?<kind>artisan's tools|gaming set|musical instrument) of your choice\b", RegexOptions.IgnoreCase)]
    private static partial Regex OneOfKind();

    // "either the Arcana or the Nature skill", "the Insight, Performance, or Persuasion skill (your
    // choice)", "your choice of calligrapher's supplies or painter's supplies"
    [GeneratedRegex(@"\b(?:in (?:either )?the (?<list>[^.()]+? or [^.()]+?) skill\b|your choice of (?<list>[^.]+? or [^.]+))", RegexOptions.IgnoreCase)]
    private static partial Regex OneOfNamed();
}
