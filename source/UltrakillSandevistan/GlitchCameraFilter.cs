using UnityEngine;
using UnityEngine.Rendering;

namespace UltrakillSandevistan;

internal sealed class GlitchCameraFilter : MonoBehaviour
{
	private Camera _camera;
	private GameObject _overlay;
	private Material _material;
	private Texture2D _noise;
	private MeshRenderer _renderer;

	private Color _tint = new Color(0.2f, 0.98f, 1f, 1f);

	private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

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

		_noise = CreateNoiseTexture();
		_material = new Material(shader)
		{
			name = "SandevistanGlitchFilter",
			renderQueue = 3500,
			hideFlags = HideFlags.HideAndDontSave,
			mainTexture = _noise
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
		if (_overlay == null || _material == null || _camera == null)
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

		// Ancla el overlay justo delante del cámara, rellenando el frustum.
		float distance = _camera.nearClipPlane + Mathf.Max(0.01f, _camera.nearClipPlane * 0.02f);
		float height = 2f * distance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
		_overlay.transform.localPosition = Vector3.forward * distance;
		_overlay.transform.localScale = new Vector3(height * _camera.aspect, height, 1f);

		// Glitch analógico: sacudida, parpadeo de dropout y frames de flash.
		float shake = intensity * 0.06f;
		_overlay.transform.localPosition += new Vector3(
			Random.Range(-shake, shake),
			Random.Range(-shake, shake),
			0f);

		float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 5.6f + intensity * 36f);
		float flicker = Random.value < intensity * 0.45f ? 0.05f : 1f;
		if (Random.value < intensity * 0.12f)
		{
			flicker = 1.35f; // frame de interferencia fuerte
		}

		float alpha = Mathf.Clamp01(intensity * pulse * flicker);
		_material.SetColor("_Color", new Color(_tint.r, _tint.g, _tint.b, alpha));
		_material.mainTextureOffset = new Vector2(Random.value, Random.value * 0.5f);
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
		if (_noise != null)
		{
			Destroy(_noise);
		}
	}

	private static int FindCameraLayer(Camera camera)
	{
		int layer = camera.gameObject.layer;
		if ((camera.cullingMask & (1 << layer)) != 0)
		{
			return layer;
		}

		for (int candidate = 0; candidate < 32; candidate++)
		{
			if ((camera.cullingMask & (1 << candidate)) != 0)
			{
				return candidate;
			}
		}
		return 0;
	}

	private static Texture2D CreateNoiseTexture()
	{
		const int size = 64;
		Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
		{
			name = "SandevistanGlitchNoise",
			filterMode = FilterMode.Point,
			wrapMode = TextureWrapMode.Repeat,
			hideFlags = HideFlags.HideAndDontSave
		};

		Color[] pixels = new Color[size * size];
		for (int y = 0; y < size; y++)
		{
			// Bandes de escaneo para textura de VHS analógico.
			float scanline = (y % 4 < 2) ? 0.18f : 0f;
			for (int x = 0; x < size; x++)
			{
				float noise = Random.value;
				float opacity = Mathf.Clamp01(0.3f + noise * 0.65f + scanline);
				pixels[y * size + x] = new Color(opacity, opacity, opacity, opacity);
			}
		}
		texture.SetPixels(pixels);
		texture.Apply(false, true);
		return texture;
	}
}
