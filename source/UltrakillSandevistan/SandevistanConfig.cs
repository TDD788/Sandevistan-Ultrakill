using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Wrapper around BepInEx ConfigFile so Configgy (and BepInEx's own config UI)
/// can see and edit the settings, while keeping the same SandevistanConfig.ConfigEntry
/// API used by the in-game menu and the plugin.
/// </summary>
internal static class SandevistanConfig
{
    private static ConfigFile _config;
    private static readonly Dictionary<string, object> _entries = new Dictionary<string, object>();

    public static string FilePath => _config != null ? _config.ConfigFilePath : null;

    public static void Initialize(ConfigFile config)
    {
        if (config == null)
            throw new ArgumentNullException(nameof(config));

        _config = config;
        _entries.Clear();
    }

    // Backward-compat overload (old code passed dll directory). Uses BepInEx config dir.
    public static void Initialize(string dllDirectory)
    {
        try
        {
            string configDir = BepInEx.Paths.ConfigPath;
            Initialize(new ConfigFile(Path.Combine(configDir, "com.sadevgod.sandevistan.cfg"), true));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Sandevistan] Config init failed: " + ex.Message);
        }
    }

    private static string SectionKey(string section, string key) => section + "\0" + key;

    public static T Get<T>(string section, string key, T defaultValue)
    {
        try
        {
            string sk = SectionKey(section, key);
            if (_entries.TryGetValue(sk, out object boxed) && boxed is ConfigEntry<T> typed)
                return typed.Value;
            return defaultValue;
        }
        catch
        {
            return defaultValue;
        }
    }

    public static void Set<T>(string section, string key, T value)
    {
        try
        {
            string sk = SectionKey(section, key);
            if (_entries.TryGetValue(sk, out object boxed) && boxed is ConfigEntry<T> typed)
                typed.Value = value;
        }
        catch
        {
        }
    }

    public static bool TrySetFromString(string section, string key, string value)
    {
        try
        {
            string sk = SectionKey(section, key);
            if (!_entries.TryGetValue(sk, out object boxed) || value == null)
                return false;

            if (boxed is ConfigEntry<string> stringEntry)
            {
                stringEntry.Value = value;
                return true;
            }

            if (boxed is ConfigEntry<bool> boolEntry && bool.TryParse(value, out bool boolValue))
            {
                boolEntry.Value = boolValue;
                return true;
            }

            if (boxed is ConfigEntry<KeyCode> keyEntry
                && Enum.TryParse(value, true, out KeyCode keyCode)
                && Enum.IsDefined(typeof(KeyCode), keyCode))
            {
                keyEntry.Value = keyCode;
                return true;
            }

            if (boxed is ConfigEntry<float> floatEntry
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatValue)
                && !float.IsNaN(floatValue)
                && !float.IsInfinity(floatValue))
            {
                floatEntry.Value = floatValue;
                return true;
            }

            if (boxed is ConfigEntry<int> intEntry
                && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue))
            {
                intEntry.Value = intValue;
                return true;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[Sandevistan] Could not import config value " + section + "." + key + ": " + exception.Message);
        }

        return false;
    }

    public static ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, params object[] args)
    {
        try
        {
            if (_config == null)
                throw new InvalidOperationException("SandevistanConfig not initialized");

            string sk = SectionKey(section, key);
            if (_entries.TryGetValue(sk, out object existing))
            {
                if (existing is ConfigEntry<T> existingTyped)
                    return existingTyped;

                throw new InvalidOperationException(
                    "The setting is already bound with a different type: " + section + "." + key);
            }

            ConfigDescription description = null;
            string plainDescription = null;
            foreach (object arg in args)
            {
                if (arg is ConfigDescription cd) { description = cd; break; }
                if (arg is string s) plainDescription = s;
            }

            BepInEx.Configuration.ConfigEntry<T> raw;
            if (description != null)
                raw = _config.Bind(section, key, defaultValue, description);
            else if (plainDescription != null)
                raw = _config.Bind(section, key, defaultValue, plainDescription);
            else
                raw = _config.Bind(section, key, defaultValue);

            var wrapped = new ConfigEntry<T>(raw);
            _entries[sk] = wrapped;
            return wrapped;
        }
        catch (Exception ex)
        {
            // Never bind a failed entry to a second ConfigFile: that value would
            // appear editable but would not be part of the plugin's real config.
            Debug.LogError("[Sandevistan] Config bind failed for " + section + "." + key + ": " + ex);
            throw;
        }
    }

    public static void OnChanged<T>(string section, string key, Action<object> listener)
    {
        try
        {
            string sk = SectionKey(section, key);
            if (_entries.TryGetValue(sk, out object boxed) && boxed is ConfigEntry<T> typed)
                typed.SettingChanged += listener;
        }
        catch
        {
        }
    }

    public static void Load()
    {
        try { _config?.Reload(); } catch { }
    }

    public static void Save()
    {
        try { _config?.Save(); } catch (Exception ex) { Debug.LogWarning("[Sandevistan] Config save failed: " + ex.Message); }
    }

    public static List<(string Section, string Key, string Value, Type Type, string DefaultValue)> GetAllEntries()
    {
        var result = new List<(string, string, string, Type, string)>();
        try
        {
            if (_config == null) return result;
            foreach (var kv in _config)
            {
                var def = kv.Key;
                var entry = kv.Value;
                string value = entry.BoxedValue != null
                    ? Convert.ToString(entry.BoxedValue, CultureInfo.InvariantCulture)
                    : "";
                string defValue = entry.DefaultValue != null
                    ? Convert.ToString(entry.DefaultValue, CultureInfo.InvariantCulture)
                    : "";
                Type type = entry.SettingType ?? typeof(string);
                result.Add((def.Section, def.Key, value, type, defValue));
            }
        }
        catch
        {
        }
        return result;
    }

    public static string Describe(string section, string key)
    {
        ConfigDefinition definition = new ConfigDefinition(section, key);
        if (_config != null && _config.ContainsKey(definition))
            return _config[definition].Description?.Description ?? "";
        return "";
    }

    public static void Reset(string section, string key)
    {
        try
        {
            string sk = SectionKey(section, key);
            if (_entries.TryGetValue(sk, out object boxed))
            {
                var mi = boxed.GetType().GetMethod("ResetToDefault");
                if (mi != null) mi.Invoke(boxed, null);
            }
        }
        catch
        {
        }
    }

    public static void ResetSection(string section)
    {
        try
        {
            if (_config == null) return;
            foreach (var kv in _config)
            {
                if (kv.Key.Section == section)
                    Reset(kv.Key.Section, kv.Key.Key);
            }
        }
        catch
        {
        }
    }

    // --- Named config profiles (stored in a separate JSON file so they never
    // pollute the active settings or the template cfg validated on release) ---
    private static string ProfilesPath
    {
        get
        {
            string dir = _config != null
                ? Path.GetDirectoryName(_config.ConfigFilePath) ?? BepInEx.Paths.ConfigPath
                : BepInEx.Paths.ConfigPath;
            return Path.Combine(dir, "com.sadevgod.sandevistan.profiles.json");
        }
    }

    /// <summary>Snapshot of every current config entry, saved under <paramref name="name"/>.</summary>
    public static void SaveProfile(string name)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var all = GetAllEntries();
            var profiles = JsonToProfiles(FileExists(ProfilesPath) ? File.ReadAllText(ProfilesPath) : null);
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in all)
                values[e.Section + "." + e.Key] = e.Value;
            profiles[name.Trim()] = values;
            File.WriteAllText(ProfilesPath, ProfilesToJson(profiles));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Sandevistan] Save profile failed: " + ex.Message);
        }
    }

    /// <summary>Applies a saved profile's values to the active config and saves it.</summary>
    public static void LoadProfile(string name)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var profiles = JsonToProfiles(FileExists(ProfilesPath) ? File.ReadAllText(ProfilesPath) : null);
            if (!profiles.TryGetValue(name.Trim(), out var values)) return;
            foreach (var kv in values)
            {
                int dot = kv.Key.IndexOf('.');
                if (dot < 0) continue;
                TrySetFromString(kv.Key.Substring(0, dot), kv.Key.Substring(dot + 1), kv.Value);
            }
            Save();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Sandevistan] Load profile failed: " + ex.Message);
        }
    }

    /// <summary>Removes a saved profile.</summary>
    public static void DeleteProfile(string name)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var profiles = JsonToProfiles(FileExists(ProfilesPath) ? File.ReadAllText(ProfilesPath) : null);
            if (!profiles.Remove(name.Trim())) return;
            File.WriteAllText(ProfilesPath, ProfilesToJson(profiles));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Sandevistan] Delete profile failed: " + ex.Message);
        }
    }

    /// <summary>Saved profile names, sorted.</summary>
    public static List<string> ListProfiles()
    {
        try
        {
            if (!FileExists(ProfilesPath)) return new List<string>();
            var profiles = JsonToProfiles(File.ReadAllText(ProfilesPath));
            var names = new List<string>(profiles.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }
        catch
        {
            return new List<string>();
        }
    }

    private static bool FileExists(string path)
    {
        try { return File.Exists(path); } catch { return false; }
    }

    private static string JsonEscape(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    private static string ProfilesToJson(Dictionary<string, Dictionary<string, string>> profiles)
    {
        var sb = new StringBuilder();
        sb.Append("{ \"profiles\": {");
        bool first = true;
        foreach (var kv in profiles)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append('"').Append(JsonEscape(kv.Key)).Append("\": {");
            bool first2 = true;
            foreach (var kv2 in kv.Value)
            {
                if (!first2) sb.Append(',');
                first2 = false;
                sb.Append('"').Append(JsonEscape(kv2.Key)).Append("\": \"").Append(JsonEscape(kv2.Value)).Append('"');
            }
            sb.Append('}');
        }
        sb.Append("} }");
        return sb.ToString();
    }

    private static Dictionary<string, Dictionary<string, string>> JsonToProfiles(string json)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(json)) return result;
        int p = 0;
        SkipWhitespace(json, ref p);
        ExpectChar(json, ref p, '{');
        SkipWhitespace(json, ref p);
        ReadString(json, ref p); // "profiles"
        SkipWhitespace(json, ref p);
        ExpectChar(json, ref p, ':');
        SkipWhitespace(json, ref p);
        ExpectChar(json, ref p, '{');
        SkipWhitespace(json, ref p);
        while (p < json.Length && json[p] != '}')
        {
            string name = ReadString(json, ref p);
            SkipWhitespace(json, ref p);
            ExpectChar(json, ref p, ':');
            SkipWhitespace(json, ref p);
            ExpectChar(json, ref p, '{');
            SkipWhitespace(json, ref p);
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            while (p < json.Length && json[p] != '}')
            {
                string key = ReadString(json, ref p);
                SkipWhitespace(json, ref p);
                ExpectChar(json, ref p, ':');
                SkipWhitespace(json, ref p);
                string val = ReadString(json, ref p);
                values[key] = val;
                SkipWhitespace(json, ref p);
                if (p < json.Length && json[p] == ',') { p++; continue; }
                break;
            }
            ExpectChar(json, ref p, '}');
            result[name] = values;
            SkipWhitespace(json, ref p);
            if (p < json.Length && json[p] == ',') { p++; continue; }
            break;
        }
        ExpectChar(json, ref p, '}');
        return result;
    }

    private static void SkipWhitespace(string json, ref int p)
    {
        while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
    }

    private static void ExpectChar(string json, ref int p, char c)
    {
        SkipWhitespace(json, ref p);
        if (p < json.Length && json[p] == c) p++;
    }

    private static string ReadString(string json, ref int p)
    {
        SkipWhitespace(json, ref p);
        var sb = new StringBuilder();
        if (p < json.Length && json[p] == '"') p++;
        while (p < json.Length && json[p] != '"')
        {
            char c = json[p++];
            if (c == '\\' && p < json.Length)
            {
                char esc = json[p++];
                sb.Append(esc switch
                {
                    '"' => '"',
                    '\\' => '\\',
                    '/' => '/',
                    'b' => '\b',
                    'f' => '\f',
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    _ => esc
                });
            }
            else
            {
                sb.Append(c);
            }
        }
        if (p < json.Length && json[p] == '"') p++;
        return sb.ToString();
    }

    public sealed class ConfigEntry<T>
    {
        private readonly BepInEx.Configuration.ConfigEntry<T> _inner;
        private Action<object> _listeners;

        internal ConfigEntry(BepInEx.Configuration.ConfigEntry<T> inner)
        {
            _inner = inner;
            _inner.SettingChanged += (s, e) =>
            {
                var l = _listeners;
                if (l != null)
                {
                    try { l(_inner.Value); } catch { }
                }
            };
        }

        public T Value
        {
            get => _inner != null ? _inner.Value : default(T);
            set { if (_inner != null) _inner.Value = value; }
        }

        public void ResetToDefault()
        {
            if (_inner == null) return;
            try { _inner.BoxedValue = _inner.DefaultValue; }
            catch { try { _inner.Value = (T)_inner.DefaultValue; } catch { } }
        }

        public event Action<object> SettingChanged
        {
            add { _listeners += value; }
            remove { _listeners -= value; }
        }

        public string Key => _inner != null ? _inner.Definition.Key : null;
        public string Section => _inner != null ? _inner.Definition.Section : null;
        public BepInEx.Configuration.ConfigEntry<T> Inner => _inner;
    }
}
