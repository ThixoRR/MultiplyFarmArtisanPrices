using System;
using System.Collections.Generic;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices
{
    internal enum RuleSpecificity
    {
        None = 0,
        Tag = 1,
        BaseId = 2,
        Exact = 3,
        FlavoredId = 4
    }

    /// <summary>Fast, allocation-free matcher for item whitelist/blacklist rules (IDs, flavored IDs, names, and context tags).</summary>
    internal sealed class ItemRuleMatcher
    {
        public static readonly ItemRuleMatcher Empty = new(Array.Empty<string>());

        private readonly HashSet<string> ExactKeys;
        private readonly Dictionary<string, HashSet<string>> FlavoredKeys;
        private readonly string[] ContextTags;

        public int RuleCount { get; }

        public ItemRuleMatcher(IEnumerable<string>? rules)
        {
            this.ExactKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            this.FlavoredKeys = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var tags = new List<string>();
            var seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int flavoredCount = 0;

            if (rules is not null)
            {
                foreach (string raw in rules)
                {
                    string normalized = NormalizeRule(raw);
                    if (normalized.Length == 0)
                        continue;

                    if (normalized.StartsWith("tag:", StringComparison.OrdinalIgnoreCase))
                    {
                        string tag = normalized[4..].Trim();
                        if (tag.Length > 0 && seenTags.Add(tag))
                            tags.Add(tag);
                    }
                    else if (TryParseFlavoredRule(normalized, out string baseKey, out string preservedId))
                    {
                        if (!this.FlavoredKeys.TryGetValue(baseKey, out HashSet<string>? preservedIds))
                        {
                            preservedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            this.FlavoredKeys[baseKey] = preservedIds;
                        }

                        if (preservedIds.Add(preservedId))
                            flavoredCount++;
                    }
                    else
                    {
                        this.ExactKeys.Add(normalized);
                    }
                }
            }

            this.ContextTags = tags.Count > 0 ? tags.ToArray() : Array.Empty<string>();
            this.RuleCount = this.ExactKeys.Count + flavoredCount + this.ContextTags.Length;
        }

        public bool Matches(SObject item)
        {
            return this.GetMatchSpecificity(item) != RuleSpecificity.None;
        }

        public RuleSpecificity GetMatchSpecificity(SObject item)
        {
            if (this.RuleCount == 0)
                return RuleSpecificity.None;

            string? preservedId = GetPreservedItemId(item);
            bool isFlavored = preservedId is not null;

            if (isFlavored && this.FlavoredKeys.Count > 0)
            {
                if (!string.IsNullOrEmpty(item.QualifiedItemId) &&
                    this.FlavoredKeys.TryGetValue(item.QualifiedItemId, out HashSet<string>? byQualified) &&
                    byQualified.Contains(preservedId!))
                {
                    return RuleSpecificity.FlavoredId;
                }

                if (!string.IsNullOrEmpty(item.ItemId) &&
                    this.FlavoredKeys.TryGetValue(item.ItemId, out HashSet<string>? byItemId) &&
                    byItemId.Contains(preservedId!))
                {
                    return RuleSpecificity.FlavoredId;
                }
            }

            if (this.ExactKeys.Count > 0)
            {
                if ((!string.IsNullOrEmpty(item.Name) && this.ExactKeys.Contains(item.Name)) ||
                    (!string.IsNullOrEmpty(item.DisplayName) && this.ExactKeys.Contains(item.DisplayName)))
                {
                    return RuleSpecificity.Exact;
                }

                if ((!string.IsNullOrEmpty(item.QualifiedItemId) && this.ExactKeys.Contains(item.QualifiedItemId)) ||
                    (!string.IsNullOrEmpty(item.ItemId) && this.ExactKeys.Contains(item.ItemId)))
                {
                    return isFlavored ? RuleSpecificity.BaseId : RuleSpecificity.Exact;
                }
            }

            for (int i = 0; i < this.ContextTags.Length; i++)
            {
                if (item.HasContextTag(this.ContextTags[i]))
                    return RuleSpecificity.Tag;
            }

            return RuleSpecificity.None;
        }

        public static string? GetPreservedItemId(SObject item)
        {
            string? raw = item.GetPreservedItemId();
            if (string.IsNullOrWhiteSpace(raw) || raw == "-1")
                return null;

            string cleaned = StripObjectQualifier(raw.Trim());
            return cleaned.Length > 0 ? cleaned : null;
        }

        public static bool TryParseFlavoredRule(string? raw, out string baseKey, out string preservedId)
        {
            baseKey = string.Empty;
            preservedId = string.Empty;

            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string trimmed = raw.Trim();
            if (trimmed.StartsWith("tag:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("context:", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            int slashIndex = trimmed.IndexOf('/');
            if (slashIndex <= 0 || slashIndex >= trimmed.Length - 1)
                return false;

            // Only treat a single '/' with non-spaced ID tokens as a flavored rule (e.g. "(O)348/268").
            if (trimmed.IndexOf('/', slashIndex + 1) >= 0)
                return false;

            string left = trimmed[..slashIndex].Trim();
            string right = StripObjectQualifier(trimmed[(slashIndex + 1)..].Trim());
            if (left.Length == 0 || right.Length == 0)
                return false;

            if (left.IndexOf(' ') >= 0 || right.IndexOf(' ') >= 0)
                return false;

            baseKey = left;
            preservedId = right;
            return true;
        }

        public static string NormalizeRule(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string trimmed = raw.Trim().Trim('"', '\'').Trim();
            if (trimmed.Length == 0)
                return string.Empty;

            if (trimmed.StartsWith("context:", StringComparison.OrdinalIgnoreCase))
            {
                string tag = trimmed[8..].Trim();
                return tag.Length > 0 ? $"tag:{tag}" : string.Empty;
            }

            if (trimmed.StartsWith("tag:", StringComparison.OrdinalIgnoreCase))
            {
                string tag = trimmed[4..].Trim();
                return tag.Length > 0 ? $"tag:{tag}" : string.Empty;
            }

            if (TryParseFlavoredRule(trimmed, out string baseKey, out string preservedId))
                return $"{baseKey}/{preservedId}";

            return trimmed;
        }

        public static List<string> SanitizeRuleList(IEnumerable<string>? rawRules)
        {
            var result = new List<string>();
            if (rawRules is null)
                return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in rawRules)
            {
                string normalized = NormalizeRule(raw);
                if (normalized.Length > 0 && seen.Add(normalized))
                    result.Add(normalized);
            }

            return result;
        }

        private static string StripObjectQualifier(string id)
        {
            return id.StartsWith("(O)", StringComparison.OrdinalIgnoreCase)
                ? id[3..].Trim()
                : id;
        }
    }
}
