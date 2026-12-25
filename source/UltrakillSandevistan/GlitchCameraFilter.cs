using UnityEngine;
using UnityEngine.Rendering;

namespace UltrakillSandevistan;

internal sealed class GlitchCameraFilter : MonoBehaviour
{
	private Camera _camera;
	private GameObject _overlay;
	private Material _material;
	private Texture2D _texture;
	private MeshRenderer _renderer;

	private Color _tint = new Color(0.2f, 0.98f, 1f, 1f);

	private const int TexSize = 256;
	private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
	private Color32[] _pixels;
	private uint _rngState = 0x9E3779B9u;

	private uint NextUInt()
	{
		uint x = _rngState;
		x ^= x << 13;
		x ^= x >> 17;
		x ^= x << 5;
		_rngState = x;
		return x;
	}

	private float NextFloat() => (NextUInt() & 0x00FFFFFFu) / 16777216f;

	private int NextRange(int minInclusive, int maxExclusive)
	{
		int span = maxExclusive - minInclusive;
		return span <= 0 ? minInclusive : minInclusive + (int)(NextUInt() % (uint)span);
	}

	private float NextRange(float min, float max) => min + NextFloat() * (max - min);

	private void Awake()
	{
		_camera = GetComponent<Camera>();
		Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
		if (_camera == null || shader == null)
		{
			Debug.LogWarning("Sandevistan glitch filter needs a camera and a supported transparent shader.");
			enabled = false;
			return;
		}

		_texture = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
		{
			name = "SandevistanGlitchTexture",
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Point,
			hideFlags = HideFlags.HideAndDontSave
		};
		_pixels = new Color32[TexSize * TexSize];

		_material = new Material(shader)
		{
			name = "SandevistanGlitchFilter",
			renderQueue = 3500,
			hideFlags = HideFlags.HideAndDontSave,
			mainTexture = _texture
		};

		_overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
		_overlay.name = "SandevistanGlitchOverlay";
		_overlay.layer = FindCameraLayer(_camera);
		_overlay.transform.SetParent(_camera.transform, false);
		_overlay.transform.localRotation = Quaternion.identity;
		Collider overlayCollider = _overlay.GetComponent<Collider>();
		if (overlayCollider != null)
		{
			Destroy(overlayCollider);
		}
		_renderer = _overlay.GetComponent<MeshRenderer>();
		_renderer.sharedMaterial = _material;
		_renderer.shadowCastingMode = ShadowCastingMode.Off;
		_renderer.receiveShadows = false;
		_overlay.SetActive(false);
	}

	public void SetTint(Color tint)
	{
		_tint = tint;
	}

	private float _breath = 1f;

	/// <summary>Noise shifts from cyan toward red as the breath runs out.</summary>
	public void SetBreath(float breath)
	{
		_breath = Mathf.Clamp01(breath);
	}

	public void Configure(bool active, float intensity)
	{
		if (_overlay == null || _material == null || _camera == null || _texture == null)
		{
			return;
		}

		bool visible = active && intensity > 0.01f;
		if (_overlay.activeSelf != visible)
		{
			_overlay.SetActive(visible);
		}
		if (!visible)
		{
			return;
		}

		float distance = _camera.nearClipPlane + Mathf.Max(0.01f, _camera.nearClipPlane * 0.02f);
		float height = 2f * distance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
		Vector3 basePos = Vector3.forward * distance;

		if (Time.timeScale > 0.0001f && Time.unscaledTime >= _nextStepTime)
		{
			_nextStepTime = Time.unscaledTime + GlitchStep;
			GenerateTexture(intensity);
			_jitter = new Vector2(NextRange(-1f, 1f), NextRange(-1f, 1f));
			_flicker = NextFloat() < intensity * 0.25f ? NextRange(0.6f, 1.2f) : 1f;
		}

		// Sacudida analógica + tracking VHS vertical.
		float shake = intensity * 0.012f * height;
		basePos += new Vector3(
			_jitter.x * shake,
			_jitter.y * shake + Mathf.Sin(Time.unscaledTime * 19f) * shake * 0.3f,
			0f);
		_overlay.transform.localPosition = basePos;
		// Slight overscan so the shake never exposes the screen edges.
		_overlay.transform.localScale = new Vector3(height * _camera.aspect * 1.06f, height * 1.06f, 1f);

		float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 7.2f);
		float alpha = Mathf.Clamp01(intensity * pulse * _flicker);
		// Mostly white so the pink and cyan blocks keep their own colors.
		Color tint = Color.Lerp(Color.white, Color.Lerp(new Color(1f, 0.15f, 0.35f, 1f), _tint, _breath), 0.25f);
		_material.SetColor(ColorPropertyId, new Color(tint.r, tint.g, tint.b, alpha));
		_material.mainTextureOffset = new Vector2(
			Mathf.Abs(_jitter.x) * 0.05f * intensity,
			Time.unscaledTime * 0.05f % 1f);
	}

	private void GenerateTexture(float intensity)
	{
		// Fondo transparente.
		System.Array.Clear(_pixels, 0, _pixels.Length);

		// Scanlines suaves.
		for (int y = 0; y < TexSize; y++)
		{
			if (y % 3 != 0)
			{
				continue;
			}
			for (int x = 0; x < TexSize; x++)
			{
				_pixels[y * TexSize + x] = new Color32(0, 0, 0, (byte)(40 * intensity));
			}
		}

		// Bloques de glitch digitales (desplazamiento horizontal + colores neón).
		int blockCount = Mathf.RoundToInt(intensity * 14f);
		for (int b = 0; b < blockCount; b++)
		{
			int bw = NextRange(40, TexSize);
			int bh = NextRange(2, 12);
			int bx = NextRange(0, TexSize - bw);
			int by = NextRange(0, TexSize - bh);
			Color32 c = NextFloat() < 0.5f
				? new Color32(255, 40, 120, 180)
				: Color32.Lerp(new Color32(255, 20, 40, 180), new Color32(40, 220, 255, 180), _breath);
			if (NextFloat() < 0.3f)
			{
				c = new Color32(255, 255, 255, 200);
			}
			for (int y = by; y < by + bh && y < TexSize; y++)
			{
				int rowOffset = NextRange(-8, 9);
				int rowStart = y * TexSize;
				for (int x = 0; x < bw; x++)
				{
					int targetX = bx + x + rowOffset;
					if ((uint)targetX < (uint)TexSize)
					{
						_pixels[rowStart + targetX] = c;
					}
				}
			}
		}

		// Aberración cromática: píxeles rojo/cian desplazados.
		int chromaCount = Mathf.RoundToInt(intensity * 600f);
		for (int i = 0; i < chromaCount; i++)
		{
			int x = NextRange(0, TexSize);
			int y = NextRange(0, TexSize);
			_pixels[y * TexSize + x] = NextFloat() < 0.5f
				? new Color32(255, 0, 80, 160)
				: Color32.Lerp(new Color32(255, 40, 160, 160), new Color32(0, 200, 255, 160), _breath);
		}

		// Banda de tracking VHS.
		int trackY = (int)(Time.unscaledTime * 40f) % TexSize;
		for (int dy = 0; dy < 6; dy++)
		{
			int y = (trackY + dy) % TexSize;
			for (int x = 0; x < TexSize; x++)
			{
				_pixels[y * TexSize + x] = new Color32(255, 255, 255, (byte)(60 * intensity));
			}
		}

		_texture.SetPixels32(_pixels);
		_texture.Apply(false);
	}

	// The texture is rebuilt at a fixed rate instead of every rendered frame:
	// cheaper, independent of FPS, and each glitch stays readable.
	private const float GlitchStep = 1f / 18f;
	private float _nextStepTime;
	private float _flicker = 1f;
	private Vector2 _jitter;

	private void OnDestroy()
	{
		if (_overlay != null)
		{
			Destroy(_overlay);
		}
		if (_material != null)
		{
			Destroy(_material);
		}
		if (_texture != null)
		{
			Destroy(_texture);
		}
	}

	private static int FindCameraLayer(Camera camera)
	{
		return TemporalCameraFilter.FindCameraLayer(camera);
	}
}
