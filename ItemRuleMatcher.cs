using System;
using System.Collections.Generic;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices
{
    /// <summary>Fast, allocation-free matcher for item whitelist/blacklist rules (IDs, names, and context tags).</summary>
    internal sealed class ItemRuleMatcher
    {
        public static readonly ItemRuleMatcher Empty = new(Array.Empty<string>());

        private readonly HashSet<string> ExactKeys;
        private readonly string[] ContextTags;

        public int RuleCount { get; }

        public ItemRuleMatcher(IEnumerable<string>? rules)
        {
            this.ExactKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tags = new List<string>();
            var seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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
                    else
                    {
                        this.ExactKeys.Add(normalized);
                    }
                }
            }

            this.ContextTags = tags.Count > 0 ? tags.ToArray() : Array.Empty<string>();
            this.RuleCount = this.ExactKeys.Count + this.ContextTags.Length;
        }

        public bool Matches(SObject item)
        {
            if (this.RuleCount == 0)
                return false;

            if (this.ExactKeys.Count > 0)
            {
                if (!string.IsNullOrEmpty(item.QualifiedItemId) && this.ExactKeys.Contains(item.QualifiedItemId))
                    return true;

                if (!string.IsNullOrEmpty(item.ItemId) && this.ExactKeys.Contains(item.ItemId))
                    return true;

                if (!string.IsNullOrEmpty(item.Name) && this.ExactKeys.Contains(item.Name))
                    return true;

                if (!string.IsNullOrEmpty(item.DisplayName) && this.ExactKeys.Contains(item.DisplayName))
                    return true;
            }

            for (int i = 0; i < this.ContextTags.Length; i++)
            {
                if (item.HasContextTag(this.ContextTags[i]))
                    return true;
            }

            return false;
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
    }
}
