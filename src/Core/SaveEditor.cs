// Text-level edits on a decoded SiiNunit save.
// Field locations (verified on Leandro's real save + TS-SE-Tool source):
//  - money_account            -> "bank" block (unique in the file)
//  - experience_points        -> "economy" block (player XP; NOT bus_experience_points)
//  - skills (adr, long_dist…) -> "economy" block, right after experience_points
//  - garages                  -> one "garage : garage.<city>" block per garage
// Garage status values (TS-SE-Tool, Garages.GetStatusString + DataManipulation.PrepareGarages):
//  0 = not owned (arrays empty), 6 = tiny (1 slot), 2 = small (3 slots), 3 = large (5 slots).
//  When growing, vehicles/drivers arrays are padded with "null"; trailers are NOT resized.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PainelKings.Core
{
    public sealed class SiiDocument
    {
        private static readonly Regex HeaderRe = new Regex(@"^(\S+) : (\S+) \{$", RegexOptions.Compiled);
        private static readonly Regex FieldRe = new Regex(@"^ ([A-Za-z0-9_]+)(?:\[(\d+)\])?: (.*)$", RegexOptions.Compiled);

        private sealed class Block
        {
            public string HeaderLine;
            public string Name;
            public string Id;
            public List<string> Lines = new List<string>(); // inner lines only
        }

        private readonly List<object> _segments = new List<object>(); // string (raw line) or Block
        private readonly List<Block> _blocks = new List<Block>();

        private SiiDocument() { }

        public static SiiDocument Parse(string text)
        {
            var doc = new SiiDocument();
            string[] lines = text.Split('\n');
            int i = 0;
            while (i < lines.Length)
            {
                Match m = HeaderRe.Match(lines[i]);
                if (m.Success)
                {
                    var block = new Block { HeaderLine = lines[i], Name = m.Groups[1].Value, Id = m.Groups[2].Value };
                    i++;
                    while (i < lines.Length && lines[i] != "}")
                    {
                        block.Lines.Add(lines[i]);
                        i++;
                    }
                    if (i < lines.Length) i++; // skip closing "}"
                    doc._segments.Add(block);
                    doc._blocks.Add(block);
                }
                else
                {
                    doc._segments.Add(lines[i]);
                    i++;
                }
            }
            return doc;
        }

        public string ToText()
        {
            var outLines = new List<string>();
            foreach (object seg in _segments)
            {
                if (seg is string s) outLines.Add(s);
                else if (seg is Block b)
                {
                    outLines.Add(b.HeaderLine);
                    outLines.AddRange(b.Lines);
                    outLines.Add("}");
                }
            }
            return string.Join("\n", outLines);
        }

        private Block FindBlock(string name)
        {
            return _blocks.FirstOrDefault(b => b.Name == name);
        }

        private static int FindFieldLine(Block block, string field)
        {
            for (int i = 0; i < block.Lines.Count; i++)
            {
                Match m = FieldRe.Match(block.Lines[i]);
                if (m.Success && m.Groups[1].Value == field && !m.Groups[2].Success)
                    return i;
            }
            return -1;
        }

        private static long? GetLongField(Block block, string field)
        {
            if (block == null) return null;
            int idx = FindFieldLine(block, field);
            if (idx < 0) return null;
            Match m = FieldRe.Match(block.Lines[idx]);
            if (long.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v))
                return v;
            return null;
        }

        private static void SetLongField(Block block, string field, long value)
        {
            int idx = FindFieldLine(block, field);
            if (idx < 0) throw new InvalidOperationException($"campo {field} não encontrado");
            block.Lines[idx] = $" {field}: {value.ToString(CultureInfo.InvariantCulture)}";
        }

        // ---------- money (bank block) ----------
        public long? GetMoney() => GetLongField(FindBlock("bank"), "money_account");

        public void SetMoney(long value)
        {
            Block bank = FindBlock("bank") ?? throw new InvalidOperationException("bloco bank não encontrado");
            SetLongField(bank, "money_account", value);
        }

        // ---------- XP / skills (economy block) ----------
        public long? GetExperience() => GetLongField(FindBlock("economy"), "experience_points");

        // ETS2 level thresholds (TS-SE-Tool Globals.PlayerLevelUps, ETS2 branch).
        private static readonly int[] LevelSteps =
        {
            200, 500, 700, 900, 1000, 1100, 1300, 1600, 1700, 2100, 2300, 2600, 2700,
            2900, 3000, 3100, 3400, 3700, 4000, 4300, 4600, 4700, 4900, 5200, 5700, 5900,
            6000, 6200, 6600, 6800
        };

        /// <summary>Player level for a given XP (port of TS-SE-Tool Economy.getLvl).</summary>
        public static int LevelForXp(long xp)
        {
            int currentLvl = 0;
            long threshold = 0;
            int finalStep = LevelSteps[LevelSteps.Length - 1];
            foreach (int step in LevelSteps)
            {
                threshold += step;
                if (xp < threshold) return currentLvl;
                currentLvl++;
            }
            while (true)
            {
                threshold += finalStep;
                if (xp < threshold) return currentLvl;
                currentLvl++;
            }
        }

        /// <summary>XP that puts the player at the given level (port of TS-SE-Tool setPlayerExp).</summary>
        public static long XpForLevel(int level)
        {
            if (level < 0) level = 0;
            if (level > 150) level = 150;
            long experience = 0;
            for (int i = 0; i < level; i++)
                experience += i < LevelSteps.Length ? LevelSteps[i] : LevelSteps[LevelSteps.Length - 1];
            experience += (level < LevelSteps.Length ? LevelSteps[level] : LevelSteps[LevelSteps.Length - 1]) - 1;
            return experience;
        }

        /// <summary>XP used by the "XP e habilidades no máximo" button: level 150 (TS-SE cap).</summary>
        public static long MaxXp => XpForLevel(150);

        private static readonly string[] SkillFields =
        {
            // truck skills
            "adr", "long_dist", "heavy", "fragile", "urgent", "mechanical",
            // eco driving (also a coach skill)
            "ecodriving",
            // coach (Coaches DLC) skills
            "long_duty", "tight_schedule", "satisfaction_decrease", "low_acceleration", "satisfaction_increase"
        };

        public const int MaxSkillRank = 6;

        public sealed class XpSkillsResult
        {
            public long OldXp;
            public long NewXp;
            public int SkillsMaxed;
        }

        public XpSkillsResult MaxXpAndSkills()
        {
            Block eco = FindBlock("economy") ?? throw new InvalidOperationException("bloco economy não encontrado");
            long oldXp = GetLongField(eco, "experience_points") ?? 0;
            SetLongField(eco, "experience_points", MaxXp);
            int maxed = 0;
            foreach (string skill in SkillFields)
            {
                int idx = FindFieldLine(eco, skill);
                if (idx >= 0)
                {
                    eco.Lines[idx] = $" {skill}: {MaxSkillRank}";
                    maxed++;
                }
            }
            return new XpSkillsResult { OldXp = oldXp, NewXp = MaxXp, SkillsMaxed = maxed };
        }

        // ---------- garages ----------
        public int GarageCount => _blocks.Count(b => b.Name == "garage");

        public int GaragesOwned => _blocks.Count(b => b.Name == "garage" && (GetLongField(b, "status") ?? 0) != 0);

        public sealed class GarageResult
        {
            public int Total;
            public int Changed;
            public int AlreadyLarge;
        }

        private sealed class ParsedArray
        {
            public List<string> Entries = new List<string>(); // index order, "null" for empty
        }

        private static ParsedArray ParseArray(Block block, string field)
        {
            var entries = new SortedDictionary<int, string>();
            foreach (string line in block.Lines)
            {
                Match m = FieldRe.Match(line);
                if (m.Success && m.Groups[1].Value == field && m.Groups[2].Success)
                    entries[int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)] = m.Groups[3].Value;
            }
            var arr = new ParsedArray();
            for (int i = 0; i < entries.Count; i++)
                arr.Entries.Add(entries.TryGetValue(i, out string v) ? v : "null");
            return arr;
        }

        private static List<string> ResizePreserving(List<string> entries, int capacity)
        {
            var result = new List<string>();
            for (int i = 0; i < capacity; i++)
                result.Add(i < entries.Count ? entries[i] : "null");
            return result;
        }

        private static List<string> ArrayLines(string field, List<string> entries)
        {
            var lines = new List<string> { $" {field}: {entries.Count}" };
            for (int i = 0; i < entries.Count; i++)
                lines.Add($" {field}[{i}]: {entries[i]}");
            return lines;
        }

        /// <summary>
        /// Buy/upgrade every garage to Large (status 3, 5 slots), TS-SE-Tool style:
        /// vehicles/drivers resized to 5 preserving existing entries; trailers untouched.
        /// </summary>
        public GarageResult BuyAllGarages()
        {
            const int largeStatus = 3;
            const int largeCapacity = 5;
            var result = new GarageResult();
            foreach (Block block in _blocks.Where(b => b.Name == "garage"))
            {
                result.Total++;
                long status = GetLongField(block, "status") ?? 0;
                ParsedArray vehicles = ParseArray(block, "vehicles");
                ParsedArray drivers = ParseArray(block, "drivers");
                ParsedArray trailers = ParseArray(block, "trailers");
                List<string> newVehicles = ResizePreserving(vehicles.Entries, largeCapacity);
                List<string> newDrivers = ResizePreserving(drivers.Entries, largeCapacity);
                bool changed = status != largeStatus
                    || !newVehicles.SequenceEqual(vehicles.Entries)
                    || !newDrivers.SequenceEqual(drivers.Entries);
                if (!changed) { result.AlreadyLarge++; continue; }

                // Rebuild: arrays first (vehicles, drivers, trailers), then the other
                // lines in their original order, with status replaced.
                var newLines = new List<string>();
                newLines.AddRange(ArrayLines("vehicles", newVehicles));
                newLines.AddRange(ArrayLines("drivers", newDrivers));
                newLines.AddRange(ArrayLines("trailers", trailers.Entries));
                foreach (string line in block.Lines)
                {
                    Match m = FieldRe.Match(line);
                    if (!m.Success) { newLines.Add(line); continue; }
                    string fname = m.Groups[1].Value;
                    if (fname == "vehicles" || fname == "drivers" || fname == "trailers")
                        continue; // already re-emitted
                    if (fname == "status" && !m.Groups[2].Success)
                    {
                        newLines.Add($" status: {largeStatus}");
                        continue;
                    }
                    newLines.Add(line);
                }
                block.Lines = newLines;
                result.Changed++;
            }
            return result;
        }
    }
}
