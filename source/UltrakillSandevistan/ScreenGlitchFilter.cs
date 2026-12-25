using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Distorts the rendered camera image: RGB split, horizontal slice tearing and
/// displaced blocks. The clean frame is always copied first, so a missing or
/// unsupported shader only disables the effect.
/// </summary>
internal sealed class ScreenGlitchFilter : MonoBehaviour
{
	private const float Step = 1f / 20f;
	private const int MaxSlices = 14;

	private readonly System.Random _random = new System.Random();
	private readonly float[] _sliceY = new float[MaxSlices];
	private readonly float[] _sliceHeight = new float[MaxSlices];
	private readonly float[] _sliceShift = new float[MaxSlices];
	private Material _material;
	private float _split;
	private float _tear;
	private float _nextStep;
	private int _slices;

	private void Awake()
	{
		Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
		if (shader != null)
		{
			_material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
		}
		else
		{
			Debug.LogWarning("Sandevistan screen glitch filter could not find a supported transparent shader.");
			enabled = false;
		}
	}

	/// <param name="split">RGB separation, 0 to 1.</param>
	/// <param name="tear">Slice tearing, 0 to 1.</param>
	internal void SetLevels(float split, float tear)
	{
		_split = Mathf.Clamp01(split);
		_tear = Mathf.Clamp01(tear);
	}

	private float Range(float min, float max)
	{
		return min + (float)_random.NextDouble() * (max - min);
	}

	private void Reroll()
	{
		_slices = Mathf.RoundToInt(_tear * MaxSlices);
		for (int i = 0; i < _slices; i++)
		{
			_sliceHeight[i] = Range(0.008f, 0.02f + 0.07f * _tear);
			_sliceY[i] = Range(0f, 1f - _sliceHeight[i]);
			_sliceShift[i] = Range(-0.09f, 0.09f) * _tear;
		}
	}

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		Graphics.Blit(source, destination);
		if (_material == null || (_split <= 0.001f && _tear <= 0.001f))
		{
			return;
		}

		if (Time.unscaledTime >= _nextStep)
		{
			_nextStep = Time.unscaledTime + Step;
			Reroll();
		}

		RenderTexture previous = RenderTexture.active;
		RenderTexture.active = destination;
		_material.mainTexture = source;
		GL.PushMatrix();
		try
		{
			GL.LoadOrtho();
			if (_material.SetPass(0))
			{
				GL.Begin(GL.QUADS);
				if (_split > 0.001f)
				{
					float offset = 0.016f * _split;
					Quad(0f, 1f, offset, new Color(1f, 0.1f, 0.25f, 0.32f * _split));
					Quad(0f, 1f, -offset, new Color(0.1f, 0.85f, 1f, 0.32f * _split));
				}
				for (int i = 0; i < _slices; i++)
				{
					Color tint = i % 4 == 0 ? new Color(1f, 0.3f, 0.7f, 1f)
						: i % 4 == 2 ? new Color(0.4f, 1f, 1f, 1f)
						: Color.white;
					Quad(_sliceY[i], _sliceHeight[i], _sliceShift[i], tint);
				}
				GL.End();
			}
		}
		finally
		{
			GL.PopMatrix();
			RenderTexture.active = previous;
			_material.mainTexture = null;
		}
	}

	// A full-width strip of the frame, drawn shifted sideways by `shift`.
	private static void Quad(float y, float height, float shift, Color color)
	{
		GL.Color(color);
		GL.TexCoord2(0f, y);
		GL.Vertex3(shift, y, 0f);
		GL.TexCoord2(0f, y + height);
		GL.Vertex3(shift, y + height, 0f);
		GL.TexCoord2(1f, y + height);
		GL.Vertex3(1f + shift, y + height, 0f);
		GL.TexCoord2(1f, y);
		GL.Vertex3(1f + shift, y, 0f);
	}

	private void OnDestroy()
	{
		if (_material != null)
		{
			Destroy(_material);
		}
	}
}
