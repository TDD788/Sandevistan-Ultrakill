using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Animated schematic of the settings in the selected section. It reads the live
/// config values, so every slider change is visible at once. It runs on unscaled
/// time because the game is frozen while the menu is open.
/// </summary>
internal sealed class SandevistanConfigPreview
{
	private static readonly Color Ground = new Color(0.02f, 0.025f, 0.045f, 1f);
	private static readonly Color Grid = new Color(0.1f, 0.9f, 1f, 0.09f);
	private static readonly Color Yellow = new Color(0.99f, 0.93f, 0.2f, 1f);
	private static readonly Color Cyan = new Color(0.1f, 0.9f, 1f, 1f);
	private static readonly Color Red = new Color(1f, 0.15f, 0.35f, 1f);
	private static readonly Color Dim = new Color(0.62f, 0.68f, 0.78f, 1f);
	private static readonly Color Enemy = new Color(0.45f, 0.5f, 0.6f, 1f);

	private GUIStyle _caption;
	private Texture2D _white;

	internal SandevistanConfigPreview()
	{
	}

	private Color Hex(string section, string key, Color fallback)
	{
		return ColorUtility.TryParseHtmlString(SandevistanConfig.Get(section, key, ""), out Color color) ? color : fallback;
	}

	internal void Draw(Rect area, string section, GUIStyle caption, Texture2D white)
	{
		_caption = caption;
		_white = white;
		GUI.BeginGroup(area);
		float w = area.width;
		float h = area.height;
		Fill(0f, 0f, w, h, Ground);
		for (float x = 0f; x < w; x += 26f)
		{
			Fill(x, 0f, 1f, h, Grid);
		}
		for (float y = 0f; y < h; y += 26f)
		{
			Fill(0f, y, w, 1f, Grid);
		}
		float t = Time.unscaledTime;
		Label(12f, 8f, "LIVE PREVIEW // " + section.ToUpperInvariant(), Yellow);

		switch (section)
		{
			case "Trail": Trail(w, h, t); break;
			case "Time": TimeRatios(w, h, t); break;
			case "Energy": Energy(w, h, t); break;
			case "Cyberpsychosis": Psychosis(w, h, t); break;
			case "Visuals": Visuals(w, h, t); break;
			case "Enemies": Enemies(w, h, t); break;
			case "Combat": Coin(w, h, t); break;
			case "Camera": Camera(w, h, t); break;
			case "Audio": Audio(w, h, t); break;
			case "Controls": Controls(w, h, t); break;
			default:
				Label(12f, h * 0.45f, "No visual preview for this section.", Dim);
				break;
		}

		// Corner brackets and a slow scan bar.
		Fill(0f, (t * 45f) % h, w, 2f, new Color(0.1f, 0.9f, 1f, 0.12f));
		Bracket(0f, 0f, 1f, 1f);
		Bracket(w, 0f, -1f, 1f);
		Bracket(0f, h, 1f, -1f);
		Bracket(w, h, -1f, -1f);
		GUI.EndGroup();
	}

	private void Trail(float w, float h, float t)
	{
		if (!SandevistanConfig.Get("Trail", "Enabled", true) || !SandevistanConfig.Get("Visuals", "Enabled", true))
		{
			Person(w * 0.5f, h * 0.68f, 1f, Color.white, t);
			Label(12f, h - 26f, "Trail is OFF", Red);
			return;
		}
		const float speed = 7f; // metres per second in this mock-up
		const float pixels = 38f; // pixels per metre
		float lifetime = SandevistanConfig.Get("Trail", "AfterimageLifetime", 0.5f);
		float spacing = SandevistanConfig.Get("Trail", "AfterimageSpacing", 0.2f);
		float step = Mathf.Max(0.005f, Mathf.Max(SandevistanConfig.Get("Trail", "SampleInterval", 0.03f), spacing * 0.6f / speed));
		int alive = Mathf.Min(SandevistanConfig.Get("Trail", "AfterimageCount", 40), (int)(lifetime / step));
		float opacity = SandevistanConfig.Get("Trail", "AfterimageOpacity", 0.9f);
		float intensity = SandevistanConfig.Get("Trail", "Intensity", 1.6f);
		float exponent = SandevistanConfig.Get("Trail", "FadeExponent", 2f);
		float scale = SandevistanConfig.Get("Trail", "AfterimageScale", 1f);
		float shiftX = (SandevistanConfig.Get("Trail", "AfterimageOffsetX", 0f) + SandevistanConfig.Get("Trail", "AfterimageOffsetZ", 0f)) * pixels;
		float shiftY = -SandevistanConfig.Get("Trail", "AfterimageOffsetY", 0f) * pixels;
		Color[] palette =
		{
			Hex("Trail", "Color1", Color.white), Hex("Trail", "Color2", Color.white),
			Hex("Trail", "Color3", Color.white), Hex("Trail", "Color4", Color.white),
			Hex("Trail", "Color5", Color.white), Hex("Trail", "Color6", Color.white)
		};

		float floor = h * 0.68f;
		float runner = (t * speed * pixels * 0.45f) % (w + 120f) - 20f;
		float phase = t % step;
		for (int i = alive - 1; i >= 0; i--)
		{
			float seconds = i * step + phase;
			float age = Mathf.Clamp01(seconds / lifetime);
			float segment = age * 5f;
			int index = Mathf.Min(4, (int)segment);
			Color color = Color.Lerp(palette[index], palette[index + 1], segment - index);
			float alpha = opacity * Mathf.Pow(1f - age, exponent);
			color = new Color(Mathf.Clamp01(color.r * intensity), Mathf.Clamp01(color.g * intensity), Mathf.Clamp01(color.b * intensity), alpha);
			Person(runner - seconds * speed * pixels + shiftX, floor + shiftY, scale, color, t - seconds);
		}
		Person(runner, floor, 1f, Color.white, t);
		Fill(0f, floor + 2f, w, 2f, Cyan);
		Label(12f, h - 44f, alive + " echoes visible", Cyan);
		Label(12f, h - 26f, "Side view. Rotation offsets are not shown.", Dim);
	}

	private void TimeRatios(float w, float h, float t)
	{
		float world = SandevistanConfig.Get("Time", "EnemyWorldRatio", 0.01f);
		float player = SandevistanConfig.Get("Time", "PlayerSpeedRatio", 0.95f);
		Lane(w, h * 0.34f, "YOU  x" + player.ToString("0.00"), player, Cyan, t);
		Lane(w, h * 0.68f, "WORLD  x" + world.ToString("0.00"), world, Red, t);
		Label(12f, h - 26f, "How fast each side moves while active.", Dim);
	}

	private void Lane(float w, float y, string name, float ratio, Color color, float t)
	{
		float x = 20f + (t * 150f * ratio) % (w - 40f);
		Fill(12f, y + 2f, w - 24f, 1f, color);
		Person(x, y, 0.7f, color, t * ratio);
		Label(12f, y + 8f, name, color);
	}

	private void Energy(float w, float h, float t)
	{
		float capacity = SandevistanConfig.Get("Energy", "CapacitySeconds", 6f);
		float recharge = SandevistanConfig.Get("Energy", "RechargeSeconds", 8f);
		float time = t % (capacity + recharge);
		bool draining = time < capacity;
		float level = draining ? 1f - time / capacity : (time - capacity) / recharge;
		Color color = draining ? (level < 0.2f ? Red : Yellow) : Cyan;
		int blocks = 20;
		float size = (w - 40f) / blocks;
		for (int i = 0; i < blocks; i++)
		{
			Fill(20f + i * size, h * 0.42f, size - 3f, 42f, i < level * blocks ? color : new Color(1f, 1f, 1f, 0.07f));
		}
		Label(20f, h * 0.42f - 24f, draining ? "ACTIVE - draining" : "RECHARGING", color);
		Label(20f, h * 0.42f + 52f, "Full " + capacity.ToString("0.#") + " s  /  recharge " + recharge.ToString("0.#") + " s (real speed)", Dim);
	}

	private void Psychosis(float w, float h, float t)
	{
		Rect screen = Screen16x9(w, h);
		if (!SandevistanConfig.Get("Cyberpsychosis", "Enabled", true))
		{
			Label(screen.x + 10f, screen.y + 10f, "Cyberpsychosis is OFF", Dim);
			return;
		}
		float amount = SandevistanConfig.Get("Visuals", "CyberFxIntensity", 1f);
		float beat = 0.5f + 0.5f * Mathf.Sin(t * 5f);
		for (int i = 0; i < 6; i++)
		{
			Frame(screen, i * 5f, 5f, new Color(1f, 0f, 0.15f, amount * (0.45f - i * 0.07f) * (0.6f + 0.4f * beat)));
		}
		System.Random random = new System.Random((int)(t * 8f));
		for (int i = 0; i < (int)(amount * 8f); i++)
		{
			Color color = i % 2 == 0 ? Red : Cyan;
			color.a = 0.6f;
			Fill(screen.x + (float)random.NextDouble() * (screen.width - 60f), screen.y + (float)random.NextDouble() * (screen.height - 6f), 12f + 48f * (float)random.NextDouble(), 2f + 4f * (float)random.NextDouble(), color);
		}
		Label(screen.x + screen.width * 0.5f - 55f, screen.y + 16f, "CYBERPSYCHOSIS", Yellow);
		float y = screen.yMax + 12f;
		Label(12f, y, "Chance per activation: " + (SandevistanConfig.Get("Cyberpsychosis", "Chance", 0.05f) * 100f).ToString("0") + "%", Color.white);
		Label(12f, y + 18f, "Lasts " + SandevistanConfig.Get("Cyberpsychosis", "DurationSeconds", 262f).ToString("0") + " s (fallback) at speed x" + SandevistanConfig.Get("Cyberpsychosis", "CyberpsychosisPlayerSpeed", 1.15f).ToString("0.00"), Color.white);
		bool kill = SandevistanConfig.Get("Cyberpsychosis", "KillOnEmpty", true);
		Label(12f, y + 36f, kill ? "Ending: INSTANT DEATH" : "Ending: locked out " + SandevistanConfig.Get("Cyberpsychosis", "LockoutSeconds", 20f).ToString("0") + " s", kill ? Red : Cyan);
	}

	private void Visuals(float w, float h, float t)
	{
		Rect screen = Screen16x9(w, h);
		bool enabled = SandevistanConfig.Get("Visuals", "Enabled", true);
		Color world = SandevistanConfig.Get("Visuals", "WorldEffects", true) && enabled ? Hex("Visuals", "WorldAmbientColor", Ground) : Ground;
		Fill(screen.x, screen.y, screen.width, screen.height, world);
		float floor = screen.y + screen.height * 0.8f;
		Fill(screen.x, floor, screen.width, 2f, Enemy);
		Person(screen.x + screen.width * 0.3f, floor, 0.8f, Enemy, 0f);
		Person(screen.x + screen.width * 0.7f, floor, 0.65f, Enemy, 0f);
		if (!enabled)
		{
			Label(screen.x + 8f, screen.y + 8f, "Visual effects are OFF", Red);
			return;
		}
		if (SandevistanConfig.Get("Visuals", "TemporalFilterEnabled", true))
		{
			Color filter = Hex("Visuals", "TemporalFilterColor", Cyan);
			filter.a = SandevistanConfig.Get("Visuals", "TemporalFilterStrength", 0.32f) * 0.6f;
			Fill(screen.x, screen.y, screen.width, screen.height, filter);
		}
		// Activation flash, replayed every 2.5 seconds.
		float age = (t % 2.5f) / 0.45f;
		if (age < 1f)
		{
			Color flash = Hex("Visuals", "ActivationFlashColor", Cyan);
			flash.a = (1f - age) * SandevistanConfig.Get("Visuals", "ActivationFlashIntensity", 0.55f);
			float inset = (1f - SandevistanFx.EaseOutCubic(age)) * screen.height * 0.35f;
			Frame(screen, inset, 7f, flash);
		}
		System.Random random = new System.Random((int)(t * 9f));
		float glitch = SandevistanConfig.Get("Visuals", "GlitchEffects", true) ? SandevistanConfig.Get("Visuals", "GlitchStrength", 0.6f) : 0f;
		for (int i = 0; i < (int)(glitch * 14f); i++)
		{
			Color color = i % 2 == 0 ? Red : Cyan;
			color.a = 0.5f;
			Fill(screen.x + (float)random.NextDouble() * (screen.width - 30f), screen.y + (float)random.NextDouble() * (screen.height - 4f), 6f + 24f * (float)random.NextDouble(), 3f, color);
		}
		bool distortion = SandevistanConfig.Get("Visuals", "ScreenDistortion", true);
		Label(12f, screen.yMax + 10f, "Glitch " + glitch.ToString("0.00") + "   CyberFx " + SandevistanConfig.Get("Visuals", "CyberFxIntensity", 1f).ToString("0.00"), Color.white);
		Label(12f, screen.yMax + 28f, distortion ? "Screen distortion ON (in game only)" : "Screen distortion OFF", Dim);
	}

	private void Enemies(float w, float h, float t)
	{
		bool enabled = SandevistanConfig.Get("Enemies", "EnemySandevistanEnabled", true);
		float chance = enabled ? SandevistanConfig.Get("Enemies", "SandevistanChance", 0.1f) : 0f;
		int boosted = Mathf.RoundToInt(chance * 20f);
		for (int i = 0; i < 20; i++)
		{
			// 7 is coprime with 20, so the highlighted ones are spread out.
			bool fast = (i * 7) % 20 < boosted;
			float x = 40f + (i % 5) * ((w - 80f) / 4f);
			float y = 100f + (i / 5) * 70f;
			Person(x, y, 0.6f, fast ? Red : Enemy, fast ? t * 2f : 0f);
		}
		Label(12f, h - 26f, "About " + boosted + " of every 20 enemies get a Sandevistan.", Color.white);
	}

	private void Coin(float w, float h, float t)
	{
		float delay = SandevistanConfig.Get("Combat", "CoinRedirectDelaySeconds", 0.5f);
		float travel = 0.2f;
		float time = t % (travel * 2f + delay + 0.6f);
		Vector2 from = new Vector2(34f, h * 0.65f);
		Vector2 coin = new Vector2(w * 0.55f, h * 0.3f);
		Vector2 target = new Vector2(w - 40f, h * 0.65f);
		Person(from.x, from.y, 0.8f, Color.white, 0f);
		Person(target.x, target.y, 0.8f, Red, 0f);
		Fill(coin.x - 7f, coin.y - 7f, 14f, 14f, Yellow);
		if (time < travel)
		{
			Dot(Vector2.Lerp(from, coin, time / travel), Cyan);
		}
		else if (time >= travel + delay && time < travel * 2f + delay)
		{
			Dot(Vector2.Lerp(coin, target, (time - travel - delay) / travel), Yellow);
		}
		Label(12f, h - 26f, "Coin waits " + delay.ToString("0.00") + " s before redirecting.", Color.white);
	}

	private void Camera(float w, float h, float t)
	{
		Rect screen = Screen16x9(w, h);
		float fov = SandevistanConfig.Get("Camera", "SandevistanFov", 2f);
		// Same punch curve as the game, replayed every 1.6 seconds.
		float kick = fov * 2f * SandevistanFx.Punch(t % 1.6f, 0.07f, 0.5f);
		float zoom = 1f - kick * 0.025f;
		float cx = screen.x + screen.width * 0.5f;
		float cy = screen.y + screen.height * 0.5f;
		Frame(new Rect(cx - 70f * zoom, cy - 40f * zoom, 140f * zoom, 80f * zoom), 0f, 2f, Cyan);
		Person(cx, cy + 34f * zoom, zoom, Enemy, 0f);
		Label(12f, screen.yMax + 10f, "FOV kick +" + (fov * 2f).ToString("0.#") + " degrees on activation", Color.white);
		Label(12f, screen.yMax + 28f, "Echoes hidden within " + SandevistanConfig.Get("Camera", "AfterimageCameraClearance", 0.45f).ToString("0.00") + " m of the camera", Dim);
	}

	private void Audio(float w, float h, float t)
	{
		float volume = SandevistanConfig.Get("Audio", "Volume", 0.8f);
		for (int i = 0; i < 24; i++)
		{
			float wave = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 4f + i * 0.9f) * Mathf.Sin(t * 1.7f + i * 0.35f));
			float height = 3f + 120f * volume * wave;
			Fill(22f + i * ((w - 44f) / 24f), h * 0.55f - height * 0.5f, 7f, height, Color.Lerp(Cyan, Red, i / 23f));
		}
		Label(12f, h - 26f, "Effect volume " + (volume * 100f).ToString("0") + "% (no sound in preview)", Color.white);
	}

	private void Controls(float w, float h, float t)
	{
		Keycap(w * 0.5f, h * 0.32f, SandevistanConfig.Get("Controls", "ToggleKey", KeyCode.LeftShift).ToString(), "Activate Sandevistan", Cyan);
		Keycap(w * 0.5f, h * 0.62f, SandevistanConfig.Get("Controls", "ConfigMenuKey", KeyCode.Y).ToString(), "Open this menu", Yellow);
	}

	private void Keycap(float x, float y, string key, string action, Color color)
	{
		Frame(new Rect(x - 80f, y - 30f, 160f, 54f), 0f, 3f, color);
		Label(x - key.Length * 4.5f, y - 13f, key, Color.white);
		Label(x - action.Length * 3.2f, y + 34f, action, color);
	}

	private Rect Screen16x9(float w, float h)
	{
		Rect screen = new Rect(12f, 36f, w - 24f, (w - 24f) * 9f / 16f);
		Frame(screen, -1f, 1f, Cyan);
		return screen;
	}

	// A running figure built from rectangles; x is its centre, y the floor.
	private void Person(float x, float y, float scale, Color color, float time)
	{
		float stride = Mathf.Sin(time * 12f) * 7f * scale;
		Fill(x - 6f * scale, y - 58f * scale, 12f * scale, 12f * scale, color);
		Fill(x - 8f * scale, y - 45f * scale, 16f * scale, 23f * scale, color);
		Fill(x - 14f * scale - stride * 0.5f, y - 42f * scale, 5f * scale, 18f * scale, color);
		Fill(x + 9f * scale + stride * 0.5f, y - 42f * scale, 5f * scale, 18f * scale, color);
		Fill(x - 7f * scale + stride, y - 22f * scale, 6f * scale, 22f * scale, color);
		Fill(x + 1f * scale - stride, y - 22f * scale, 6f * scale, 22f * scale, color);
	}

	private void Dot(Vector2 position, Color color)
	{
		Fill(position.x - 5f, position.y - 3f, 10f, 6f, color);
	}

	private void Frame(Rect r, float inset, float thickness, Color color)
	{
		float x = r.x + inset;
		float y = r.y + inset;
		float width = r.width - inset * 2f;
		float height = r.height - inset * 2f;
		Fill(x, y, width, thickness, color);
		Fill(x, y + height - thickness, width, thickness, color);
		Fill(x, y + thickness, thickness, height - thickness * 2f, color);
		Fill(x + width - thickness, y + thickness, thickness, height - thickness * 2f, color);
	}

	private void Bracket(float x, float y, float dx, float dy)
	{
		Fill(dx > 0f ? x : x - 22f, dy > 0f ? y : y - 3f, 22f, 3f, Yellow);
		Fill(dx > 0f ? x : x - 3f, dy > 0f ? y : y - 22f, 3f, 22f, Yellow);
	}

	private void Fill(float x, float y, float width, float height, Color color)
	{
		Color previous = GUI.color;
		GUI.color = new Color(color.r, color.g, color.b, color.a * previous.a);
		GUI.DrawTexture(new Rect(x, y, width, height), _white);
		GUI.color = previous;
	}

	private void Label(float x, float y, string text, Color color)
	{
		Color previous = GUI.color;
		GUI.color = new Color(color.r, color.g, color.b, color.a * previous.a);
		GUI.Label(new Rect(x, y, 380f, 20f), text, _caption);
		GUI.color = previous;
	}
}
