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
            MissingMemberHandling = MissingMemberHandling.Error,
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            CheckAdditionalContent = true
        };

        internal static string Serialize(object data) =>
            JsonConvert.SerializeObject(data, Formatting.Indented, Settings);

        internal static T ReadStrict<T>(string json) where T : class =>
            ReadRoot(json).ToObject<T>(JsonSerializer.Create(Settings)) ??
            throw new InvalidDataException("Expected a JSON object.");

        private static JObject ReadRoot(string json)
        {
            using (var reader = new JsonTextReader(new StringReader(json))
                { DateParseHandling = DateParseHandling.None, MaxDepth = 32 })
            {
                var root = JObject.Load(reader, new JsonLoadSettings
                    { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new InvalidDataException("Unexpected content after JSON.");
                // Json.NET also binds property names case-insensitively.
                foreach (var node in root.DescendantsAndSelf())
                {
                    if (!(node is JObject obj)) continue;
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var member in obj.Properties())
                        if (!names.Add(member.Name))
                            throw new InvalidDataException("Ambiguous JSON member.");
                }
                return root;
            }
        }

        private static JObject ReadFactoryFile(string json)
        {
            var root = ReadRoot(json);
            var version = root.GetValue("version", StringComparison.OrdinalIgnoreCase);
            if (version != null && (version.Type != JTokenType.Integer || version.ToString() != "1"))
                throw new InvalidDataException("Unsupported factory file version. Expected version 1.");
            return root;
        }

        // A missing file can be created. Other read failures must propagate.
        internal static string ReadOptional(string path)
        {
            try { return File.ReadAllText(path); }
            catch (FileNotFoundException) { return null; }
        }

        internal static void RequireUnchanged(string path, string expectedJson)
        {
            if (!string.Equals(ReadOptional(path), expectedJson, StringComparison.Ordinal))
                throw new IOException("File changed on disk. Reload before saving.");
        }

        // Stage in the same directory. A first save must never replace an existing file.
        internal static void WriteAtomic(string path, string json, string expectedJson)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write);
            try
            {
                using (stream)
                using (var writer = new StreamWriter(stream)) writer.Write(json);
                if (expectedJson == null) File.Move(temp, path);
                else
                {
                    RequireUnchanged(path, expectedJson);
                    File.Replace(temp, path, null);
                }
            }
            finally { File.Delete(temp); }
        }

        internal static RtsFactoriesConfig ReadPresets(string json)
        {
            var root = ReadFactoryFile(json);
            if (!(root["factoryPresets"] is JObject presets))
                throw new InvalidDataException("Missing factory preset dictionary.");
            foreach (var preset in presets.Properties())
                if (preset.Value is JObject fields && fields.GetValue("presetName", StringComparison.OrdinalIgnoreCase) != null)
                    throw new InvalidDataException("Preset names must be dictionary keys.");
            var data = root.ToObject<PresetFile>(JsonSerializer.Create(Settings));
            var config = new RtsFactoriesConfig { version = data.version, settings = data.settings };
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
            var root = ReadFactoryFile(json);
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
