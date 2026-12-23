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
	private Color32[] _pixels;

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
		_overlay.GetComponent<Collider>().enabled = false;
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

		// Sacudida analógica + tracking VHS vertical.
		float shake = intensity * 0.05f;
		basePos += new Vector3(
			Random.Range(-shake, shake),
			Random.Range(-shake, shake) + Mathf.Sin(Time.unscaledTime * 19f) * intensity * 0.015f,
			0f);
		_overlay.transform.localPosition = basePos;
		_overlay.transform.localScale = new Vector3(height * _camera.aspect, height, 1f);

		// Generar textura de glitch estilo Edgerunners: scanlines, bloques digitales, aberración cromática.
		GenerateTexture(intensity);

		float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 7.2f + intensity * 24f);
		float flicker = 1f;
		if (Random.value < intensity * 0.35f)
		{
			flicker = Random.value < 0.5f ? 0.15f : 1.4f;
		}
		if (Random.value < intensity * 0.08f)
		{
			flicker = 0f; // dropout frame
		}

		float alpha = Mathf.Clamp01(intensity * pulse * flicker);
		_material.SetColor("_Color", new Color(_tint.r, _tint.g, _tint.b, alpha));
		_material.mainTextureOffset = new Vector2(
			Random.Range(0f, 0.05f) * intensity,
			Time.unscaledTime * 0.05f % 1f);
	}

	private void GenerateTexture(float intensity)
	{
		// Fondo transparente.
		for (int i = 0; i < _pixels.Length; i++)
		{
			_pixels[i] = new Color32(0, 0, 0, 0);
		}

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
			int bw = Random.Range(40, TexSize);
			int bh = Random.Range(2, 12);
			int bx = Random.Range(0, TexSize - bw);
			int by = Random.Range(0, TexSize - bh);
			Color32 c = Random.value < 0.5f
				? new Color32(255, 40, 120, 180)
				: new Color32(40, 220, 255, 180);
			if (Random.value < 0.3f)
			{
				c = new Color32(255, 255, 255, 200);
			}
			for (int y = by; y < by + bh && y < TexSize; y++)
			{
				int rowOffset = Random.Range(-8, 9);
				for (int x = 0; x < bw && x + rowOffset < TexSize; x++)
				{
					int idx = y * TexSize + Mathf.Clamp(x + rowOffset, 0, TexSize - 1);
					_pixels[idx] = c;
				}
			}
		}

		// Aberración cromática: píxeles rojo/cian desplazados.
		int chromaCount = Mathf.RoundToInt(intensity * 600f);
		for (int i = 0; i < chromaCount; i++)
		{
			int x = Random.Range(0, TexSize);
			int y = Random.Range(0, TexSize);
			_pixels[y * TexSize + x] = Random.value < 0.5f
				? new Color32(255, 0, 80, 160)
				: new Color32(0, 200, 255, 160);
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
		int layer = camera.gameObject.layer;
		if ((camera.cullingMask & (1 << layer)) != 0)
		{
			return layer;
		}
		return 0;
	}
}
