using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>Small generated textures and icons shared by the config menu and its preview.</summary>
internal static class SandevistanUiKit
{
    private static Texture2D _knob, _glow, _stripes;
    private static Texture2D[] _runner;

    internal static Texture2D Knob => _knob != null ? _knob : _knob = Radial(32, d => Mathf.Clamp01((0.92f - d) * 14f));

    internal static Texture2D Glow => _glow != null ? _glow : _glow = Radial(32, d => Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d));

    /// <summary>One period of diagonal hazard stripes; tile it with texture coordinates.</summary>
    internal static Texture2D Stripes
    {
        get
        {
            if (_stripes != null)
            {
                return _stripes;
            }
            _stripes = Blank(16, 16, TextureWrapMode.Repeat);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    _stripes.SetPixel(x, y, (x + y) % 16 < 8 ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            }
            _stripes.Apply();
            return _stripes;
        }
    }

    /// <summary>Four poses of a running figure.</summary>
    internal static Texture2D Runner(float time)
    {
        if (_runner == null || _runner[0] == null)
        {
            _runner = new[] { Pose(1f, 0f), Pose(0.2f, 1f), Pose(-1f, 0f), Pose(-0.2f, -1f) };
        }
        return _runner[(int)(Mathf.Abs(time) * 9f) % _runner.Length];
    }

    private static Texture2D Pose(float swing, float lift)
    {
        const int width = 48;
        const int height = 96;
        Texture2D texture = Blank(width, height, TextureWrapMode.Clamp);
        // Segments as x1, y1, x2, y2, radius; y grows upward. The figure leans forward.
        float[][] bones =
        {
            new[] { 27f, 84f, 27f, 84f, 7.5f },
            new[] { 26f, 72f, 22f, 48f, 6.5f },
            new[] { 25f, 70f, 25f - 11f * swing, 58f, 3f },
            new[] { 25f - 11f * swing, 58f, 25f - 9f * swing + 7f, 50f + 6f * lift, 2.5f },
            new[] { 25f, 70f, 25f + 11f * swing, 59f, 3f },
            new[] { 25f + 11f * swing, 59f, 25f + 13f * swing + 7f, 62f, 2.5f },
            new[] { 22f, 48f, 22f + 12f * swing, 29f + 4f * lift, 4.5f },
            new[] { 22f + 12f * swing, 29f + 4f * lift, 22f + 15f * swing - 5f, 6f + 10f * Mathf.Max(0f, lift), 3.2f },
            new[] { 22f, 48f, 22f - 12f * swing, 28f - 3f * lift, 4.5f },
            new[] { 22f - 12f * swing, 28f - 3f * lift, 22f - 14f * swing - 5f, 6f + 10f * Mathf.Max(0f, -lift), 3.2f }
        };
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float alpha = 0f;
                foreach (float[] b in bones)
                {
                    float dx = b[2] - b[0];
                    float dy = b[3] - b[1];
                    float length = dx * dx + dy * dy;
                    float along = length > 0f ? Mathf.Clamp01(((x - b[0]) * dx + (y - b[1]) * dy) / length) : 0f;
                    float px = x - b[0] - dx * along;
                    float py = y - b[1] - dy * along;
                    alpha = Mathf.Max(alpha, Mathf.Clamp01(b[4] + 0.5f - Mathf.Sqrt(px * px + py * py)));
                }
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        texture.Apply();
        return texture;
    }

    /// <summary>5x5 pixel icon for a config section, one string row per line.</summary>
    internal static string[] Icon(string section)
    {
        switch (section)
        {
            case "Controls": return new[] { "..#..", ".###.", "#.#.#", ".###.", "..#.." };
            case "Time": return new[] { "#####", ".#.#.", "..#..", ".#.#.", "#####" };
            case "Energy": return new[] { "...#.", "..#..", ".###.", "..#..", ".#..." };
            case "Cyberpsychosis": return new[] { "#...#", ".#.#.", "..#..", ".#.#.", "#...#" };
            case "Enemies": return new[] { ".###.", "#.#.#", "#####", ".###.", ".#.#." };
            case "Combat": return new[] { "..#..", "..#..", "##.##", "..#..", "..#.." };
            case "Visuals": return new[] { ".....", ".###.", "#.#.#", ".###.", "....." };
            case "Trail": return new[] { "#.#.#", ".#.##", "#.###", ".#.##", "#.#.#" };
            case "Camera": return new[] { ".##..", "#####", "#.#.#", "#...#", "#####" };
            case "Audio": return new[] { "..#..", ".##.#", "###.#", ".##.#", "..#.." };
            case "Performance": return new[] { "....#", "...##", "..###", ".####", "#####" };
            default: return new[] { "#####", "#...#", "#.#.#", "#...#", "#####" };
        }
    }

    internal static void Destroy()
    {
        foreach (Texture2D texture in new[] { _knob, _glow, _stripes })
        {
            if (texture != null)
            {
                Object.Destroy(texture);
            }
        }
        if (_runner != null)
        {
            foreach (Texture2D texture in _runner)
            {
                if (texture != null)
                {
                    Object.Destroy(texture);
                }
            }
        }
        _knob = _glow = _stripes = null;
        _runner = null;
    }

    private static Texture2D Blank(int width, int height, TextureWrapMode wrap)
    {
        return new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            wrapMode = wrap,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
    }

    private static Texture2D Radial(int size, System.Func<float, float> alpha)
    {
        Texture2D texture = Blank(size, size, TextureWrapMode.Clamp);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha(Mathf.Sqrt(dx * dx + dy * dy))));
            }
        }
        texture.Apply();
        return texture;
    }
}
