using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Screen-space IMGUI layer: speed lines while Sandevistan runs, and the
/// cyberpsychosis takeover (pulsing red vignette, glitch bars, corrupted HUD).
/// </summary>
internal sealed class SandevistanCyberFx
{
	private const int LineCount = 46;
	private static readonly string[] Warnings =
	{
		"NEURAL LINK UNSTABLE",
		"IMMUNOBLOCKERS DEPLETED",
		"SYNAPTIC OVERLOAD",
		"LIMITER OFFLINE",
		"WAKE UP",
		"YOU ARE STILL YOU"
	};

	// Own generator: never disturbs the game's UnityEngine.Random sequence.
	private readonly System.Random _random = new System.Random();
	private readonly System.Random _visual = new System.Random();
	private Texture2D _vignette;
	private GUIStyle _big;
	private GUIStyle _small;
	private float _beatPhase;
	private float _nextSpasm;
	private float _spasmEnd;

	/// <summary>Heartbeat envelope (double thump), 0 to 1.</summary>
	internal float Heartbeat { get; private set; }

	/// <summary>Short random seizure envelope during cyberpsychosis, 0 to 1.</summary>
	internal float Spasm { get; private set; }

	/// <param name="progress">How far into the episode, 0 to 1.</param>
	internal void Tick(bool psycho, float progress)
	{
		float now = Time.unscaledTime;
		if (!psycho)
		{
			Heartbeat = 0f;
			Spasm = 0f;
			_nextSpasm = now + 2f;
			return;
		}

		float beatsPerSecond = Mathf.Lerp(1.1f, 2.4f, progress);
		_beatPhase = (_beatPhase + Time.unscaledDeltaTime * beatsPerSecond) % 1f;
		Heartbeat = Mathf.Max(
			SandevistanFx.Punch(_beatPhase, 0.05f, 0.25f),
			0.7f * SandevistanFx.Punch(_beatPhase - 0.22f, 0.05f, 0.25f));

		if (now >= _nextSpasm)
		{
			_spasmEnd = now + 0.45f;
			_nextSpasm = now + Mathf.Lerp(6f, 2f, progress) + (float)_random.NextDouble() * 2f;
		}
		Spasm = Mathf.Clamp01((_spasmEnd - now) / 0.45f);
	}

	internal void DrawSpeedLines(float amount, Color color)
	{
		if (amount <= 0.01f)
		{
			return;
		}
		Matrix4x4 matrix = GUI.matrix;
		Color previous = GUI.color;
		Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
		float reach = centre.magnitude;
		for (int i = 0; i < LineCount; i++)
		{
			// Deterministic per line so each one streams outward smoothly.
			float seed = Mathf.Repeat(i * 0.618034f, 1f);
			float travel = Mathf.Repeat(Time.unscaledTime * (0.7f + seed) + seed * 7f, 1f);
			float start = reach * Mathf.Lerp(0.55f, 1f, travel);
			color.a = amount * 0.35f * Mathf.Sin(travel * Mathf.PI);
			GUI.color = color;
			GUIUtility.RotateAroundPivot(i * (360f / LineCount) + seed * 6f, centre);
			GUI.DrawTexture(new Rect(centre.x + start, centre.y, reach * (0.08f + 0.18f * seed), 1f + 2f * seed), Texture2D.whiteTexture);
			GUI.matrix = matrix;
		}
		GUI.color = previous;
	}

	/// <param name="amount">User intensity, 0 to 1.</param>
	/// <param name="progress">How far into the episode, 0 to 1.</param>
	/// <param name="remaining">Seconds left.</param>
	internal void DrawPsychosis(float amount, float progress, float remaining)
	{
		if (amount <= 0.01f)
		{
			return;
		}
		EnsureResources();
		Color previous = GUI.color;
		float width = Screen.width;
		float height = Screen.height;

		GUI.color = new Color(0.9f, 0f, 0.12f, amount * Mathf.Clamp01(0.35f + 0.3f * progress + 0.35f * Heartbeat));
		GUI.DrawTexture(new Rect(0f, 0f, width, height), _vignette);

		// Glitch bars, re-seeded 14 times per second so they hold long enough to read.
		System.Random random = new System.Random((int)(Time.unscaledTime * 14f));
		int bars = Mathf.RoundToInt(amount * (3f + 8f * progress + 14f * Spasm));
		for (int i = 0; i < bars; i++)
		{
			float barWidth = width * (0.04f + 0.3f * (float)random.NextDouble());
			float x = (float)random.NextDouble() * (width - barWidth);
			float y = (float)random.NextDouble() * height;
			float barHeight = 1f + 9f * (float)random.NextDouble();
			Color color = i % 3 == 0 ? new Color(1f, 0.05f, 0.3f) : i % 3 == 1 ? new Color(0f, 0.95f, 1f) : new Color(1f, 0.93f, 0.1f);
			color.a = amount * 0.55f;
			GUI.color = color;
			GUI.DrawTexture(new Rect(x, y, barWidth, barHeight), Texture2D.whiteTexture);
		}

		// Corrupted memory columns down both sides.
		int tick = (int)(Time.unscaledTime * 8f);
		for (int row = 0; row < 14; row++)
		{
			System.Random data = new System.Random(tick + row * 977);
			string left = "0x" + data.Next(0x1000, 0xFFFF).ToString("X4") + " " + data.Next(0x10, 0xFF).ToString("X2");
			Color color = new Color(1f, 0.2f, 0.35f, amount * (0.25f + 0.5f * (float)data.NextDouble()));
			Label(new Rect(14f, height * 0.25f + row * 15f, 120f, 15f), left, _small, color);
			Label(new Rect(width - 90f, height * 0.25f + row * 15f, 80f, 15f), data.Next(0x100000, 0xFFFFFF).ToString("X6"), _small, color);
		}

		// Title with RGB split that shakes harder with each heartbeat.
		float split = 2f + 7f * Heartbeat + 16f * Spasm;
		float shake = (2f * progress + 9f * Spasm) * amount;
		float dx = ((float)_visual.NextDouble() - 0.5f) * shake;
		float dy = ((float)_visual.NextDouble() - 0.5f) * shake;
		Rect title = new Rect(dx, height * 0.08f + dy, width, 46f);
		Label(new Rect(title.x - split, title.y, title.width, title.height), Corrupt("CYBERPSYCHOSIS", Spasm * 0.5f), _big, new Color(1f, 0f, 0.3f, amount * 0.75f));
		Label(new Rect(title.x + split, title.y, title.width, title.height), Corrupt("CYBERPSYCHOSIS", Spasm * 0.5f), _big, new Color(0f, 0.9f, 1f, amount * 0.75f));
		Label(title, Corrupt("CYBERPSYCHOSIS", Spasm * 0.5f), _big, new Color(1f, 0.93f, 0.15f, amount));

		int seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
		Label(new Rect(0f, title.y + 44f, width, 20f), "FLATLINE IN " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"), _small, new Color(1f, 1f, 1f, amount * 0.9f));

		// Intrusive messages that pop up in random places during a spasm.
		if (Spasm > 0f)
		{
			System.Random message = new System.Random((int)(_spasmEnd * 100f));
			for (int i = 0; i < 3; i++)
			{
				Rect rect = new Rect((float)message.NextDouble() * width * 0.65f, height * (0.25f + 0.55f * (float)message.NextDouble()), width * 0.35f, 40f);
				string text = Corrupt(Warnings[message.Next(Warnings.Length)], 0.12f);
				Label(new Rect(rect.x + split * 0.5f, rect.y, rect.width, rect.height), text, _big, new Color(0f, 0.9f, 1f, amount * Spasm * 0.6f));
				Label(rect, text, _big, new Color(1f, 0.1f, 0.3f, amount * Spasm));
			}
		}
		GUI.color = previous;
	}

	private const string Glyphs = "#$%&@?!<>/\\|=+*0123456789";

	/// <summary>Swaps some characters for noise; re-rolled 12 times per second.</summary>
	internal static string Corrupt(string text, float amount)
	{
		if (amount <= 0.01f)
		{
			return text;
		}
		System.Random random = new System.Random((int)(Time.unscaledTime * 12f) + text.Length * 31);
		char[] characters = text.ToCharArray();
		for (int i = 0; i < characters.Length; i++)
		{
			if (characters[i] != ' ' && random.NextDouble() < amount)
			{
				characters[i] = Glyphs[random.Next(Glyphs.Length)];
			}
		}
		return new string(characters);
	}

	/// <summary>Pulsing red edges when less than 20% of the breath is left.</summary>
	internal void DrawLowBreath(float amount, float breath)
	{
		if (amount <= 0.01f || breath >= 0.2f)
		{
			return;
		}
		EnsureResources();
		float urgency = 1f - Mathf.Clamp01(breath / 0.2f);
		float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(6f, 12f, urgency));
		Color previous = GUI.color;
		GUI.color = new Color(1f, 0f, 0.1f, amount * Mathf.Clamp01(0.3f + 0.3f * urgency + 0.35f * pulse));
		GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignette);
		GUI.color = previous;
	}

	/// <summary>Two soft blinks right after switching on or off.</summary>
	internal void DrawFlicker(float amount, float age, Color color)
	{
		const float duration = 0.28f;
		if (amount <= 0.01f || age >= duration || (int)(age / 0.07f) % 2 != 0)
		{
			return;
		}
		Color previous = GUI.color;
		color.a = 0.12f * amount * (1f - age / duration);
		GUI.color = color;
		GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
		GUI.color = previous;
	}

	internal void Destroy()
	{
		if (_vignette != null)
		{
			Object.Destroy(_vignette);
			_vignette = null;
		}
	}

	private static void Label(Rect rect, string text, GUIStyle style, Color color)
	{
		GUI.color = color;
		GUI.Label(rect, text, style);
	}

	private void EnsureResources()
	{
		if (_big == null)
		{
			_big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
			_big.normal.textColor = Color.white;
			_small = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
			_small.normal.textColor = Color.white;
		}
		if (_vignette != null)
		{
			return;
		}
		const int size = 128;
		_vignette = new Texture2D(size, size, TextureFormat.RGBA32, false)
		{
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			hideFlags = HideFlags.HideAndDontSave
		};
		Color[] pixels = new Color[size * size];
		for (int y = 0; y < size; y++)
		{
			float v = (y + 0.5f) / size * 2f - 1f;
			for (int x = 0; x < size; x++)
			{
				float h = (x + 0.5f) / size * 2f - 1f;
				float alpha = SandevistanFx.Smooth((Mathf.Sqrt(h * h + v * v) - 0.55f) / 0.75f);
				pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
			}
		}
		_vignette.SetPixels(pixels);
		_vignette.Apply(false, true);
	}
}
