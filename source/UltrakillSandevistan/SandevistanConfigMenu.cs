using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// In-game configuration menu built on top of SandevistanConfig. It reads and
/// writes the same BepInEx ConfigFile entries used by the plugin and Thorn.
/// </summary>
internal sealed class SandevistanConfigMenu
{
    private const float Width = 1280f;
    private const float Height = 660f;
    private const float RowHeight = 68f;
    private const float PreviewWidth = 364f;

    private static readonly string[] SectionOrder =
    {
        "Controls", "Time", "Energy", "Cyberpsychosis", "Enemies", "Combat",
        "Visuals", "Trail", "Camera", "Audio", "Performance", "Debug"
    };

    private static readonly Color Back = new Color(0.035f, 0.04f, 0.07f, 0.97f);
    private static readonly Color Panel = new Color(0.075f, 0.085f, 0.13f, 1f);
    private static readonly Color Yellow = new Color(0.99f, 0.93f, 0.2f, 1f);
    private static readonly Color Cyan = new Color(0.1f, 0.9f, 1f, 1f);
    private static readonly Color Red = new Color(1f, 0.15f, 0.35f, 1f);
    private static readonly Color Dim = new Color(0.62f, 0.68f, 0.78f, 1f);

    private readonly SandevistanConfig.ConfigEntry<KeyCode> _menuKey;
    private readonly SandevistanConfig.ConfigEntry<KeyCode> _toggleKey;
    private readonly List<string> _sections = new List<string>();

    private readonly SandevistanConfigPreview _preview;
    private GUIStyle _title, _label, _small, _button, _tab, _field, _slider, _thumb;
    private Texture2D _white, _fieldBack, _thumbBack;
    private string _capturing;
    private Vector2 _scroll;
    private string _section = "Controls";
    private string _search = "";
    private string _notice = "";
    private float _openedAt;
    private float _previousTimeScale;
    private CursorLockMode _previousLock;
    private bool _previousCursor;
    private bool _typing;

    internal bool IsOpen { get; private set; }

    internal SandevistanConfigMenu(SandevistanConfig.ConfigEntry<KeyCode> menuKey, SandevistanConfig.ConfigEntry<KeyCode> toggleKey)
    {
        _menuKey = menuKey;
        _toggleKey = toggleKey;
        _preview = new SandevistanConfigPreview();
    }

    internal void Open()
    {
        if (IsOpen)
        {
            return;
        }
        IsOpen = true;
        _openedAt = Time.unscaledTime;
        _notice = "";
        _capturing = null;
        _previousLock = Cursor.lockState;
        _previousCursor = Cursor.visible;
        _previousTimeScale = Time.timeScale;
        SandevistanGameBridge.SetPaused(true);
        SandevistanGameBridge.SetPlayerInputLocked(true);
        Enforce();
    }

    internal void Close()
    {
        if (!IsOpen)
        {
            return;
        }
        IsOpen = false;
        _capturing = null;
        SandevistanConfig.Save();
        SandevistanGameBridge.SetPlayerInputLocked(false);
        SandevistanGameBridge.SetPaused(false);
        if (!SandevistanGameBridge.GamePaused())
        {
            Time.timeScale = _previousTimeScale;
            Cursor.lockState = _previousLock;
            Cursor.visible = _previousCursor;
        }
    }

    internal void Enforce()
    {
        if (!IsOpen)
        {
            return;
        }
        SandevistanGameBridge.SetPaused(true);
        SandevistanGameBridge.SetPlayerInputLocked(true);
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    internal void HandleInput()
    {
        if (_capturing != null)
        {
            CaptureKey();
            return;
        }
        if (Input.GetKeyDown(_menuKey.Value) && !(IsOpen && _typing))
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }
        Enforce();
    }

    private void CaptureKey()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            _capturing = null;
            return;
        }
        foreach (KeyCode key in (KeyCode[])Enum.GetValues(typeof(KeyCode)))
        {
            if (key == KeyCode.None || key == KeyCode.Mouse0 || !Input.GetKeyDown(key))
            {
                continue;
            }
            int sep = _capturing.IndexOf('\0');
            string capSection = sep >= 0 ? _capturing.Substring(0, sep) : _section;
            string capKey = sep >= 0 ? _capturing.Substring(sep + 1) : _capturing;

            bool conflict = (capKey == "ConfigMenuKey" && key == _toggleKey.Value) ||
                (capKey == "ToggleKey" && key == _menuKey.Value);
            if (conflict)
            {
                _notice = key + " is already used by the other Sandevistan key.";
            }
            else
            {
                SandevistanConfig.Set(capSection, capKey, key);
                _notice = "";
            }
            _capturing = null;
            return;
        }
    }

    internal void Draw()
    {
        if (!IsOpen)
        {
            return;
        }
        EnsureStyles();
        Matrix4x4 matrix = GUI.matrix;
        Color color = GUI.color;
        int depth = GUI.depth;
        GUI.depth = -1000;

        float intro = SandevistanFx.EaseOutCubic((Time.unscaledTime - _openedAt) / 0.22f);
        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.65f * intro));

        float scale = Mathf.Min(Screen.height / 720f, Screen.width / 1320f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        Rect window = new Rect((Screen.width / scale - Width) * 0.5f,
            (Screen.height / scale - Height) * 0.5f + (1f - intro) * 30f, Width, Height);
        GUI.color = new Color(1f, 1f, 1f, intro);

        DrawChrome(window);

        Text(new Rect(window.xMax - 400f, window.y + 24f, 60f, 26f), "Search", _small, Dim);
        GUI.SetNextControlName("sandevistan.search");
        _search = GUI.TextField(new Rect(window.xMax - 340f, window.y + 24f, 260f, 26f), _search, _field);
        if (Button(new Rect(window.xMax - 62f, window.y + 24f, 42f, 26f), "X", Red))
        {
            Close();
        }

        if (IsOpen)
        {
            DrawTabs(new Rect(window.x + 20f, window.y + 84f, 190f, window.height - 130f));
            DrawRows(new Rect(window.x + 224f, window.y + 84f, window.width - 256f - PreviewWidth, window.height - 130f));
            _preview.Draw(new Rect(window.xMax - 20f - PreviewWidth, window.y + 84f, PreviewWidth, window.height - 130f),
                PreviewSection(), _small, _white);
            string footer = _capturing != null ? "Press a key (Esc cancels)"
                : _notice.Length > 0 ? _notice
                : _menuKey.Value + " closes and saves. Changes apply live.";
            Text(new Rect(window.x + 20f, window.yMax - 34f, 700f, 22f), footer, _small, _capturing != null || _notice.Length > 0 ? Yellow : Dim);
        }
        for (float y = window.y + 4f; y < window.yMax - 30f; y += 4f)
        {
            Fill(new Rect(window.x, y, window.width, 1f), new Color(0f, 0f, 0f, 0.13f));
        }
        _typing = GUI.GetNameOfFocusedControl().StartsWith("sandevistan.");

        // Eat mouse clicks inside the menu so they don't reach the game.
        Event current = Event.current;
        if (IsOpen && current.isMouse && window.Contains(current.mousePosition))
        {
            current.Use();
        }

        GUI.matrix = matrix;
        GUI.color = color;
        GUI.depth = depth;
    }

    private string PreviewSection()
    {
        if (_search.Length == 0)
        {
            return _section;
        }
        var found = VisibleEntries();
        return found.Count > 0 ? found[0].section : _section;
    }

    private void CutPanel(Rect r, Color color, float cut)
    {
        Fill(new Rect(r.x, r.y, r.width, r.height - cut), color);
        for (float i = 0f; i < cut; i += 2f)
        {
            Fill(new Rect(r.x, r.yMax - cut + i, r.width - i - 2f, 2f), color);
        }
    }

    private void DrawChrome(Rect window)
    {
        float t = Time.unscaledTime;
        CutPanel(new Rect(window.x + 6f, window.y + 6f, window.width, window.height), new Color(Red.r, Red.g, Red.b, 0.35f), 36f);
        CutPanel(window, Back, 36f);
        Fill(new Rect(window.x, window.y, window.width, 4f), Yellow);
        Fill(new Rect(window.x, window.y, 4f, window.height - 36f), Yellow);
        Fill(new Rect(window.x, window.yMax - 2f, window.width - 36f, 2f), Cyan);
        Fill(new Rect(window.x + 20f, window.y + 74f, window.width - 40f, 1f), Cyan);
        for (int stripe = 0; stripe < 14; stripe++)
        {
            for (int slice = 0; slice < 10; slice++)
            {
                Fill(new Rect(window.x + 370f + stripe * 18f + (9 - slice) * 1.2f, window.y + 30f + slice * 2f, 8f, 2f),
                    new Color(Yellow.r, Yellow.g, Yellow.b, 0.75f));
            }
        }

        bool glitch = t % 3.5f < 0.14f;
        float shift = glitch ? Mathf.Sin(t * 90f) * 7f : 0f;
        Text(new Rect(window.x + 23f + shift, window.y + 14f, 340f, 40f), "SANDEVISTAN", _title, Red);
        Text(new Rect(window.x + 17f - shift, window.y + 14f, 340f, 40f), "SANDEVISTAN", _title, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f));
        Text(new Rect(window.x + 20f, window.y + 14f, 340f, 40f), "SANDEVISTAN", _title, Yellow);
        Text(new Rect(window.x + 22f, window.y + 50f, 340f, 18f),
            SandevistanCyberFx.Corrupt("MILITECH NEURAL IMPLANT // CONFIG", glitch ? 0.2f : 0f), _small, Cyan);
        Text(new Rect(window.xMax - 330f, window.yMax - 30f, 280f, 18f),
            "SYS.ONLINE  0x" + (0xA000 + (int)(t * 6f) % 0x0FFF).ToString("X4"), _small, Red);
    }

    private void DrawTabs(Rect area)
    {
        RefreshSections();
        float y = area.y;
        int number = 0;
        foreach (string section in _sections)
        {
            number++;
            bool selected = _search.Length == 0 && section == _section;
            Rect rect = new Rect(area.x, y, area.width, 34f);
            CutPanel(rect, selected ? Yellow : Panel, 10f);
            Fill(new Rect(rect.x, rect.y, selected ? 6f : 2f, rect.height), selected ? Red : Cyan);
            if (GUI.Button(rect, "", _tab))
            {
                _section = section;
                _search = "";
                _scroll = Vector2.zero;
                GUI.FocusControl(null);
            }
            Text(new Rect(rect.x + 14f, rect.y, rect.width, rect.height), number.ToString("00") + " // " + section.ToUpperInvariant(), _label, selected ? Color.black : Color.white);
            y += 38f;
        }
    }

    private void RefreshSections()
    {
        if (_sections.Count > 0)
        {
            return;
        }
        HashSet<string> found = new HashSet<string>();
        foreach (var entry in SandevistanConfig.GetAllEntries())
        {
            found.Add(entry.Section);
        }
        foreach (string section in SectionOrder)
        {
            if (found.Remove(section))
            {
                _sections.Add(section);
            }
        }
        _sections.AddRange(found);
    }

    private List<(string section, string key, string value, Type type, string def)> VisibleEntries()
    {
        var result = new List<(string, string, string, Type, string)>();
        foreach (var entry in SandevistanConfig.GetAllEntries())
        {
            bool match = _search.Length == 0
                ? entry.Section == _section
                : (entry.Section + " " + entry.Key).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;
            if (match)
            {
                result.Add((entry.Section, entry.Key, entry.Value, entry.Type, entry.DefaultValue));
            }
        }
        return result;
    }

    private void DrawRows(Rect area)
    {
        var entries = VisibleEntries();
        if (_search.Length == 0 && Button(new Rect(area.xMax - 150f, area.y - 30f, 150f, 24f), "Reset section", Panel))
        {
            SandevistanConfig.ResetSection(_section);
            _notice = "Section reset to defaults.";
        }

        Rect content = new Rect(0f, 0f, area.width - 20f, entries.Count * RowHeight);
        _scroll = GUI.BeginScrollView(area, _scroll, content);
        for (int i = 0; i < entries.Count; i++)
        {
            DrawRow(entries[i], new Rect(0f, i * RowHeight, content.width, RowHeight - 6f));
        }
        GUI.EndScrollView();
    }

    private void DrawRow((string section, string key, string value, Type type, string def) entry, Rect row)
    {
        string key = entry.key;
        string section = entry.section;
        string currentValue = entry.value;

        CutPanel(row, row.Contains(Event.current.mousePosition) ? new Color(0.11f, 0.13f, 0.2f, 1f) : Panel, 10f);

        string name = Humanize(key);
        if (_search.Length > 0)
        {
            name = section + " / " + name;
        }
        // Amarillo: valor distinto al default (cambiado por el usuario).
        bool isDefault = string.Equals(currentValue, entry.def, StringComparison.OrdinalIgnoreCase);
        Text(new Rect(row.x + 14f, row.y + 6f, 290f, 20f), name, _label, isDefault ? Color.white : Yellow);

        // Use real type from config entry when available; fall back to parsing.
        Type valueType = entry.type ?? typeof(string);
        if (valueType == typeof(object) || valueType == typeof(string))
        {
            // Try to infer from value for string-typed entries.
            if (bool.TryParse(currentValue, out _)) valueType = typeof(bool);
            else if (int.TryParse(currentValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) valueType = typeof(int);
            else if (float.TryParse(currentValue, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) valueType = typeof(float);
            else if (Enum.TryParse(typeof(KeyCode), currentValue, true, out _)) valueType = typeof(KeyCode);
        }

        Rect controlRect = new Rect(row.x + 318f, row.y + 16f, 250f, 28f);

        if (valueType == typeof(bool))
        {
            bool on = currentValue == "1" || currentValue.Equals("true", StringComparison.OrdinalIgnoreCase);
            Rect track = new Rect(controlRect.x, controlRect.y + 2f, 66f, 24f);
            Fill(track, on ? Cyan : new Color(0.22f, 0.25f, 0.34f, 1f));
            Fill(new Rect(track.x + (on ? 44f : 3f), track.y + 3f, 19f, 18f), on ? Color.black : Dim);
            if (GUI.Button(track, "", _tab))
            {
                SandevistanConfig.Set(section, key, !on);
            }
            Text(new Rect(controlRect.x + 78f, controlRect.y + 4f, 60f, 20f), on ? "ON" : "OFF", _label, on ? Cyan : Dim);
        }
        else if (valueType == typeof(KeyCode))
        {
            if (Button(controlRect, currentValue, Back))
            {
                _capturing = section + "\0" + key;
                _notice = "";
                GUI.FocusControl(null);
            }
        }
        else if (valueType == typeof(float) || valueType == typeof(double))
        {
            float number;
            if (!float.TryParse(currentValue, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) number = 0f;
            GetRange(section, key, false, out float min, out float max);
            float clamped = Mathf.Clamp(number, min, max);
            Text(new Rect(controlRect.x, controlRect.y - 2f, 38f, 14f), min.ToString("0.##", CultureInfo.InvariantCulture), _small, Dim);
            Text(new Rect(controlRect.x + 150f, controlRect.y - 2f, 38f, 14f), max.ToString("0.##", CultureInfo.InvariantCulture), _small, Dim);
            float next = Slider(new Rect(controlRect.x, controlRect.y + 6f, controlRect.width, controlRect.height), clamped, min, max);
            if (!Mathf.Approximately(next, number))
            {
                SandevistanConfig.Set(section, key, next);
                number = next;
            }
            GUI.SetNextControlName("sandevistan.num." + section + "." + key);
            string numText = GUI.TextField(new Rect(controlRect.x + 196f, controlRect.y + 2f, 58f, 24f), number.ToString("0.###", CultureInfo.InvariantCulture), _field);
            if (numText != number.ToString("0.###", CultureInfo.InvariantCulture) && float.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out float typed))
            {
                typed = Mathf.Clamp(typed, min, max);
                if (!Mathf.Approximately(typed, number))
                    SandevistanConfig.Set(section, key, typed);
            }
        }
        else if (valueType == typeof(int))
        {
            int number;
            if (!int.TryParse(currentValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) number = 0;
            GetRange(section, key, true, out float min, out float max);
            int clamped = Mathf.Clamp(number, (int)min, (int)max);
            Text(new Rect(controlRect.x, controlRect.y - 2f, 38f, 14f), ((int)min).ToString(), _small, Dim);
            Text(new Rect(controlRect.x + 150f, controlRect.y - 2f, 38f, 14f), ((int)max).ToString(), _small, Dim);
            int next = Mathf.RoundToInt(Slider(new Rect(controlRect.x, controlRect.y + 6f, controlRect.width, controlRect.height), clamped, min, max));
            if (next != number)
            {
                SandevistanConfig.Set(section, key, next);
                number = next;
            }
            GUI.SetNextControlName("sandevistan.num." + section + "." + key);
            string numText = GUI.TextField(new Rect(controlRect.x + 196f, controlRect.y + 2f, 58f, 24f), number.ToString(), _field);
            if (numText != number.ToString() && int.TryParse(numText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed))
            {
                typed = Mathf.Clamp(typed, (int)min, (int)max);
                if (typed != number)
                    SandevistanConfig.Set(section, key, typed);
            }
        }
        else if (section == "Trail" && key == "VisualPreset")
        {
            string[] presets = { "Minima", "Media", "Alta", "EdgeRunners" };
            string normalizedPreset = currentValue switch
            {
                "Minimal" or "Low" => "Minima",
                "Balanced" or "Medium" => "Media",
                "High" or "Ultra" => "Alta",
                "Cyberpsycho" => "EdgeRunners",
                _ => currentValue
            };
            int idx = Array.IndexOf(presets, normalizedPreset);
            if (idx < 0) idx = 1;
            if (GUI.Button(new Rect(controlRect.x, controlRect.y, 28f, 28f), "<", _tab))
            {
                idx = (idx - 1 + presets.Length) % presets.Length;
                SandevistanConfig.Set(section, key, presets[idx]);
            }
            Text(new Rect(controlRect.x + 34f, controlRect.y + 4f, 130f, 20f), presets[idx], _label, Yellow);
            if (GUI.Button(new Rect(controlRect.x + 170f, controlRect.y, 28f, 28f), ">", _tab))
            {
                idx = (idx + 1) % presets.Length;
                SandevistanConfig.Set(section, key, presets[idx]);
            }
        }
        else
        {
            GUI.SetNextControlName("sandevistan." + section + "." + key);
            string edited = GUI.TextField(controlRect, currentValue ?? "", 64, _field);
            if (edited != currentValue)
            {
                SandevistanConfig.Set(section, key, edited);
            }
        }

        if (Button(new Rect(row.xMax - 50f, row.y + 18f, 44f, 24f), "↻", new Color(0.18f, 0.08f, 0.1f, 1f)))
        {
            SandevistanConfig.Reset(section, key);
            _notice = "Reset: " + name;
        }
    }

    private static void GetRange(string section, string key, bool integer, out float min, out float max)
    {
        // Rangos realistas por clave (coinciden con los AcceptableValueRange del plugin).
        switch (section + "." + key)
        {
            case "Time.EnemyWorldRatio": min = 0.01f; max = 0.9f; return;
            case "Time.PlayerSpeedRatio": min = 0.4f; max = 1f; return;
            case "Enemies.SandevistanChance": min = 0f; max = 1f; return;
            case "Cyberpsychosis.Chance": min = 0f; max = 1f; return;
            case "Cyberpsychosis.CyberpsychosisPlayerSpeed": min = 0.4f; max = 2f; return;
            case "Cyberpsychosis.DurationSeconds": min = 1f; max = 300f; return;
            case "Cyberpsychosis.LockoutSeconds": min = 1f; max = 120f; return;
            case "Cyberpsychosis.HallucinationFrequencyBonus": min = 0f; max = 100f; return;
            case "Cyberpsychosis.MaxHallucinations": min = 1f; max = 20f; return;
            case "Combat.CoinRedirectDelaySeconds": min = 0f; max = 2f; return;
            case "Energy.CapacitySeconds": min = 1f; max = 60f; return;
            case "Energy.RechargeSeconds": min = 1f; max = 120f; return;
            case "Trail.SampleInterval": min = 0.02f; max = 0.2f; return;
            case "Trail.AfterimageLifetime": min = 0.08f; max = 2f; return;
            case "Trail.AfterimageCount": min = 1f; max = 150f; return;
            case "Trail.AfterimageSpacing": min = 0.05f; max = 2f; return;
            case "Trail.AfterimageOpacity": min = 0f; max = 1f; return;
            case "Trail.Intensity": min = 0.5f; max = 3f; return;
            case "Trail.FadeExponent": min = 0.5f; max = 4f; return;
            case "Trail.AfterimageFadeDistance": min = 0f; max = 100f; return;
            case "Trail.AfterimageOffsetX": min = -5f; max = 5f; return;
            case "Trail.AfterimageOffsetY": min = -5f; max = 5f; return;
            case "Trail.AfterimageOffsetZ": min = -5f; max = 5f; return;
            case "Trail.AfterimagePitch": min = -45f; max = 45f; return;
            case "Trail.AfterimageYaw": min = -45f; max = 45f; return;
            case "Trail.AfterimageRoll": min = -45f; max = 45f; return;
            case "Trail.AfterimageScale": min = 0.1f; max = 3f; return;
            case "Visuals.ChromaticAberrationIntensity": min = 0f; max = 1f; return;
            case "Visuals.ScreenTearIntensity": min = 0f; max = 1f; return;
            case "Visuals.AfterimageTrailMultiplier": min = 0.5f; max = 3f; return;
            case "Audio.Volume": min = 0f; max = 1f; return;
            case "Visuals.ActivationFlashIntensity": min = 0f; max = 1f; return;
            case "Camera.SandevistanFov": min = 0f; max = 4f; return;
            case "Performance.Quality": min = 1f; max = 4f; return;
            case "Visuals.TemporalFilterStrength": min = 0f; max = 0.5f; return;
            case "Camera.AfterimageCameraClearance": min = 0.1f; max = 1.5f; return;
            case "Visuals.GlitchStrength": min = 0f; max = 1f; return;
            case "Visuals.CyberFxIntensity": min = 0f; max = 1f; return;
            default:
                if (integer) { min = 0f; max = 100f; }
                else { min = 0f; max = 10f; }
                return;
        }
    }

    private float Slider(Rect rect, float value, float min, float max)
    {
        Fill(new Rect(rect.x, rect.y + 12f, 188f, 4f), new Color(0.22f, 0.25f, 0.34f, 1f));
        Fill(new Rect(rect.x, rect.y + 12f, 188f * Mathf.InverseLerp(min, max, value), 4f), Cyan);
        return GUI.HorizontalSlider(new Rect(rect.x, rect.y + 5f, 188f, 18f), value, min, max, _slider, _thumb);
    }

    private static string Humanize(string key)
    {
        StringBuilder result = new StringBuilder(key.Length + 6);
        for (int i = 0; i < key.Length; i++)
        {
            if (i > 0 && char.IsUpper(key[i]) && !char.IsUpper(key[i - 1]))
            {
                result.Append(' ');
            }
            result.Append(key[i]);
        }
        return result.ToString();
    }

    private void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = new Color(color.r, color.g, color.b, color.a * previous.a);
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }

    private static void Text(Rect rect, string text, GUIStyle style, Color color)
    {
        Color previous = GUI.color;
        GUI.color = new Color(color.r, color.g, color.b, color.a * previous.a);
        GUI.Label(rect, text, style);
        GUI.color = previous;
    }

    private bool Button(Rect rect, string caption, Color background)
    {
        Fill(rect, rect.Contains(Event.current.mousePosition) ? Color.Lerp(background, Cyan, 0.35f) : background);
        return GUI.Button(rect, caption, _button);
    }

    private static Texture2D Solid(Color color)
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void EnsureStyles()
    {
        if (_title != null && _white != null)
        {
            return;
        }
        _white = Solid(Color.white);
        _fieldBack = Solid(new Color(0.02f, 0.025f, 0.045f, 1f));
        _thumbBack = Solid(Yellow);
        _title = Style(GUI.skin.label, 30, FontStyle.Bold, TextAnchor.UpperLeft);
        _label = Style(GUI.skin.label, 14, FontStyle.Bold, TextAnchor.MiddleLeft);
        _small = Style(GUI.skin.label, 11, FontStyle.Normal, TextAnchor.UpperLeft);
        _small.wordWrap = true;
        _small.clipping = TextClipping.Clip;
        _button = Style(GUI.skin.label, 13, FontStyle.Bold, TextAnchor.MiddleCenter);
        _tab = new GUIStyle();
        _field = Style(GUI.skin.textField, 13, FontStyle.Normal, TextAnchor.MiddleLeft);
        _field.normal.background = _field.focused.background = _field.hover.background = _fieldBack;
        _field.focused.textColor = _field.hover.textColor = Color.white;
        _slider = new GUIStyle { fixedHeight = 18f };
        _thumb = new GUIStyle { fixedWidth = 10f, fixedHeight = 18f };
        _thumb.normal.background = _thumb.hover.background = _thumb.active.background = _thumbBack;
    }

    private static GUIStyle Style(GUIStyle source, int size, FontStyle font, TextAnchor anchor)
    {
        GUIStyle style = new GUIStyle(source) { fontSize = size, fontStyle = font, alignment = anchor };
        style.normal.textColor = Color.white;
        return style;
    }

    internal void Destroy()
    {
        Close();
        foreach (Texture2D texture in new[] { _white, _fieldBack, _thumbBack })
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
            }
        }
    }
}
