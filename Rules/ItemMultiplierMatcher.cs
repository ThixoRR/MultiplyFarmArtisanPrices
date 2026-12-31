using System;
using System.Collections.Generic;
using MultiplyFarmArtisanPrices.Models;
using SObject = StardewValley.Object;

namespace MultiplyFarmArtisanPrices.Rules
{
    /// <summary>Fast, allocation-free matcher for per-item custom multipliers (<c>ItemMultipliers</c>).</summary>
    internal sealed class ItemMultiplierMatcher
    {
        public static readonly ItemMultiplierMatcher Empty = new(null);

        private readonly Dictionary<string, float> ExactKeys;
        private readonly Dictionary<string, Dictionary<string, float>> FlavoredKeys;
        private readonly (string Tag, float Multiplier)[] ContextTags;

        public int RuleCount { get; }

        public ItemMultiplierMatcher(IDictionary<string, float>? rules)
        {
            this.ExactKeys = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            this.FlavoredKeys = new Dictionary<string, Dictionary<string, float>>(StringComparer.OrdinalIgnoreCase);
            var tags = new List<(string Tag, float Multiplier)>();
            var tagIndexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int flavoredCount = 0;

            if (rules is not null)
            {
                foreach ((string rawKey, float rawMultiplier) in rules)
                {
                    if (!float.IsFinite(rawMultiplier))
                        continue;

                    string normalized = ItemRuleMatcher.NormalizeRule(rawKey);
                    if (normalized.Length == 0)
                        continue;

                    float multiplier = PricingSettings.ClampMultiplier(rawMultiplier);

                    if (normalized.StartsWith("tag:", StringComparison.OrdinalIgnoreCase))
                    {
                        string tag = normalized[4..].Trim();
                        if (tag.Length == 0)
                            continue;

                        if (tagIndexByName.TryGetValue(tag, out int existingIndex))
                        {
                            tags[existingIndex] = (tag, multiplier);
                        }
                        else
                        {
                            tagIndexByName[tag] = tags.Count;
                            tags.Add((tag, multiplier));
                        }
                    }
                    else if (ItemRuleMatcher.TryParseFlavoredRule(normalized, out string baseKey, out string preservedId))
                    {
                        if (!this.FlavoredKeys.TryGetValue(baseKey, out Dictionary<string, float>? preservedMap))
                        {
                            preservedMap = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
                            this.FlavoredKeys[baseKey] = preservedMap;
                        }

                        if (!preservedMap.ContainsKey(preservedId))
                            flavoredCount++;

                        preservedMap[preservedId] = multiplier;
                    }
                    else
                    {
                        this.ExactKeys[normalized] = multiplier;
                    }
                }
            }

            this.ContextTags = tags.Count > 0 ? tags.ToArray() : Array.Empty<(string, float)>();
            this.RuleCount = this.ExactKeys.Count + flavoredCount + this.ContextTags.Length;
        }

        public RuleSpecificity TryGetMultiplier(SObject item, out float multiplier)
        {
            multiplier = 0f;
            if (this.RuleCount == 0)
                return RuleSpecificity.None;

            string? preservedId = ItemRuleMatcher.GetPreservedItemId(item);
            bool isFlavored = preservedId is not null;

            if (isFlavored && this.FlavoredKeys.Count > 0)
            {
                if (!string.IsNullOrEmpty(item.QualifiedItemId) &&
                    this.FlavoredKeys.TryGetValue(item.QualifiedItemId, out Dictionary<string, float>? byQualified) &&
                    byQualified.TryGetValue(preservedId!, out multiplier))
                {
                    return RuleSpecificity.FlavoredId;
                }

                if (!string.IsNullOrEmpty(item.ItemId) &&
                    this.FlavoredKeys.TryGetValue(item.ItemId, out Dictionary<string, float>? byItemId) &&
                    byItemId.TryGetValue(preservedId!, out multiplier))
                {
                    return RuleSpecificity.FlavoredId;
                }
            }

            if (this.ExactKeys.Count > 0)
            {
                if (!string.IsNullOrEmpty(item.Name) && this.ExactKeys.TryGetValue(item.Name, out multiplier))
                    return RuleSpecificity.Exact;

                if (!string.IsNullOrEmpty(item.DisplayName) && this.ExactKeys.TryGetValue(item.DisplayName, out multiplier))
                    return RuleSpecificity.Exact;

                if (!string.IsNullOrEmpty(item.QualifiedItemId) && this.ExactKeys.TryGetValue(item.QualifiedItemId, out multiplier))
                    return isFlavored ? RuleSpecificity.BaseId : RuleSpecificity.Exact;

                if (!string.IsNullOrEmpty(item.ItemId) && this.ExactKeys.TryGetValue(item.ItemId, out multiplier))
                    return isFlavored ? RuleSpecificity.BaseId : RuleSpecificity.Exact;
            }

            for (int i = 0; i < this.ContextTags.Length; i++)
            {
                if (item.HasContextTag(this.ContextTags[i].Tag))
                {
                    multiplier = this.ContextTags[i].Multiplier;
                    return RuleSpecificity.Tag;
                }
            }

            multiplier = 0f;
            return RuleSpecificity.None;
        }

        public static Dictionary<string, float> SanitizeMultiplierMap(IDictionary<string, float>? rawRules)
        {
            var result = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            if (rawRules is null)
                return result;

            foreach ((string rawKey, float rawMultiplier) in rawRules)
            {
                if (!float.IsFinite(rawMultiplier))
                    continue;

                string normalized = ItemRuleMatcher.NormalizeRule(rawKey);
                if (normalized.Length == 0)
                    continue;

                result[normalized] = PricingSettings.ClampMultiplier(rawMultiplier);
            }

            return result;
        }

        public static bool RemoveRule(Dictionary<string, float> map, string normalizedRule)
        {
            var keysToRemove = new List<string>();
            foreach (string key in map.Keys)
            {
                if (key.Equals(normalizedRule, StringComparison.OrdinalIgnoreCase))
                    keysToRemove.Add(key);
            }

            foreach (string key in keysToRemove)
                map.Remove(key);

            return keysToRemove.Count > 0;
        }

        public static void RemoveMatchingItemRules(Dictionary<string, float> map, SObject item)
        {
            if (map.Count == 0)
                return;

            var keysToRemove = new List<string>();
            foreach (string key in map.Keys)
            {
                if (ItemRuleMatcher.IsSpecificMatchForItem(key, item))
                    keysToRemove.Add(key);
            }

            foreach (string key in keysToRemove)
                map.Remove(key);
        }
    }
}
