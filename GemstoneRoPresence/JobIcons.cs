using System.Drawing;
using System.Text;

namespace GemstoneRoPresence;

public sealed record JobIcon(
    string AssetKey,
    string DisplayName,
    string Monogram,
    Color BranchColor,
    params string[] Aliases);

public static class JobIcons
{
    static readonly Color NoviceBranch = Color.FromArgb(0x8A, 0x6A, 0x32);
    static readonly Color SwordsmanBranch = Color.FromArgb(0x2F, 0x4F, 0x86);
    static readonly Color MageBranch = Color.FromArgb(0x5C, 0x3A, 0x96);
    static readonly Color ArcherBranch = Color.FromArgb(0x2A, 0x6E, 0x3A);
    static readonly Color AcolyteBranch = Color.FromArgb(0xB0, 0x86, 0x28);
    static readonly Color MerchantBranch = Color.FromArgb(0xB8, 0x6A, 0x18);
    static readonly Color ThiefBranch = Color.FromArgb(0x6A, 0x2E, 0x6A);
    static readonly Color DruidBranch = Color.FromArgb(0x1C, 0x72, 0x64);
    static readonly Color TaekwonBranch = Color.FromArgb(0x9A, 0x32, 0x32);
    static readonly Color GunslingerBranch = Color.FromArgb(0x6A, 0x48, 0x28);
    static readonly Color NinjaBranch = Color.FromArgb(0x2C, 0x2C, 0x3C);
    static readonly Color SuperNoviceBranch = Color.FromArgb(0xC4, 0x8A, 0x1C);
    static readonly Color SummonerBranch = Color.FromArgb(0xA0, 0x3A, 0x72);

    public static IReadOnlyList<JobIcon> All { get; } =
    [
        Job("novice", "Novice", "NV", NoviceBranch),
        Job("highnovice", "High Novice", "HN", NoviceBranch, "Novice High"),
        Job("swordsman", "Swordsman", "SW", SwordsmanBranch, "Swordman"),
        Job("highswordsman", "High Swordsman", "HS", SwordsmanBranch, "High Swordman", "Swordman High", "Swordsman High"),
        Job("knight", "Knight", "KN", SwordsmanBranch),
        Job("lordknight", "Lord Knight", "LK", SwordsmanBranch),
        Job("runeknight", "Rune Knight", "RK", SwordsmanBranch),
        Job("dragonknight", "Dragon Knight", "DK", SwordsmanBranch),
        Job("crusader", "Crusader", "CR", SwordsmanBranch),
        Job("paladin", "Paladin", "PA", SwordsmanBranch),
        Job("royalguard", "Royal Guard", "RG", SwordsmanBranch),
        Job("imperialguard", "Imperial Guard", "IG", SwordsmanBranch),
        Job("mage", "Mage", "MG", MageBranch, "Magician"),
        Job("highmage", "High Mage", "HM", MageBranch, "High Magician", "Magician High", "Mage High"),
        Job("wizard", "Wizard", "WZ", MageBranch),
        Job("highwizard", "High Wizard", "HW", MageBranch),
        Job("warlock", "Warlock", "WL", MageBranch),
        Job("archmage", "Arch Mage", "AM", MageBranch),
        Job("sage", "Sage", "SG", MageBranch),
        Job("professor", "Professor", "PF", MageBranch),
        Job("sorcerer", "Sorcerer", "SC", MageBranch),
        Job("elementalmaster", "Elemental Master", "EM", MageBranch),
        Job("archer", "Archer", "AR", ArcherBranch),
        Job("higharcher", "High Archer", "HA", ArcherBranch, "Archer High"),
        Job("hunter", "Hunter", "HU", ArcherBranch),
        Job("sniper", "Sniper", "SN", ArcherBranch),
        Job("ranger", "Ranger", "RN", ArcherBranch),
        Job("windhawk", "Windhawk", "WH", ArcherBranch, "Wind Hawk"),
        Job("bard", "Bard", "BD", ArcherBranch),
        Job("clown", "Clown", "CL", ArcherBranch),
        Job("minstrel", "Minstrel", "MI", ArcherBranch),
        Job("troubadour", "Troubadour", "TB", ArcherBranch),
        Job("dancer", "Dancer", "DC", ArcherBranch),
        Job("gypsy", "Gypsy", "GY", ArcherBranch),
        Job("wanderer", "Wanderer", "WA", ArcherBranch),
        Job("trouvere", "Trouvere", "TV", ArcherBranch),
        Job("acolyte", "Acolyte", "AC", AcolyteBranch),
        Job("highacolyte", "High Acolyte", "HC", AcolyteBranch, "Acolyte High"),
        Job("priest", "Priest", "PR", AcolyteBranch),
        Job("highpriest", "High Priest", "HP", AcolyteBranch),
        Job("archbishop", "Arch Bishop", "AB", AcolyteBranch, "Archbishop"),
        Job("cardinal", "Cardinal", "CD", AcolyteBranch),
        Job("monk", "Monk", "MK", AcolyteBranch),
        Job("champion", "Champion", "CH", AcolyteBranch),
        Job("sura", "Sura", "SU", AcolyteBranch),
        Job("inquisitor", "Inquisitor", "IQ", AcolyteBranch),
        Job("merchant", "Merchant", "ME", MerchantBranch),
        Job("highmerchant", "High Merchant", "HE", MerchantBranch, "Merchant High"),
        Job("blacksmith", "Blacksmith", "BS", MerchantBranch),
        Job("whitesmith", "Whitesmith", "WS", MerchantBranch),
        Job("mechanic", "Mechanic", "MC", MerchantBranch),
        Job("meister", "Meister", "MS", MerchantBranch),
        Job("alchemist", "Alchemist", "AL", MerchantBranch),
        Job("creator", "Creator", "CT", MerchantBranch),
        Job("genetic", "Genetic", "GE", MerchantBranch, "Geneticist"),
        Job("biolo", "Biolo", "BI", MerchantBranch),
        Job("thief", "Thief", "TH", ThiefBranch),
        Job("highthief", "High Thief", "HT", ThiefBranch, "Thief High"),
        Job("assassin", "Assassin", "AS", ThiefBranch),
        Job("assassincross", "Assassin Cross", "AX", ThiefBranch),
        Job("guillotinecross", "Guillotine Cross", "GC", ThiefBranch),
        Job("shadowcross", "Shadow Cross", "SX", ThiefBranch),
        Job("rogue", "Rogue", "RO", ThiefBranch),
        Job("stalker", "Stalker", "ST", ThiefBranch),
        Job("shadowchaser", "Shadow Chaser", "SD", ThiefBranch),
        Job("abysschaser", "Abyss Chaser", "AY", ThiefBranch),
        Job("druid", "Druid", "DR", DruidBranch),
        Job("karnos", "Karnos", "KA", DruidBranch),
        Job("alitea", "Alitea", "AT", DruidBranch),
        Job("taekwon", "Taekwon", "TK", TaekwonBranch, "TaeKwon", "Taekwon Kid"),
        Job("stargladiator", "Star Gladiator", "GL", TaekwonBranch),
        Job("staremperor", "Star Emperor", "SE", TaekwonBranch),
        Job("skyemperor", "Sky Emperor", "SK", TaekwonBranch),
        Job("soullinker", "Soul Linker", "SL", TaekwonBranch),
        Job("soulreaper", "Soul Reaper", "SR", TaekwonBranch),
        Job("soulascetic", "Soul Ascetic", "SA", TaekwonBranch),
        Job("gunslinger", "Gunslinger", "GS", GunslingerBranch),
        Job("rebellion", "Rebellion", "RB", GunslingerBranch),
        Job("nightwatch", "Night Watch", "NW", GunslingerBranch),
        Job("ninja", "Ninja", "NJ", NinjaBranch),
        Job("kagerou", "Kagerou", "KG", NinjaBranch, "Kagero"),
        Job("shinkiro", "Shinkiro", "SI", NinjaBranch),
        Job("oboro", "Oboro", "OB", NinjaBranch),
        Job("shiranui", "Shiranui", "SF", NinjaBranch),
        Job("supernovice", "Super Novice", "SP", SuperNoviceBranch, "SuperNovice"),
        Job("expandedsupernovice", "Expanded Super Novice", "ES", SuperNoviceBranch, "Super Novice E", "Expanded SuperNovice"),
        Job("hypernovice", "Hyper Novice", "HY", SuperNoviceBranch),
        Job("summoner", "Summoner", "SM", SummonerBranch),
        Job("spirithandler", "Spirit Handler", "SH", SummonerBranch),
    ];

    static readonly Dictionary<string, JobIcon> ByNormalizedName = BuildIndex();

    // Discord drops the large image when a missing small_image key is sent.
    static readonly HashSet<string> UploadedKeys = new(StringComparer.Ordinal)
    {
        "abysschaser", "acolyte", "alchemist", "alitea", "archbishop", "archer", "archmage",
        "assassin", "assassincross", "bard", "biolo", "blacksmith", "cardinal", "champion",
        "clown", "creator", "crusader", "dancer", "dragonknight", "elementalmaster",
        "expandedsupernovice", "genetic", "guillotinecross", "gunslinger", "gypsy",
        "highacolyte", "higharcher", "highmage", "highmerchant", "highnovice", "highpriest",
        "highswordsman", "highthief", "highwizard", "hunter", "hypernovice", "imperialguard",
        "inquisitor", "kagerou", "knight", "lordknight", "mage", "mechanic", "meister",
        "merchant", "minstrel", "monk", "nightwatch", "ninja", "novice", "oboro", "paladin",
        "priest", "professor", "ranger", "rebellion", "rogue", "royalguard", "runeknight",
        "sage", "shadowchaser", "shadowcross", "shinkiro", "shiranui", "skyemperor", "sniper",
        "sorcerer", "soulascetic", "soullinker", "soulreaper", "spirithandler", "stalker",
        "staremperor", "stargladiator", "summoner", "supernovice", "sura", "swordsman",
        "taekwon", "thief", "troubadour", "trouvere", "wanderer", "warlock", "whitesmith",
        "windhawk", "wizard",
    };

    public static bool TryResolve(string? job, out JobIcon icon)
    {
        icon = null!;
        if (string.IsNullOrWhiteSpace(job))
        {
            return false;
        }

        return ByNormalizedName.TryGetValue(Normalize(job), out icon!);
    }

    public static bool TryGetUploadedBadge(string? job, out string assetKey, out string displayName)
    {
        assetKey = "";
        displayName = "";
        if (!TryResolve(job, out var icon) || !UploadedKeys.Contains(icon.AssetKey))
        {
            return false;
        }

        assetKey = icon.AssetKey;
        displayName = icon.DisplayName;
        return true;
    }

    public static void MarkUploaded(IEnumerable<string> assetKeys)
    {
        foreach (var key in assetKeys)
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                UploadedKeys.Add(key.Trim().ToLowerInvariant());
            }
        }
    }

    public static IReadOnlyCollection<string> UploadedAssetKeys => UploadedKeys;

    static JobIcon Job(string assetKey, string displayName, string monogram, Color branchColor, params string[] aliases) =>
        new(assetKey, displayName, monogram, branchColor, aliases);

    static Dictionary<string, JobIcon> BuildIndex()
    {
        var index = new Dictionary<string, JobIcon>(StringComparer.Ordinal);
        foreach (var icon in All)
        {
            Add(index, icon.DisplayName, icon);
            Add(index, icon.AssetKey, icon);
            foreach (var alias in icon.Aliases)
            {
                Add(index, alias, icon);
            }
        }

        return index;
    }

    static void Add(Dictionary<string, JobIcon> index, string name, JobIcon icon)
    {
        var normalized = Normalize(name);
        if (normalized.Length == 0)
        {
            return;
        }

        if (index.TryGetValue(normalized, out var existing) && existing.AssetKey != icon.AssetKey)
        {
            throw new InvalidOperationException($"Job alias '{name}' maps to both {existing.AssetKey} and {icon.AssetKey}.");
        }

        index[normalized] = icon;
    }

    public static string Normalize(string job)
    {
        var builder = new StringBuilder(job.Length);
        foreach (var character in job)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToUpperInvariant(character));
            }
        }

        return builder.ToString();
    }
}
