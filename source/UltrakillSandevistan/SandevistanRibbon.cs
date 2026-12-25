using System.Collections.Generic;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Light tails behind the player. Unity's TrailRenderer ages with scaled time
/// (about 100x too long here), so points are aged with unscaled time instead.
/// </summary>
internal sealed class SandevistanRibbon
{
	private const float Lifetime = 0.55f;
	private const float MinStep = 0.12f;
	private const float TeleportDistance = 12f;

	private struct Point
	{
		internal Vector3 Position;
		internal float Time;
	}

	private readonly List<Point> _points = new List<Point>();
	private readonly LineRenderer[] _lines;
	private readonly int _skipNewest;
	private static Material _sharedMaterial;

	internal SandevistanRibbon(int lines = 2, int skipNewest = 3)
	{
		_lines = new LineRenderer[lines];
		_skipNewest = skipNewest;
	}

	internal void Tick(Vector3 position, Vector3 right, Color head, Color tail, float amount, float jitter)
	{
		if (amount <= 0.01f || !EnsureLines())
		{
			Clear();
			return;
		}

		if (Time.timeScale <= 0.0001f)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (_points.Count > 0)
		{
			float distSq = (_points[_points.Count - 1].Position - position).sqrMagnitude;
			if (distSq > TeleportDistance * TeleportDistance)
			{
				_points.Clear();
			}
			if (_points.Count == 0 || distSq >= MinStep * MinStep)
			{
				_points.Add(new Point { Position = position, Time = now });
			}
		}
		else
		{
			_points.Add(new Point { Position = position, Time = now });
		}
		while (_points.Count > 0 && (now - _points[0].Time > Lifetime || _points.Count > 64))
		{
			_points.RemoveAt(0);
		}

		for (int side = 0; side < _lines.Length; side++)
		{
			LineRenderer line = _lines[side];
			// The newest points are skipped so the tail never crosses the camera.
			int count = Mathf.Max(0, _points.Count - _skipNewest);
			line.enabled = count > 1;
			if (!line.enabled)
			{
				continue;
			}
			Vector3 offset = _lines.Length == 1 ? right * 0f : right * (side == 0 ? -0.55f : 0.55f);
			line.positionCount = count;
			for (int i = 0; i < count; i++)
			{
				Vector3 wobble = jitter > 0f
					? Vector3.up * Mathf.Sin(now * 37f + i * 2.3f + side * 3f) * jitter
					: Vector3.zero;
				line.SetPosition(i, _points[i].Position + offset + wobble);
			}
			// Index 0 is the oldest point.
			line.startColor = new Color(tail.r, tail.g, tail.b, 0f);
			line.endColor = new Color(head.r, head.g, head.b, 0.85f * amount);
			line.startWidth = 0.02f;
			line.endWidth = 0.16f;
		}
	}

	internal void Clear()
	{
		_points.Clear();
		foreach (LineRenderer line in _lines)
		{
			if (line != null)
			{
				line.enabled = false;
			}
		}
	}

	internal void Destroy()
	{
		Clear();
		for (int i = 0; i < _lines.Length; i++)
		{
			if (_lines[i] != null)
			{
				Object.Destroy(_lines[i].gameObject);
				_lines[i] = null;
			}
		}
	}

	private bool EnsureLines()
	{
		if (_sharedMaterial == null)
		{
			Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
			if (shader == null)
			{
				return false;
			}
			_sharedMaterial = new Material(shader)
			{
				name = "SandevistanRibbonShared",
				hideFlags = HideFlags.HideAndDontSave
			};
		}
		for (int i = 0; i < _lines.Length; i++)
		{
			// Recreated after scene changes, which destroy the old objects.
			if (_lines[i] != null)
			{
				continue;
			}
			GameObject owner = new GameObject("SandevistanRibbon") { layer = 2 };
			_lines[i] = owner.AddComponent<LineRenderer>();
			_lines[i].sharedMaterial = _sharedMaterial;
			_lines[i].useWorldSpace = true;
			_lines[i].enabled = false;
		}
		return true;
	}
}
