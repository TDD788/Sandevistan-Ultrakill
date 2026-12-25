using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;


namespace UltrakillSandevistan;

public partial class SandevistanPlugin
{
	private void TrySpawnGhost()
	{
		if (!_visualsEnabled.Value || !_afterimagesEnabled.Value || _ghostShader == null || !EnsurePlayer())
		{
			return;
		}
		if (_playerRenderers == null || _playerRenderers.Length == 0)
		{
			return;
		}
		Vector3 position = _player.transform.position;
		float now = Time.unscaledTime;
		float elapsed = Mathf.Max(now - _lastMotionSampleTime, 0.0001f);
		float speed = (position - _lastMotionSamplePos).magnitude / elapsed;
		float speedFactor = Mathf.InverseLerp(1.5f, 18f, speed);
		_lastMotionSamplePos = position;
		_lastMotionSampleTime = now;

		float spacing = Mathf.Clamp(_ghostSpacing.Value, 0.05f, 2f) * Mathf.Lerp(1f, 0.55f, speedFactor);
		float distance = (position - _lastGhostPos).magnitude;
		if (distance < spacing)
		{
			_nextGhostTime = now + 0.03f;
			return;
		}

		int quality = Mathf.Clamp(_visualQuality.Value, 1, 4);
		int maxGhosts = Mathf.Clamp(_maxGhosts.Value, 1, 150);
		maxGhosts = Mathf.RoundToInt(maxGhosts * (quality == 1 ? 0.55f : quality == 3 ? 1.35f : quality == 4 ? 1.6f : 1f));
		maxGhosts = Mathf.Clamp(maxGhosts, 1, 150);

		float lifetime = Mathf.Clamp(_fadeDuration.Value, 0.08f, 2f);
		float trailMultiplier = Mathf.Clamp(_afterimageTrailMultiplier.Value, 0.5f, 3f);
		lifetime = Mathf.Clamp(lifetime * trailMultiplier, 0.08f, 4f);
		float qualityIntervalScale = quality == 1 ? 1.35f : quality == 4 ? 0.55f : quality == 3 ? 0.78f : 1f;
		float requestedInterval = Mathf.Clamp(_trailInterval.Value, 0.02f, 0.2f) *
			qualityIntervalScale * Mathf.Lerp(1f, 0.65f, speedFactor);
		// Do not sample faster than the configured pool can retain for the full
		// lifetime; otherwise fast movement would recycle echoes before they fade.
		float interval = Mathf.Max(requestedInterval, lifetime / maxGhosts);
		_nextGhostTime = now + interval;
		// Full: recycle the oldest so the trail never gaps right behind the player.
		while (_activeGhosts.Count >= maxGhosts)
		{
			GhostSnapshot oldest = _activeGhosts[0];
			_activeGhosts.RemoveAt(0);
			oldest.Root.SetActive(false);
			_ghostPool.Push(oldest);
		}

		GhostSnapshot snapshot = _ghostPool.Count > 0 ? _ghostPool.Pop() : CreateGhostSnapshot();
		if (snapshot == null)
		{
			if (!_warnedSnapshotFailure)
			{
				Logger.LogWarning((object)"Could not create an afterimage from the player's renderers.");
				_warnedSnapshotFailure = true;
			}
			_nextGhostTime = Time.unscaledTime + 0.5f;
			return;
		}

		CaptureGhost(snapshot, position, _player.transform.rotation);
		snapshot.SpawnedAt = Time.unscaledTime;
		snapshot.Lifetime = lifetime;
		snapshot.MotionIntensity = speedFactor;
		snapshot.BaseScale = snapshot.Root.transform.localScale.x;
		snapshot.BasePosition = snapshot.Root.transform.position;
		snapshot.Root.SetActive(true);
		_activeGhosts.Add(snapshot);
		_lastGhostPos = position;
	}

	private GhostSnapshot CreateGhostSnapshot()
	{
		if (_ghostShader == null)
		{
			return null;
		}

		GhostSnapshot snapshot = new GhostSnapshot();
		snapshot.Root = new GameObject("SandevistanAfterimage");
		snapshot.Root.layer = 2;
		snapshot.Root.SetActive(false);
		if (_playerRenderers != null)
		{
			foreach (Renderer source in _playerRenderers)
		{
			if (source == null)
			{
				continue;
			}

			SkinnedMeshRenderer skinnedRenderer = source as SkinnedMeshRenderer;
			MeshFilter sourceMeshFilter = skinnedRenderer == null ? source.GetComponent<MeshFilter>() : null;
			if (skinnedRenderer == null && (sourceMeshFilter == null || sourceMeshFilter.sharedMesh == null))
			{
				continue;
			}

			GameObject partObject = new GameObject(source.name);
			partObject.layer = 2;
			// BakeMesh already contains the deformed pose in renderer space. A
			// direct world-space part avoids replaying bone/ancestor scales.
			partObject.transform.SetParent(snapshot.Root.transform, false);
			MeshFilter meshFilter = partObject.AddComponent<MeshFilter>();
			MeshRenderer meshRenderer = partObject.AddComponent<MeshRenderer>();
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			meshRenderer.lightProbeUsage = LightProbeUsage.Off;
			meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

			GhostPart part = new GhostPart
			{
				SourceRenderer = source,
				SourceTransform = source.transform,
				SourceSkinnedRenderer = skinnedRenderer,
				SnapshotTransform = partObject.transform,
				SnapshotMeshFilter = meshFilter,
				SnapshotRenderer = meshRenderer,
				PropertyBlock = new MaterialPropertyBlock()
			};

			if (skinnedRenderer != null)
			{
				part.BakedMesh = new Mesh { name = "SandevistanAfterimageMesh" };
				meshFilter.sharedMesh = part.BakedMesh;
			}
			else
			{
				meshFilter.sharedMesh = sourceMeshFilter.sharedMesh;
			}

			Material[] sourceMaterials = source.sharedMaterials;
			if (sourceMaterials.Length == 0)
			{
				meshRenderer.sharedMaterial = GetGhostMaterial(null);
			}
			else
			{
				Material[] ghostMaterials = new Material[sourceMaterials.Length];
				for (int i = 0; i < sourceMaterials.Length; i++)
				{
					ghostMaterials[i] = GetGhostMaterial(sourceMaterials[i]);
				}
				meshRenderer.sharedMaterials = ghostMaterials;
			}
			snapshot.Parts.Add(part);
		}
		}

		if (snapshot.Parts.Count == 0)
		{
			UnityEngine.Object.Destroy(snapshot.Root);
			return null;
		}
		return snapshot;
	}

	private Material GetGhostMaterial(Material source)
	{
		if (source == null && _defaultGhostMaterial != null)
		{
			return _defaultGhostMaterial;
		}
		if (source != null && _ghostMaterialCache.TryGetValue(source, out Material cached))
		{
			return cached;
		}

		Material material = new Material(_ghostShader)
		{
			name = "SandevistanAfterimageMaterial",
			renderQueue = 3000
		};
		if (source != null && source.mainTexture != null)
		{
			material.mainTexture = source.mainTexture;
		}
		if (source != null)
		{
			_ghostMaterialCache.Add(source, material);
		}
		else
		{
			_defaultGhostMaterial = material;
		}
		return material;
	}

	private void CaptureGhost(GhostSnapshot snapshot, Vector3 position, Quaternion rotation)
	{
		Vector3 manualOffset = new Vector3(
			Mathf.Clamp(_ghostOffsetX.Value, -5f, 5f),
			Mathf.Clamp(_ghostOffsetY.Value, -5f, 5f),
			Mathf.Clamp(_ghostOffsetZ.Value, -5f, 5f));
		Quaternion manualRotation = Quaternion.Euler(
			Mathf.Clamp(_ghostPitch.Value, -45f, 45f),
			Mathf.Clamp(_ghostYaw.Value, -45f, 45f),
			Mathf.Clamp(_ghostRoll.Value, -45f, 45f));
		Vector3 modelOrigin = _playerModelRoot != null ? _playerModelRoot.position : position;
		Vector3 basePosition = modelOrigin + rotation * manualOffset;
		Quaternion baseRotation = rotation * manualRotation;
		Quaternion inverseBaseRotation = Quaternion.Inverse(baseRotation);
		snapshot.Root.transform.position = basePosition;
		snapshot.Root.transform.rotation = baseRotation;
		snapshot.Root.transform.localScale = Vector3.one;

		foreach (GhostPart part in snapshot.Parts)
		{
			if (part.SnapshotRenderer == null || part.SnapshotTransform == null ||
				part.SourceRenderer == null || part.SourceTransform == null)
			{
				part.CapturedVisible = false;
				if (part.SnapshotRenderer != null)
				{
					part.SnapshotRenderer.enabled = false;
				}
				continue;
			}

			// BakeMesh produces vertices relative to the source renderer. Preserve
			// that renderer's world transform instead of replaying its bone hierarchy.
			part.SnapshotTransform.localPosition = inverseBaseRotation *
				(part.SourceTransform.position - basePosition);
			part.SnapshotTransform.localRotation = inverseBaseRotation *
				part.SourceTransform.rotation;
			part.SnapshotTransform.localScale = part.SourceSkinnedRenderer != null
				? part.SourceTransform.parent != null ? part.SourceTransform.parent.lossyScale : Vector3.one
				: part.SourceTransform.lossyScale;
			part.CapturedVisible = part.SourceRenderer.enabled && part.SourceRenderer.gameObject.activeInHierarchy;
			part.SnapshotRenderer.enabled = part.CapturedVisible;
			if (part.CapturedVisible && part.SourceSkinnedRenderer != null)
			{
				// BakeMesh includes the renderer's own scale; the clone restores its parent's world scale.
				part.SourceSkinnedRenderer.BakeMesh(part.BakedMesh, useScale: true);
				part.BakedMesh.RecalculateBounds();
			}
			if (DebugLogging && !_ghostCaptureLogged)
			{
				LogDebug("Afterimage part " + part.SourceTransform.name +
					" srcBounds=" + part.SourceRenderer.bounds.size.ToString("0.000") +
					" ghostBounds=" + part.SnapshotRenderer.bounds.size.ToString("0.000") +
					" srcCenter=" + part.SourceRenderer.bounds.center.ToString("0.00") +
					" ghostCenter=" + part.SnapshotRenderer.bounds.center.ToString("0.00") +
					" bakedVerts=" + (part.BakedMesh != null ? part.BakedMesh.vertexCount : -1) +
					" bakedLocalBounds=" + (part.BakedMesh != null ? part.BakedMesh.bounds.size.ToString("0.000") : "n/a") +
					" srcPos=" + part.SourceTransform.position.ToString("0.00") +
					" ghostPos=" + part.SnapshotTransform.position.ToString("0.00") +
					" lossyScale=" + part.SourceTransform.lossyScale.ToString("0.000"));
			}
		}
		// Scale is linear around the model origin: 1 preserves the source,
		// 2 doubles it and 3 triples it. Skinned parts retain their parent scale.
		float requestedScale = Mathf.Clamp(_ghostScale.Value, 0.1f, 3f);
		snapshot.Root.transform.localScale = Vector3.one * requestedScale;
		_ghostCaptureLogged = true;
	}

	private void UpdateGhosts()
	{
		if (_activeGhosts.Count == 0 || Time.timeScale <= TimeEpsilon)
		{
			return;
		}
		Camera camera = ResolvePlayerCamera();
		for (int i = _activeGhosts.Count - 1; i >= 0; i--)
		{
			GhostSnapshot snapshot = _activeGhosts[i];
			snapshot.Age = Mathf.Clamp01((Time.unscaledTime - snapshot.SpawnedAt) / snapshot.Lifetime);
			if (snapshot.Age >= 1f)
			{
				snapshot.Root.SetActive(false);
				_ghostPool.Push(snapshot);
				_activeGhosts.RemoveAt(i);
				continue;
			}

			Color color = Color.Lerp(
				PsychoActive
					? Color.Lerp(new Color(1f, 0.02f, 0.2f, 1f), new Color(1f, 0.85f, 0.05f, 1f), Mathf.PingPong(snapshot.Age * 3f + i * 0.21f, 1f))
					: GetGhostColor(snapshot.Age),
				new Color(0.55f, 1f, 0.75f, 1f),
				snapshot.MotionIntensity * 0.25f) * Mathf.Clamp(_ghostIntensity.Value, 0.5f, 3f);
			float fade = Mathf.Pow(1f - snapshot.Age, Mathf.Clamp(_ghostFadeExponent.Value, 0.5f, 4f));
			// Bright "birth" flash, then a slight shrink as the echo dissolves.
			float birth = 1f - SandevistanFx.Smooth(snapshot.Age / 0.18f);
			color = Color.Lerp(color, Color.white, birth * 0.45f);
			snapshot.Root.transform.localScale = Vector3.one *
				(snapshot.BaseScale * Mathf.Lerp(1f, 0.94f, SandevistanFx.Smooth(snapshot.Age)));
			// Echoes stutter sideways around their captured origin while the mind is breaking.
			float stutter = _cyberFx.Spasm * 0.25f * CyberFxAmount();
			if (stutter > 0f)
			{
				snapshot.Root.transform.position = snapshot.BasePosition + snapshot.Root.transform.right *
					(Mathf.Sin(Time.unscaledTime * 53f + snapshot.SpawnedAt * 17f) * stutter * 0.35f);
			}
			else
			{
				snapshot.Root.transform.position = snapshot.BasePosition;
			}
			color.a = Mathf.Clamp01(_ghostOpacity.Value) *
				Mathf.Lerp(0.55f, 1f, snapshot.MotionIntensity) * fade;
			// Distance fade: echoes farther than AfterimageFadeDistance disappear.
			// 0 disables distance fading (time-based fade only).
			float fadeDistance = Mathf.Clamp(_ghostFadeDistance.Value, 0f, 100f);
			if (fadeDistance > 0f && camera != null)
			{
				float dist = Vector3.Distance(camera.transform.position, snapshot.Root.transform.position);
				float distFade = Mathf.Clamp01(1f - dist / fadeDistance);
				color.a *= distFade;
			}
			foreach (GhostPart part in snapshot.Parts)
			{
				if (part.SnapshotRenderer == null || part.PropertyBlock == null)
				{
					continue;
				}
				bool visible = part.CapturedVisible;
				if (visible && camera != null)
				{
					Bounds bounds = part.SnapshotRenderer.bounds;
					Vector3 nearestPoint = bounds.ClosestPoint(camera.transform.position);
					float clearance = Mathf.Clamp(_cameraClearance.Value, 0.1f, 1.5f);
					if (bounds.Contains(camera.transform.position) ||
						(Vector3.SqrMagnitude(nearestPoint - camera.transform.position) < clearance * clearance &&
							Vector3.Dot(bounds.center - camera.transform.position, camera.transform.forward) > -0.25f))
					{
						visible = false;
					}
				}
				part.SnapshotRenderer.enabled = visible;
				part.PropertyBlock.Clear();
				part.PropertyBlock.SetColor(ColorPropertyId, color);
				part.PropertyBlock.SetColor(BaseColorPropertyId, color);
				part.SnapshotRenderer.SetPropertyBlock(part.PropertyBlock);
			}
		}
	}

	private static Color GetGhostColor(float age)
	{
		float segment = Mathf.Clamp01(age) * 5f;
		if (segment < 1f)
		{
			return Color.Lerp(Palette[0], Palette[1], segment);
		}
		if (segment < 2f)
		{
			return Color.Lerp(Palette[1], Palette[2], segment - 1f);
		}
		if (segment < 3f)
		{
			return Color.Lerp(Palette[2], Palette[3], segment - 2f);
		}
		if (segment < 4f)
		{
			return Color.Lerp(Palette[3], Palette[4], segment - 3f);
		}
		return Color.Lerp(Palette[4], Palette[5], segment - 4f);
	}

	private void CleanupGhosts()
	{
		foreach (GhostSnapshot snapshot in _activeGhosts)
		{
			DestroyGhostSnapshot(snapshot);
		}
		foreach (GhostSnapshot snapshot in _ghostPool)
		{
			DestroyGhostSnapshot(snapshot);
		}
		_activeGhosts.Clear();
		_ghostPool.Clear();
	}

	private void RecycleActiveGhosts()
	{
		int recycled = _activeGhosts.Count;
		foreach (GhostSnapshot snapshot in _activeGhosts)
		{
			if (snapshot == null)
			{
				continue;
			}
			if (snapshot.Root != null)
			{
				snapshot.Root.SetActive(false);
			}
			_ghostPool.Push(snapshot);
		}
		_activeGhosts.Clear();
		LogDebug("Recycled " + recycled + " active afterimages without destroying the pool.");
	}

	private static void DestroyGhostSnapshot(GhostSnapshot snapshot)
	{
		if (snapshot == null)
		{
			return;
		}
		foreach (GhostPart part in snapshot.Parts)
		{
			if (part.BakedMesh != null)
			{
				UnityEngine.Object.Destroy(part.BakedMesh);
			}
		}
		if (snapshot.Root != null)
		{
			UnityEngine.Object.Destroy(snapshot.Root);
		}
	}

	private void DestroyGhostMaterials()
	{
		foreach (Material material in _ghostMaterialCache.Values)
		{
			if (material != null)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
		_ghostMaterialCache.Clear();
		if (_defaultGhostMaterial != null)
		{
			UnityEngine.Object.Destroy(_defaultGhostMaterial);
			_defaultGhostMaterial = null;
		}
	}

	private Shader ResolveGhostShader()
	{
		string[] array = new string[3] { "Sprites/Default", "UI/Default", "Legacy Shaders/Particles/Alpha Blended" };
		for (int i = 0; i < array.Length; i++)
		{
			Shader val = Shader.Find(array[i]);
			if ((Object)(object)val != (Object)null)
			{
				return val;
			}
		}
		return null;
	}

}
