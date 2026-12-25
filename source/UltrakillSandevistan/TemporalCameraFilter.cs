using UnityEngine;
using UnityEngine.Rendering;

namespace UltrakillSandevistan;

internal sealed class TemporalCameraFilter : MonoBehaviour
{
	private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
	private Camera _camera;
	private GameObject _overlay;
	private Material _material;
	private Texture2D _mask;
	private MeshRenderer _renderer;
	private Color _tint = new Color(0.08f, 0.68f, 1f, 1f);

	private void Awake()
	{
		_camera = GetComponent<Camera>();
		Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
		if (_camera == null || shader == null)
		{
			Debug.LogWarning("Sandevistan world filter needs a camera and a supported transparent shader.");
			enabled = false;
			return;
		}

		_mask = CreateMask();
		_material = new Material(shader)
		{
			name = "SandevistanWorldFilter",
			renderQueue = 3500,
			hideFlags = HideFlags.HideAndDontSave,
			mainTexture = _mask
		};
		_overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
		_overlay.name = "SandevistanWorldFilterOverlay";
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

	private float _level;
	private float _strength;

	/// <summary>Removes the overlay at once (shutdown and scene changes).</summary>
	public void Hide()
	{
		_level = 0f;
		if (_overlay != null)
		{
			_overlay.SetActive(false);
		}
	}

	public void Configure(bool active, float strength, float activationAge)
	{
		if (_overlay == null || _material == null || _camera == null)
		{
			return;
		}

		bool wanted = active && strength > 0f;
		if (wanted)
		{
			_strength = strength;
		}
		_level = Mathf.MoveTowards(_level, wanted ? 1f : 0f, Time.unscaledDeltaTime / (wanted ? 0.12f : 0.3f));
		bool visible = _level > 0.001f;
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
		_overlay.transform.localPosition = Vector3.forward * distance;
		_overlay.transform.localScale = new Vector3(height * _camera.aspect, height, 1f);

		float pulse = 0.92f + 0.08f * Mathf.Sin(Time.unscaledTime * 2.4f);
		float ignition = wanted ? 1f + 0.35f * Mathf.Exp(-Mathf.Max(0f, activationAge) * 5f) : 1f;
		float alpha = Mathf.Clamp01(_strength * pulse * ignition * SandevistanFx.Smooth(_level));
		_material.SetColor(ColorPropertyId, new Color(_tint.r, _tint.g, _tint.b, alpha));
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
		if (_mask != null)
		{
			Destroy(_mask);
		}
	}

	internal static int FindCameraLayer(Camera camera)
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

	private static Texture2D CreateMask()
	{
		const int size = 128;
		Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
		{
			name = "SandevistanTemporalMask",
			filterMode = FilterMode.Bilinear,
			wrapMode = TextureWrapMode.Clamp,
			hideFlags = HideFlags.HideAndDontSave
		};

		Color[] pixels = new Color[size * size];
		for (int y = 0; y < size; y++)
		{
			float vertical = ((y + 0.5f) / size) * 2f - 1f;
			for (int x = 0; x < size; x++)
			{
				float horizontal = ((x + 0.5f) / size) * 2f - 1f;
				float radius = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
				float edge = Mathf.SmoothStep(0.2f, 1.35f, radius);
				float scanline = y % 6 == 0 ? 0.08f : 0f;
				float opacity = Mathf.Clamp01(0.24f + edge * 0.58f + scanline);
				pixels[y * size + x] = new Color(1f, 1f, 1f, opacity);
			}
		}
		texture.SetPixels(pixels);
		texture.Apply(false, true);
		return texture;
	}
}
