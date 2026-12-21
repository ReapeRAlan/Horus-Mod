using System;
using System.Collections.Generic;
using HorusMod.Core;
using HorusMod.Loadouts;
using HorusMod.Placement;
using NuclearOption.SavedMission;
using UnityEngine;
using LiveryMode = HorusMod.Core.HorusManager.AircraftLiveryMode;

namespace HorusMod.Spawning
{
    // A plan is resolved once, on the authoritative spawn path, with the actual
    // model and HQ. A concrete snapshot (duplicate/undo) never carries a plan.
    internal sealed class AircraftSpawnPlan
    {
        private readonly PlacementOptions choices;

        internal AircraftSpawnPlan(PlacementOptions choices) => this.choices = choices;

        internal static AircraftLiverySelection SelectLivery(AircraftParameters parameters,
            FactionHQ hq, LiveryMode mode, int index, bool preview = false)
        {
            var skins = parameters?.liveries;
            Faction faction = hq != null ? hq.faction : null;
            return AircraftLiverySelection.Choose(mode, index, skins?.Count ?? 0, i =>
            {
                var skin = skins[i];
                if (skin == null) return LiveryMatch.Unavailable;
                if (skin.faction == null) return LiveryMatch.Unassigned;
                return faction != null && skin.faction == faction ? LiveryMatch.Faction : LiveryMatch.Other;
            }, n => preview ? 0 : UnityEngine.Random.Range(0, n));
        }

        internal LoadoutApplyResult Resolve(AircraftDefinition definition, FactionHQ hq,
            int hardpointCount, AircraftSpawnOptions output)
        {
            AircraftParameters parameters = definition.aircraftParameters;
            var fallback = new List<string>();
            LiveryMode mode = choices == null ? LiveryMode.Random : (LiveryMode)choices.AircraftLiveryMode;
            AircraftLiverySelection skin = SelectLivery(parameters, hq, mode, choices?.SelectedLiveryIndex ?? 0);
            output.Livery = new LiveryKey(skin.Index);
            if (skin.Warning != null) fallback.Add(skin.Warning);

            LoadoutSourceKind source = choices?.AircraftLoadoutSource ?? LoadoutSourceKind.RandomStandardPreset;
            LoadoutApplyResult selected = null;
            if (source == LoadoutSourceKind.RandomStandardPreset)
                selected = HorusLoadoutService.ResolveRandomStandardForSpawn(definition, hq);
            else if (choices?.AircraftLoadoutDraft?.Source == source)
            {
                LoadoutDraft draft = choices.AircraftLoadoutDraft;
                if (source == LoadoutSourceKind.StandardPreset)
                {
                    // A previously selected preset may have been disabled since
                    // the editor was opened. Never reinterpret a filtered row.
                    if (int.TryParse(draft.SourceId, out int nativeIndex))
                        selected = HorusLoadoutService.ResolveStandardForSpawn(definition, hq, nativeIndex);
                }
                else selected = HorusLoadoutService.ResolveForSpawn(definition, hq, draft);
            }
            else if (source == LoadoutSourceKind.Default)
                selected = HorusLoadoutService.ResolveDefaultForSpawn(definition, hq);

            if (selected == null || !selected.Success)
            {
                fallback.Add(selected?.Message ?? "Selection unavailable.");
                // Never turn a failed selection into a random weapon change. Only
                // accept a faithfully resolved, non-nuclear, cargo-free default.
                Loadout original = parameters?.DefaultPlayerLoadout;
                bool safeDefault = HorusLoadoutService.SafeForAutomation(original, parameters?.DefaultFuelLevel ?? 1f);
                selected = safeDefault ? HorusLoadoutService.ResolveDefaultForSpawn(definition, hq) : null;
                if (selected != null && selected.Success && HorusLoadoutService.SameMounts(original, selected.ResolvedLoadout))
                    fallback.Add("Using default loadout.");
                else
                {
                    float fuel = parameters?.DefaultFuelLevel ?? 1f;
                    var empty = new LoadoutDraft(definition.jsonKey, LoadoutSourceKind.CustomHardpoints,
                        new string[hardpointCount], fuel >= 0f && fuel <= 1f ? fuel : 1f, -1, "empty-fallback", "Empty fallback");
                    selected = HorusLoadoutService.ResolveForSpawn(definition, hq, empty);
                    fallback.Add("Using empty hardpoints.");
                }
            }
            output.Fallback = string.Join(" ", fallback);
            return selected;
        }
    }
}
