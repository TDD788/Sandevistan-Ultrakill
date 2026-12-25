using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace UltrakillSandevistan;

/// <summary>
/// Cyberpsychosis visions of V2. Figures are built from copied meshes only: no
/// game object is ever instantiated, so no game script, collider or AI is cloned.
/// </summary>
internal sealed class SandevistanHallucinations
{
	private const float ModelHeight = 3.5f;
	private const int CloudPuffs = 22;
	private const int EnemiesPerGuarantee = 15;

	private struct Piece
	{
		internal Mesh Mesh;
		internal Vector3 Position;
		internal Quaternion Rotation;
		internal Vector3 Scale;
		internal bool Eye;
	}

	private sealed class Figure
	{
		internal GameObject Root;
		internal Transform Red, Cyan, Body;
		internal readonly List<Transform> Cloud = new List<Transform>();
	}

	// An enemy wearing the V2 look. Only its renderers are hidden.
	private sealed class Skin
	{
		internal Enemy Enemy;
		internal Figure Figure;
		internal readonly List<Renderer> Hidden = new List<Renderer>();
		internal float FeetOffset;
		internal float Until;
	}

	private readonly System.Random _random = new System.Random();
	private readonly SandevistanV2Loader _loader = new SandevistanV2Loader();
	private readonly List<Figure> _figures = new List<Figure>();
	private readonly List<Skin> _skins = new List<Skin>();
	private readonly HashSet<int> _seenEnemies = new HashSet<int>();
	private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
	private List<Piece> _template;
	private bool _templateIsReal;
	private Material _dark, _red, _cyan, _eye, _smoke;
	private Mesh _cube, _quad;
	private float _nextTemplateTry, _nextGhost, _nextSkin, _nextScan, _nextStep;
	private string _templateProblem;
	private int _blockCount;
	private bool _blockHasSkin;
	private bool _active;

	/// <param name="frequencyBonus">Percent added to how often visions appear.</param>
	internal void Tick(bool psycho, Vector3 player, Camera camera, float frequencyBonus, int maxFigures)
	{
		if (!psycho)
		{
			if (_active)
			{
				Clear();
			}
			return;
		}
		// Fetch the model on demand so we don't scan Resources while inactive.
		if (!_templateIsReal && Time.unscaledTime >= _nextTemplateTry)
		{
			EnsureTemplate(Time.unscaledTime);
		}
		if (camera == null || Time.timeScale <= 0.0001f || !EnsureResources() || _template == null)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (!_active)
		{
			_active = true;
			_nextGhost = now + 0.6f;
			_nextSkin = now + 3f;
		}
		float rate = 1f + Mathf.Max(0f, frequencyBonus) / 100f;

		Enemy[] cachedEnemies = null;
		if (now >= _nextScan)
		{
			_nextScan = now + 0.5f;
			cachedEnemies = Object.FindObjectsOfType<Enemy>();
			ScanEnemies(cachedEnemies, now);
		}
		if (now >= _nextGhost)
		{
			_nextGhost = now + Range(0.95f, 1.75f) / rate;
			SpawnGhost(player, camera, Mathf.Max(1, maxFigures));
		}
		if (now >= _nextSkin)
		{
			_nextSkin = now + Range(3f, 6f) / rate;
			Enemy[] enemies = cachedEnemies ?? Object.FindObjectsOfType<Enemy>();
			if (enemies.Length > 0)
			{
				SkinEnemy(enemies[_random.Next(enemies.Length)], now + 5f);
			}
		}

		bool step = now >= _nextStep;
		if (step)
		{
			_nextStep = now + 1f / 12f;
		}
		foreach (Figure figure in _figures)
		{
			Animate(figure, camera, player, step);
		}
		for (int i = _skins.Count - 1; i >= 0; i--)
		{
			Skin skin = _skins[i];
			if (skin.Enemy == null || skin.Enemy.health <= 0f || now >= skin.Until || skin.Figure.Root == null)
			{
				Remove(skin);
				_skins.RemoveAt(i);
				continue;
			}
			Vector3 forward = skin.Enemy.transform.forward;
			forward.y = 0f;
			if (forward.sqrMagnitude > 0.01f)
			{
				skin.Figure.Root.transform.rotation = Quaternion.LookRotation(forward);
			}
			skin.Figure.Root.transform.position = skin.Enemy.transform.position + Vector3.up * skin.FeetOffset;
			Animate(skin.Figure, camera, player, step);
		}
	}

	private float Range(float min, float max)
	{
		return min + (float)_random.NextDouble() * (max - min);
	}

	// Guarantees at least one V2 skin in every block of 15 newly seen enemies.
	private void ScanEnemies(Enemy[] enemies, float now)
	{
		foreach (Enemy enemy in enemies)
		{
			if (enemy == null || enemy.health <= 0f || !_seenEnemies.Add(enemy.GetInstanceID()))
			{
				continue;
			}
			_blockCount++;
			if (!_blockHasSkin && (_blockCount >= EnemiesPerGuarantee || _random.Next(EnemiesPerGuarantee) == 0))
			{
				_blockHasSkin = SkinEnemy(enemy, now + 8f);
			}
			if (_blockCount >= EnemiesPerGuarantee && _blockHasSkin)
			{
				_blockCount = 0;
				_blockHasSkin = false;
			}
		}
	}

	private bool HasSkin(Enemy enemy)
	{
		for (int i = 0; i < _skins.Count; i++)
		{
			if (_skins[i].Enemy == enemy)
			{
				return true;
			}
		}
		return false;
	}

	private bool SkinEnemy(Enemy enemy, float until)
	{
		if (enemy == null || enemy.health <= 0f || HasSkin(enemy))
		{
			return false;
		}
		Skin skin = new Skin { Enemy = enemy, Until = until };
		float height = ModelHeight;
		float feet = enemy.transform.position.y;
		Bounds combined = default;
		bool hasBounds = false;
		foreach (Collider col in enemy.GetComponentsInChildren<Collider>())
		{
			if (col == null || !col.enabled || col.isTrigger)
			{
				continue;
			}
			if (!hasBounds)
			{
				combined = col.bounds;
				hasBounds = true;
			}
			else
			{
				combined.Encapsulate(col.bounds);
			}
		}
		if (hasBounds)
		{
			height = Mathf.Clamp(combined.size.y, 2f, 9f);
			feet = combined.min.y;
		}
		skin.FeetOffset = feet - enemy.transform.position.y;
		foreach (Renderer renderer in enemy.GetComponentsInChildren<Renderer>())
		{
			if (renderer.enabled && (renderer is SkinnedMeshRenderer || renderer is MeshRenderer))
			{
				renderer.enabled = false;
				skin.Hidden.Add(renderer);
			}
		}
		skin.Figure = Build(height / ModelHeight);
		skin.Figure.Root.transform.position = new Vector3(enemy.transform.position.x, feet, enemy.transform.position.z);
		_skins.Add(skin);
		return true;
	}

	private void SpawnGhost(Vector3 player, Camera camera, int maxFigures)
	{
		Vector3 forward = camera.transform.forward;
		forward.y = 0f;
		if (forward.sqrMagnitude < 0.01f)
		{
			return;
		}
		// Mostly inside the field of view, standing on real floor.
		Vector3 direction = Quaternion.Euler(0f, Range(-60f, 60f), 0f) * forward.normalized;
		Vector3 above = player + direction * Range(7f, 18f) + Vector3.up * 6f;
		if (!Physics.Raycast(above, Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
		{
			return;
		}
		while (_figures.Count >= maxFigures)
		{
			Destroy(_figures[0]);
			_figures.RemoveAt(0);
		}
		Figure figure = Build(1f);
		Vector3 look = player - hit.point;
		look.y = 0f;
		figure.Root.transform.position = hit.point;
		if (look.sqrMagnitude > 0.01f)
		{
			// Turns toward you once, then never moves again.
			figure.Root.transform.rotation = Quaternion.LookRotation(look);
		}
		_figures.Add(figure);
	}

	private Figure Build(float scale)
	{
		Figure figure = new Figure { Root = new GameObject("SandevistanV2Vision") };
		figure.Body = Layer(figure.Root.transform, _dark, true);
		figure.Red = Layer(figure.Root.transform, _red, false);
		figure.Cyan = Layer(figure.Root.transform, _cyan, false);
		for (int i = 0; i < CloudPuffs; i++)
		{
			Material material = i % 9 == 0 ? _red : i % 9 == 4 ? _cyan : _smoke;
			figure.Cloud.Add(Part(figure.Root.transform, _quad, material).transform);
		}
		figure.Root.transform.localScale = Vector3.one * scale;
		Scatter(figure);
		return figure;
	}

	private Transform Layer(Transform parent, Material material, bool withEye)
	{
		Transform layer = new GameObject("Layer").transform;
		layer.SetParent(parent, false);
		foreach (Piece piece in _template)
		{
			if (piece.Eye && !withEye)
			{
				continue;
			}
			Transform part = Part(layer, piece.Mesh, piece.Eye ? _eye : material).transform;
			part.localPosition = piece.Position;
			part.localRotation = piece.Rotation;
			part.localScale = piece.Scale;
		}
		return layer;
	}

	private static GameObject Part(Transform parent, Mesh mesh, Material material)
	{
		GameObject part = new GameObject("Part");
		part.transform.SetParent(parent, false);
		part.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer renderer = part.AddComponent<MeshRenderer>();
		int subMeshes = Mathf.Max(1, mesh.subMeshCount);
		if (subMeshes == 1)
		{
			renderer.sharedMaterial = material;
		}
		else
		{
			Material[] materials = new Material[subMeshes];
			for (int i = 0; i < materials.Length; i++)
			{
				materials[i] = material;
			}
			renderer.sharedMaterials = materials;
		}
		renderer.shadowCastingMode = ShadowCastingMode.Off;
		renderer.receiveShadows = false;
		return part;
	}

	private void Animate(Figure figure, Camera camera, Vector3 player, bool step)
	{
		if (figure.Root == null)
		{
			return;
		}
		// Keep the V2 vision facing the player at all times.
		Vector3 toPlayer = player - figure.Root.transform.position;
		toPlayer.y = 0f;
		if (toPlayer.sqrMagnitude > 0.01f)
		{
			figure.Root.transform.rotation = Quaternion.LookRotation(toPlayer);
		}
		foreach (Transform puff in figure.Cloud)
		{
			puff.rotation = camera.transform.rotation;
		}
		if (step)
		{
			Scatter(figure);
		}
	}

	// The body stays still; only the black glitch cloud and color echoes jump.
	private void Scatter(Figure figure)
	{
		float jump = _random.Next(8) == 0 ? 0.45f : 0.08f;
		figure.Red.localPosition = new Vector3(Range(0f, jump), 0f, 0f);
		figure.Cyan.localPosition = new Vector3(-Range(0f, jump), 0f, 0f);
		figure.Body.gameObject.SetActive(_random.Next(16) != 0);
		for (int i = 0; i < figure.Cloud.Count; i++)
		{
			bool sliver = i % 9 == 0 || i % 9 == 4;
			// Denser around the feet and shoulders than over the face.
			float height = i % 2 == 0 ? Range(0f, 1.3f) : Range(1.6f, 3.9f);
			figure.Cloud[i].localPosition = new Vector3(Range(-1.3f, 1.3f), height, Range(-0.7f, 0.2f));
			figure.Cloud[i].localScale = sliver
				? new Vector3(Range(0.5f, 1.4f), Range(0.03f, 0.08f), 1f)
				: new Vector3(Range(0.25f, 1f), Range(0.1f, 0.55f), 1f);
		}
	}

	private bool EnsureResources()
	{
		if (_dark != null)
		{
			return true;
		}
		Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
		if (shader == null)
		{
			return false;
		}
		_dark = Make(shader, new Color(0.05f, 0.01f, 0.04f, 0.92f), 3000);
		_red = Make(shader, new Color(1f, 0.05f, 0.2f, 0.35f), 3001);
		_cyan = Make(shader, new Color(0f, 0.85f, 1f, 0.25f), 3001);
		_eye = Make(shader, new Color(1f, 0.1f, 0.05f, 1f), 3003);
		_smoke = Make(shader, new Color(0f, 0f, 0f, 0.7f), 3002);
		_cube = PrimitiveMesh(PrimitiveType.Cube);
		_quad = PrimitiveMesh(PrimitiveType.Quad);
		return true;
	}

	private static Material Make(Shader shader, Color color, int queue)
	{
		Material material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
		material.SetColor("_Color", color);
		return material;
	}

	private static Mesh PrimitiveMesh(PrimitiveType type)
	{
		GameObject temporary = GameObject.CreatePrimitive(type);
		Mesh mesh = temporary.GetComponent<MeshFilter>().sharedMesh;
		Collider collider = temporary.GetComponent<Collider>();
		if (collider != null)
		{
			Object.Destroy(collider);
		}
		Object.Destroy(temporary);
		return mesh;
	}

	// The real V2 mesh, loading it if needed; a stand-in shape until then.
	private void EnsureTemplate(float now)
	{
		_nextTemplateTry = now + (_loader.Exhausted ? 5f : 0.5f);
		if (_cube == null && !EnsureResources())
		{
			return;
		}
		try
		{
			GameObject source = FindV2();
			if (source == null)
			{
				source = _loader.Poll();
			}
			if (source != null)
			{
				List<Piece> captured = Capture(source.transform);
				if (captured.Count > 0)
				{
					_template = captured;
					_templateIsReal = true;
					_templateProblem = null;
					SandevistanPlugin.LogInfo("Hallucinations use the V2 model from " + source.name + " in its rest pose.");
					return;
				}
				ReportTemplateProblem("V2 model found but its rest pose could not be captured from " + source.name);
				_nextTemplateTry = now + 2f;
			}
		}
		catch (Exception exception)
		{
			ReportTemplateProblem("V2 model capture failed: " + exception.Message);
		}
		if (_template == null)
		{
			_template = StandIn();
		}
	}

	private void ReportTemplateProblem(string message)
	{
		if (_templateProblem == message)
		{
			return;
		}
		_templateProblem = message;
		SandevistanPlugin.LogInfo(message + "; showing the stand-in figure meanwhile.");
	}

	private static GameObject FindV2()
	{
		Assembly game = typeof(Enemy).Assembly;
		Type v2 = game.GetType("V2");
		if (v2 != null)
		{
			foreach (Object found in Resources.FindObjectsOfTypeAll(v2))
			{
				if (found is Component component)
				{
					return component.gameObject;
				}
			}
		}
		// Spawner-arm catalogue entries also reference enemy prefabs.
		Type spawnable = game.GetType("SpawnableObject");
		FieldInfo prefab = spawnable?.GetField("gameObject");
		if (prefab != null)
		{
			foreach (Object entry in Resources.FindObjectsOfTypeAll(spawnable))
			{
				if (entry.name.IndexOf("V2", StringComparison.OrdinalIgnoreCase) >= 0 &&
					prefab.GetValue(entry) is GameObject model && model != null)
				{
					return model;
				}
			}
		}
		return null;
	}

	private List<Piece> Capture(Transform root)
	{
		Animator animator = root.GetComponentInChildren<Animator>(true);
		if (animator != null)
		{
			// Pose a private clone so the prefab is untouched and the bind (T) pose is never baked.
			return CapturePosed(animator);
		}
		return CaptureStatic(root);
	}

	private List<Piece> CapturePosed(Animator animator)
	{
		Transform poseRoot = animator.transform;
		List<AnimationClip> clips = FindRestClips(animator);
		if (clips.Count == 0)
		{
			ReportTemplateProblem("V2 has no rest pose animation clip");
			return new List<Piece>();
		}
		Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform>();
		GameObject cloneObject = new GameObject("SandevistanV2Pose");
		List<Mesh> made = new List<Mesh>();
		try
		{
			Transform cloneRoot = CloneTransform(poseRoot, cloneObject.transform, map);
			Vector3 poseScale = poseRoot.lossyScale;
			cloneRoot.localPosition = Vector3.zero;
			cloneRoot.localRotation = Quaternion.identity;
			cloneRoot.localScale = poseScale;

			// The prefab keeps the whole character object inactive until the V2 script
			// switches it on, so renderers are picked by their own flags instead of the
			// active chain. Only the main body skeleton is copied; weapon meshes that
			// live under the hands are driven by other animators and are left out.
			List<SkinnedMeshRenderer> candidates = new List<SkinnedMeshRenderer>();
			SkinnedMeshRenderer main = null;
			foreach (SkinnedMeshRenderer renderer in poseRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				if (!renderer.enabled || renderer.sharedMesh == null || renderer.bones == null || renderer.bones.Length == 0)
				{
					continue;
				}
				if (!map.ContainsKey(renderer.transform))
				{
					continue;
				}
				candidates.Add(renderer);
				if (main == null || renderer.bones.Length > main.bones.Length)
				{
					main = renderer;
				}
			}
			HashSet<Transform> skeleton = new HashSet<Transform>();
			if (main != null)
			{
				foreach (Transform bone in main.bones)
				{
					if (bone != null)
					{
						skeleton.Add(bone);
					}
				}
			}
			List<KeyValuePair<SkinnedMeshRenderer, SkinnedMeshRenderer>> copies = new List<KeyValuePair<SkinnedMeshRenderer, SkinnedMeshRenderer>>();
			foreach (SkinnedMeshRenderer original in candidates)
			{
				Transform[] bones = new Transform[original.bones.Length];
				bool valid = true;
				for (int i = 0; i < bones.Length && valid; i++)
				{
					Transform bone = original.bones[i];
					if (bone == null || !skeleton.Contains(bone) || !map.TryGetValue(bone, out bones[i]))
					{
						valid = false;
					}
				}
				if (!valid || !map.TryGetValue(original.transform, out Transform node))
				{
					continue;
				}
				SkinnedMeshRenderer copy = node.gameObject.AddComponent<SkinnedMeshRenderer>();
				copy.sharedMesh = original.sharedMesh;
				copy.bones = bones;
				if (original.rootBone != null && map.TryGetValue(original.rootBone, out Transform rootBone))
				{
					copy.rootBone = rootBone;
				}
				copy.quality = original.quality;
				copy.updateWhenOffscreen = true;
				copy.enabled = true;
				copies.Add(new KeyValuePair<SkinnedMeshRenderer, SkinnedMeshRenderer>(original, copy));
			}
			if (copies.Count == 0)
			{
				ReportTemplateProblem("V2 has no skinned body mesh under " + poseRoot.name);
				return new List<Piece>();
			}

			List<Transform> nodes = new List<Transform>();
			foreach (KeyValuePair<Transform, Transform> pair in map)
			{
				if (pair.Value != cloneRoot)
				{
					nodes.Add(pair.Value);
				}
			}
			bool posed = false;
			foreach (AnimationClip clip in clips)
			{
				if (SampleClip(clip, cloneRoot.gameObject, nodes))
				{
					posed = true;
					break;
				}
			}
			if (!posed)
			{
				posed = SampleAnimator(animator, clips[0], cloneRoot.gameObject, nodes);
			}
			if (!posed)
			{
				ReportTemplateProblem("V2 rest pose clip did not drive any bone");
				return new List<Piece>();
			}

			// Keep the model in the prefab's own frame; only the body pose matters.
			cloneRoot.localPosition = Vector3.zero;
			cloneRoot.localRotation = Quaternion.identity;
			cloneRoot.localScale = poseScale;

			List<Piece> pieces = new List<Piece>();
			Quaternion inverse = Quaternion.Inverse(cloneRoot.rotation);
			foreach (KeyValuePair<SkinnedMeshRenderer, SkinnedMeshRenderer> pair in copies)
			{
				SkinnedMeshRenderer copy = pair.Value;
				Mesh mesh = new Mesh();
				copy.BakeMesh(mesh, true);
				if (mesh.vertexCount == 0)
				{
					Object.Destroy(mesh);
					continue;
				}
				mesh.RecalculateBounds();
				made.Add(mesh);
				pieces.Add(new Piece
				{
					Mesh = mesh,
					Position = inverse * (copy.transform.position - cloneRoot.position),
					Rotation = inverse * copy.transform.rotation,
					Scale = Vector3.one
				});
			}
			List<Piece> fitted = Fit(pieces, made);
			if (fitted.Count > 0)
			{
				made.Clear();
			}
			else
			{
				ReportTemplateProblem("V2 baked mesh has no measurable height");
			}
			return fitted;
		}
		finally
		{
			foreach (Mesh mesh in made)
			{
				if (mesh != null)
				{
					Object.Destroy(mesh);
				}
			}
			if (cloneObject != null)
			{
				cloneObject.SetActive(false);
				Object.Destroy(cloneObject);
			}
		}
	}

	private List<Piece> CaptureStatic(Transform root)
	{
		List<Piece> pieces = new List<Piece>();
		List<Mesh> made = new List<Mesh>();
		Quaternion inverse = Quaternion.Inverse(root.rotation);
		foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
		{
			// Skip hidden alternates such as holstered weapons.
			if (!IsShown(renderer, root))
			{
				continue;
			}
			Piece piece = new Piece
			{
				Position = inverse * (renderer.transform.position - root.position),
				Rotation = inverse * renderer.transform.rotation,
				Scale = Vector3.one
			};
			if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
			{
				piece.Mesh = new Mesh();
				skinned.BakeMesh(piece.Mesh, true);
				if (piece.Mesh.vertexCount == 0)
				{
					Object.Destroy(piece.Mesh);
					continue;
				}
				piece.Mesh.RecalculateBounds();
				made.Add(piece.Mesh);
			}
			else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
			{
				piece.Mesh = filter.sharedMesh;
				piece.Scale = renderer.transform.lossyScale;
			}
			else
			{
				continue;
			}
			pieces.Add(piece);
			if (pieces.Count >= 60)
			{
				break;
			}
		}
		List<Piece> fitted = Fit(pieces, made);
		if (fitted.Count > 0)
		{
			made.Clear();
			return fitted;
		}
		foreach (Mesh mesh in made)
		{
			if (mesh != null)
			{
				Object.Destroy(mesh);
			}
		}
		return fitted;
	}

	private List<Piece> Fit(List<Piece> pieces, List<Mesh> owned)
	{
		if (pieces.Count == 0)
		{
			return new List<Piece>();
		}
		float min = float.MaxValue;
		float max = float.MinValue;
		for (int i = 0; i < pieces.Count; i++)
		{
			Piece piece = pieces[i];
			Bounds bounds = piece.Mesh.bounds;
			for (int corner = 0; corner < 8; corner++)
			{
				Vector3 sign = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
				Vector3 point = piece.Position + piece.Rotation * Vector3.Scale(piece.Scale, bounds.center + Vector3.Scale(bounds.extents, sign));
				min = Mathf.Min(min, point.y);
				max = Mathf.Max(max, point.y);
			}
		}
		if (max - min < 0.01f)
		{
			return new List<Piece>();
		}
		// Feet on the floor, same height as the player.
		float fit = ModelHeight / (max - min);
		for (int i = 0; i < pieces.Count; i++)
		{
			Piece piece = pieces[i];
			piece.Position = (piece.Position - Vector3.up * min) * fit;
			piece.Scale *= fit;
			pieces[i] = piece;
		}
		_ownedMeshes.AddRange(owned);
		return pieces;
	}

	private static Transform CloneTransform(Transform source, Transform parent, Dictionary<Transform, Transform> map)
	{
		GameObject clone = new GameObject(source.name);
		Transform transform = clone.transform;
		transform.SetParent(parent, false);
		transform.localPosition = source.localPosition;
		transform.localRotation = source.localRotation;
		transform.localScale = source.localScale;
		map[source] = transform;
		for (int i = 0; i < source.childCount; i++)
		{
			CloneTransform(source.GetChild(i), transform, map);
		}
		return transform;
	}

	private static readonly string[] RestClipNames = { "Standing", "Stand", "ThroneIntroIdle", "Idle" };

	private static List<AnimationClip> FindRestClips(Animator animator)
	{
		List<AnimationClip> pool = new List<AnimationClip>();
		RuntimeAnimatorController controller = animator != null ? animator.runtimeAnimatorController : null;
		if (controller != null && controller.animationClips != null)
		{
			pool.AddRange(controller.animationClips);
		}
		List<AnimationClip> ordered = new List<AnimationClip>();
		for (int name = 0; name < RestClipNames.Length; name++)
		{
			foreach (AnimationClip clip in pool)
			{
				if (clip != null && string.Equals(clip.name, RestClipNames[name], StringComparison.OrdinalIgnoreCase) && !ordered.Contains(clip))
				{
					ordered.Add(clip);
				}
			}
		}
		if (ordered.Count == 0)
		{
			// Fallback for a prefab whose controller dependency was not loaded with it.
			foreach (AnimationClip clip in Resources.FindObjectsOfTypeAll<AnimationClip>())
			{
				if (clip == null)
				{
					continue;
				}
				for (int name = 0; name < RestClipNames.Length; name++)
				{
					if (string.Equals(clip.name, RestClipNames[name], StringComparison.OrdinalIgnoreCase))
					{
						ordered.Add(clip);
						break;
					}
				}
			}
		}
		return ordered;
	}

	private static void Snapshot(List<Transform> nodes, Quaternion[] rotations, Vector3[] positions)
	{
		for (int i = 0; i < nodes.Count; i++)
		{
			rotations[i] = nodes[i].localRotation;
			positions[i] = nodes[i].localPosition;
		}
	}

	private static bool PoseChanged(List<Transform> nodes, Quaternion[] rotations, Vector3[] positions)
	{
		for (int i = 0; i < nodes.Count; i++)
		{
			if (Quaternion.Angle(rotations[i], nodes[i].localRotation) > 0.05f ||
				(positions[i] - nodes[i].localPosition).sqrMagnitude > 1e-6f)
			{
				return true;
			}
		}
		return false;
	}

	private static bool SampleClip(AnimationClip clip, GameObject cloneRoot, List<Transform> nodes)
	{
		Quaternion[] rotations = new Quaternion[nodes.Count];
		Vector3[] positions = new Vector3[nodes.Count];
		Snapshot(nodes, rotations, positions);
		try
		{
			float time = clip.length > 0.1f ? Mathf.Min(clip.length * 0.25f, 1f) : 0f;
			clip.SampleAnimation(cloneRoot, time);
		}
		catch
		{
			return false;
		}
		return PoseChanged(nodes, rotations, positions);
	}

	// Runtime Animator playback in case direct clip sampling is rejected.
	private static bool SampleAnimator(Animator source, AnimationClip clip, GameObject cloneRoot, List<Transform> nodes)
	{
		Quaternion[] rotations = new Quaternion[nodes.Count];
		Vector3[] positions = new Vector3[nodes.Count];
		try
		{
			Snapshot(nodes, rotations, positions);
			Animator animator = cloneRoot.AddComponent<Animator>();
			animator.runtimeAnimatorController = source.runtimeAnimatorController;
			animator.avatar = source.avatar;
			animator.applyRootMotion = false;
			animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			animator.Play(clip.name, 0, 0f);
			animator.Update(0f);
			if (PoseChanged(nodes, rotations, positions))
			{
				return true;
			}
			animator.Update(0f);
			return PoseChanged(nodes, rotations, positions);
		}
		catch
		{
			return false;
		}
	}

	// Prefabs are never "active in hierarchy", so walk the local flags instead.
	private static bool IsShown(Renderer renderer, Transform root)
	{
		if (!renderer.enabled)
		{
			return false;
		}
		for (Transform current = renderer.transform; current != null && current != root; current = current.parent)
		{
			if (!current.gameObject.activeSelf)
			{
				return false;
			}
		}
		return true;
	}

	private List<Piece> StandIn()
	{
		List<Piece> pieces = new List<Piece>();
		void Box(float x, float y, float z, float width, float height, float depth, float roll = 0f, bool eye = false)
		{
			pieces.Add(new Piece
			{
				Mesh = _cube,
				Position = new Vector3(x, y, z),
				Rotation = Quaternion.Euler(0f, 0f, roll),
				Scale = new Vector3(width, height, depth),
				Eye = eye
			});
		}
		Box(0f, 2.25f, 0f, 0.9f, 1f, 0.5f);
		Box(0f, 1.6f, 0f, 0.55f, 0.4f, 0.35f);
		Box(0f, 3.1f, 0f, 0.55f, 0.55f, 0.55f);
		Box(0f, 3.12f, 0.3f, 0.18f, 0.18f, 0.05f, 45f, true);
		for (int side = -1; side <= 1; side += 2)
		{
			Box(side * 0.28f, 0.7f, 0f, 0.24f, 1.4f, 0.28f, side * 3f);
			Box(side * 0.68f, 2.05f, 0f, 0.2f, 1.3f, 0.22f, side * 9f);
			// Wings.
			Box(side * 1f, 2.9f, -0.35f, 1.3f, 0.1f, 0.06f, side * 30f);
			Box(side * 1.05f, 2.5f, -0.35f, 1.3f, 0.1f, 0.06f, side * 8f);
			Box(side * 0.95f, 2.1f, -0.35f, 1.1f, 0.1f, 0.06f, side * -16f);
		}
		return pieces;
	}

	private void Remove(Skin skin)
	{
		foreach (Renderer renderer in skin.Hidden)
		{
			if (renderer != null)
			{
				renderer.enabled = true;
			}
		}
		Destroy(skin.Figure);
	}

	private static void Destroy(Figure figure)
	{
		if (figure?.Root != null)
		{
			Object.Destroy(figure.Root);
		}
	}

	/// <summary>Removes every vision and gives enemies their own look back.</summary>
	internal void Clear()
	{
		foreach (Skin skin in _skins)
		{
			Remove(skin);
		}
		_skins.Clear();
		foreach (Figure figure in _figures)
		{
			Destroy(figure);
		}
		_figures.Clear();
		_seenEnemies.Clear();
		_blockCount = 0;
		_blockHasSkin = false;
		_active = false;
	}

	internal void Shutdown()
	{
		Clear();
		foreach (Mesh mesh in _ownedMeshes)
		{
			Object.Destroy(mesh);
		}
		_ownedMeshes.Clear();
		foreach (Material material in new[] { _dark, _red, _cyan, _eye, _smoke })
		{
			if (material != null)
			{
				Object.Destroy(material);
			}
		}
		_dark = null;
		_red = null;
		_cyan = null;
		_eye = null;
		_smoke = null;
		_cube = null;
		_quad = null;
		_template = null;
		_templateIsReal = false;
	}
}
