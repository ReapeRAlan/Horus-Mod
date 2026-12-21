using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HorusMod.Economy
{
    // The Unity player can drop nested fields when serializing plugin types.
    // Keep the published JSON layout, including presets keyed by their display name.
    internal static class RtsPersistence
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MaxDepth = 32,
            TypeNameHandling = TypeNameHandling.None,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            CheckAdditionalContent = true
        };

        internal static string Serialize(object data) =>
            JsonConvert.SerializeObject(data, Formatting.Indented, Settings);

        internal static T Deserialize<T>(string json) where T : class =>
            JsonConvert.DeserializeObject<T>(json, Settings) ??
            throw new InvalidDataException("Expected a JSON object.");

        internal static RtsFactoriesConfig ReadPresets(string json)
        {
            var data = Deserialize<PresetFile>(json);
            var config = new RtsFactoriesConfig { version = data.version, settings = data.settings };
            if (data.factoryPresets == null) return config;
            foreach (var entry in data.factoryPresets)
            {
                if (string.IsNullOrWhiteSpace(entry.Key) || entry.Value == null)
                    throw new InvalidDataException("Invalid factory preset.");
                entry.Value.presetName = entry.Key;
                config.factoryPresets.Add(entry.Value);
            }
            return config;
        }

        internal static string WritePresets(RtsFactoriesConfig config)
        {
            var data = new PresetFile { version = config.version, settings = config.settings };
            foreach (var preset in config.factoryPresets)
                data.factoryPresets.Add(preset.presetName, preset);
            return Serialize(data);
        }

        internal static SerializableFactoryList ReadInstances(string json)
        {
            var root = Deserialize<JObject>(json);
            // Older Unity builds wrote only the version. This is not an explicit empty list.
            if (root["factories"] == null && root["version"] != null && root.Count == 1) return null;
            if (!(root["factories"] is JArray)) throw new InvalidDataException("Missing factory list.");
            var data = root.ToObject<SerializableFactoryList>(JsonSerializer.Create(Settings));
            if (data?.factories == null) throw new InvalidDataException("Invalid factory list.");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var factory in data.factories)
                if (string.IsNullOrWhiteSpace(factory?.id) || !ids.Add(factory.id))
                    throw new InvalidDataException("Expected a unique ID for every factory.");
            return data;
        }

        // A mode switch must not reload, reset timers or duplicate the building of a live factory.
        internal static bool ShouldRestore(bool initialized, int liveCount) => !initialized && liveCount == 0;

        // An edited preset must not retroactively change an existing factory's building.
        internal static string SavedVisual(string saved, string preset) =>
            string.IsNullOrWhiteSpace(saved) ? preset : saved;

        private sealed class PresetFile
        {
            public int version = 1;
            public RtsFactoriesSettings settings = new RtsFactoriesSettings();
            public Dictionary<string, FactoryPreset> factoryPresets = new Dictionary<string, FactoryPreset>();
        }
    }
}
