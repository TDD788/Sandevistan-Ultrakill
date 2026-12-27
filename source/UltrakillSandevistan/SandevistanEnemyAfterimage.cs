using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace UltrakillSandevistan;

/// <summary>
/// Shared player-trail settings consumed by enemy afterimages. The plugin owns
/// configuration binding and publishes changes through Configure.
/// </summary>
internal sealed class SandevistanTrailSettings
{
    internal bool Enabled = true;
    internal float SampleInterval = 0.03f;
    internal float Lifetime = 1.2f;
    internal float Spacing = 0.2f;
    internal float Opacity = 0.9f;
    internal float Intensity = 1.6f;
    internal float FadeExponent = 2f;
    internal float FadeDistance = 30f;
    internal float Scale = 1f;
    internal Vector3 Offset = Vector3.zero;
    internal Quaternion Rotation = Quaternion.identity;
    internal int Quality = 2;
    internal int SnapshotCount = 96;
    internal Color[] Colors = new Color[6]
    {
        new Color(1f, 0.96f, 0.37f, 1f),
        new Color(0.24f, 1f, 0.43f, 1f),
        new Color(0.09f, 0.78f, 1f, 1f),
        new Color(0.71f, 0.29f, 1f, 1f),
        new Color(1f, 0f, 1f, 1f),
        new Color(0f, 1f, 1f, 1f)
    };
}

/// <summary>
/// Captures short-lived enemy pose snapshots without reading or modifying mesh
/// data on the CPU. Each instance owns one bounded snapshot pool and one material.
/// </summary>
internal sealed class SandevistanEnemyAfterimage
{
    private const int AfterimageLayer = 2;

    private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");

    internal static SandevistanTrailSettings Current = new SandevistanTrailSettings();

    internal static void Configure(SandevistanTrailSettings settings)
    {
        if (settings != null)
        {
            Current = settings;
        }
    }

    private sealed class SourcePart
    {
        internal Renderer Renderer;
        internal Transform SourceTransform;
        internal SkinnedMeshRenderer SkinnedRenderer;
        internal MeshFilter SourceMeshFilter;
    }

    private sealed class SnapshotPart
    {
        internal SourcePart Source;
        internal Transform SnapshotTransform;
        internal MeshFilter SnapshotMeshFilter;
        internal MeshRenderer SnapshotRenderer;
        internal Mesh BakedMesh;
    }

    private sealed class Snapshot
    {
        internal GameObject Root;
        internal readonly List<SnapshotPart> Parts = new List<SnapshotPart>();
        internal readonly MaterialPropertyBlock PropertyBlock = new MaterialPropertyBlock();
        internal float SpawnedAt;
        internal float Lifetime;
    }

    private readonly List<SourcePart> _sourceParts = new List<SourcePart>();
    private readonly List<Snapshot> _activeSnapshots = new List<Snapshot>();
    private readonly Stack<Snapshot> _snapshotPool = new Stack<Snapshot>();
    private readonly List<Renderer> _rendererScanBuffer = new List<Renderer>();
    private readonly List<Material> _deadMaterialKeys = new List<Material>();
    private static Camera[] _cameraBuffer = new Camera[8];
    private static readonly Plane[] PlaneBuffer = new Plane[6];

    private Transform _enemyRoot;
    private Material _defaultMaterial;
    private readonly Dictionary<Material, Material> _materialCache = new Dictionary<Material, Material>();
    private Vector3 _lastEnemyPosition;
    private float _nextSampleTime;
    private bool _hasLastEnemyPosition;
    private bool _renderersDiscovered;
    private float _lastRendererScanTime;
    private const float RendererScanInterval = 1f;
    private bool _initialized;
    private bool _destroyed;

    internal void Initialize(Transform enemyRoot)
    {
        if (_destroyed || _initialized || enemyRoot == null)
        {
            return;
        }

        _enemyRoot = enemyRoot;
        _nextSampleTime = 0f;
        _initialized = true;
    }

    internal void Tick()
    {
        if (_destroyed || !_initialized || Time.timeScale <= 0.0001f)
        {
            return;
        }

        SandevistanTrailSettings settings = Current;
        float now = Time.unscaledTime;
        if (!SandevistanPlugin.IsActive || !settings.Enabled)
        {
            Clear();
            return;
        }

        UpdateSnapshots(now, settings);

        if (_enemyRoot == null)
        {
            Clear();
            return;
        }

        if (!_renderersDiscovered)
        {
            DiscoverRenderers();
        }
        else if (Time.unscaledTime - _lastRendererScanTime >= RendererScanInterval &&
            RendererSetChanged())
        {
            // Only rebuild when something really changed; rebuilding every second
            // threw away the pooled meshes and caused allocation spikes.
            RediscoverRenderers();
        }

        if (!_enemyRoot.gameObject.activeInHierarchy)
        {
            Clear();
            return;
        }

        float sampleInterval = Mathf.Max(
            0.05f,
            settings.SampleInterval * QualityIntervalScale(settings.Quality));
        Vector3 currentPosition = _enemyRoot.position;
        if (!_hasLastEnemyPosition)
        {
            _lastEnemyPosition = currentPosition;
            _hasLastEnemyPosition = true;
            _nextSampleTime = now + sampleInterval;
            return;
        }

        float distance = (currentPosition - _lastEnemyPosition).magnitude;
        float spacing = Mathf.Max(0f, settings.Spacing);
        if (distance <= 0f || distance < spacing ||
            now < _nextSampleTime || !AnySourceRendererVisible())
        {
            return;
        }

        _nextSampleTime = now + sampleInterval;
        CaptureSnapshot(now, settings);
    }

    internal void Clear()
    {
        for (int i = _activeSnapshots.Count - 1; i >= 0; i--)
        {
            RecycleOrDestroy(_activeSnapshots[i]);
        }

        _activeSnapshots.Clear();
        _hasLastEnemyPosition = false;
        _nextSampleTime = 0f;
    }

    internal void Destroy()
    {
        if (_destroyed)
        {
            return;
        }

        _destroyed = true;
        Clear();

        foreach (Snapshot snapshot in _snapshotPool)
        {
            DestroySnapshot(snapshot);
        }

        _snapshotPool.Clear();
        _sourceParts.Clear();
        _enemyRoot = null;

        foreach (Material material in _materialCache.Values)
        {
            if (material != null)
            {
                Object.Destroy(material);
            }
        }
        _materialCache.Clear();
        if (_defaultMaterial != null)
        {
            Object.Destroy(_defaultMaterial);
            _defaultMaterial = null;
        }
    }

    private void DiscoverRenderers()
    {
        _renderersDiscovered = true;
        _lastRendererScanTime = Time.unscaledTime;

        foreach (Renderer renderer in _enemyRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
            {
                continue;
            }

            SkinnedMeshRenderer skinnedRenderer = renderer as SkinnedMeshRenderer;
            if (skinnedRenderer != null)
            {
                if (skinnedRenderer.sharedMesh != null)
                {
                    _sourceParts.Add(new SourcePart
                    {
                        Renderer = renderer,
                        SourceTransform = renderer.transform,
                        SkinnedRenderer = skinnedRenderer
                    });
                }
                continue;
            }

            if (!(renderer is MeshRenderer))
            {
                continue;
            }

            MeshFilter meshFilter = renderer.GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null)
            {
                continue;
            }

            _sourceParts.Add(new SourcePart
            {
                Renderer = renderer,
                SourceTransform = renderer.transform,
                SourceMeshFilter = meshFilter
            });
        }
    }

    private bool RendererSetChanged()
    {
        _lastRendererScanTime = Time.unscaledTime;
        _rendererScanBuffer.Clear();
        _enemyRoot.GetComponentsInChildren(true, _rendererScanBuffer);
        int index = 0;
        for (int i = 0; i < _rendererScanBuffer.Count; i++)
        {
            Renderer renderer = _rendererScanBuffer[i];
            bool usable = renderer is SkinnedMeshRenderer skinned
                ? skinned.sharedMesh != null
                : renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null;
            if (!usable)
            {
                continue;
            }
            if (index >= _sourceParts.Count || _sourceParts[index].Renderer != renderer)
            {
                return true;
            }
            index++;
        }
        return index != _sourceParts.Count;
    }

    private void RediscoverRenderers()
    {
        // Visible echoes were built from the old set too: retire them first.
        Clear();
        // Drop pooled snapshots built from the old renderer set so new parts are
        // captured on the next sample.
        foreach (Snapshot snapshot in _snapshotPool)
        {
            DestroySnapshot(snapshot);
        }
        _snapshotPool.Clear();
        _deadMaterialKeys.Clear();
        foreach (KeyValuePair<Material, Material> kv in _materialCache)
        {
            if (kv.Key == null)
            {
                if (kv.Value != null)
                {
                    Object.Destroy(kv.Value);
                }
                _deadMaterialKeys.Add(kv.Key);
            }
        }
        for (int i = 0; i < _deadMaterialKeys.Count; i++)
        {
            _materialCache.Remove(_deadMaterialKeys[i]);
        }
        _deadMaterialKeys.Clear();
        _sourceParts.Clear();
        _renderersDiscovered = false;
        DiscoverRenderers();
    }

    private bool AnySourceRendererVisible()
    {
        int cameraCount = -1;
        for (int i = 0; i < _sourceParts.Count; i++)
        {
            SourcePart source = _sourceParts[i];
            if (source.Renderer == null || !source.Renderer.enabled ||
                !source.Renderer.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (source.Renderer.isVisible)
            {
                return true;
            }

            if (cameraCount < 0)
            {
                int needed = Camera.allCamerasCount;
                if (needed == 0)
                {
                    return true;
                }
                if (_cameraBuffer.Length < needed)
                {
                    _cameraBuffer = new Camera[needed];
                }
                cameraCount = Camera.GetAllCameras(_cameraBuffer);
            }

            Bounds bounds = source.Renderer.bounds;
            for (int c = 0; c < cameraCount; c++)
            {
                Camera camera = _cameraBuffer[c];
                if (camera == null || !camera.enabled)
                {
                    continue;
                }
                GeometryUtility.CalculateFrustumPlanes(camera, PlaneBuffer);
                if (GeometryUtility.TestPlanesAABB(PlaneBuffer, bounds))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void CaptureSnapshot(float now, SandevistanTrailSettings settings)
    {
        if (_sourceParts.Count == 0 || !EnsureDefaultMaterial())
        {
            return;
        }

        Snapshot snapshot = AcquireSnapshot(settings);
        if (snapshot == null)
        {
            return;
        }

        Quaternion enemyRotation = _enemyRoot.rotation;
        Vector3 basePosition = _enemyRoot.position + enemyRotation * settings.Offset;
        Quaternion baseRotation = enemyRotation * settings.Rotation;
        Quaternion inverseBaseRotation = Quaternion.Inverse(baseRotation);
        snapshot.Root.transform.SetPositionAndRotation(basePosition, baseRotation);
        // The root is unparented: only the user's scale is applied, never the enemy root's scale.
        snapshot.Root.transform.localScale = Vector3.one * Mathf.Clamp(settings.Scale, 0.1f, 3f);

        int capturedParts = 0;
        foreach (SnapshotPart part in snapshot.Parts)
        {
            if (CapturePart(part, basePosition, inverseBaseRotation))
            {
                capturedParts++;
            }
        }

        if (capturedParts == 0)
        {
            RecycleOrDestroy(snapshot);
            return;
        }

        snapshot.SpawnedAt = now;
        snapshot.Lifetime = Mathf.Max(0.01f, settings.Lifetime);
        ApplySnapshotColor(snapshot, 0f, settings, PlayerCamera);
        snapshot.Root.SetActive(true);
        _activeSnapshots.Add(snapshot);
        _lastEnemyPosition = _enemyRoot.position;
        _hasLastEnemyPosition = true;
    }

    private static bool CapturePart(
        SnapshotPart part,
        Vector3 basePosition,
        Quaternion inverseBaseRotation)
    {
        SourcePart source = part.Source;
        if (source.Renderer == null || source.SourceTransform == null ||
            part.SnapshotRenderer == null || part.SnapshotTransform == null ||
            part.SnapshotMeshFilter == null)
        {
            DisablePart(part);
            return false;
        }

        if (!source.Renderer.enabled || !source.Renderer.gameObject.activeInHierarchy)
        {
            DisablePart(part);
            return false;
        }

        Transform sourceTransform = source.SourceTransform;
        if (source.SkinnedRenderer != null)
        {
            if (source.SkinnedRenderer.sharedMesh == null || part.BakedMesh == null)
            {
                DisablePart(part);
                return false;
            }

            // BakeMesh captures the current pose without exposing vertex or normal data.
            source.SkinnedRenderer.BakeMesh(part.BakedMesh, useScale: true);
            part.BakedMesh.RecalculateBounds();
        }
        else
        {
            if (source.SourceMeshFilter == null || source.SourceMeshFilter.sharedMesh == null)
            {
                DisablePart(part);
                return false;
            }

            // Static snapshots share the source asset; they never copy or edit it.
            part.SnapshotMeshFilter.sharedMesh = source.SourceMeshFilter.sharedMesh;
        }

        part.SnapshotTransform.localPosition = inverseBaseRotation *
            (sourceTransform.position - basePosition);
        part.SnapshotTransform.localRotation = inverseBaseRotation * sourceTransform.rotation;
        part.SnapshotTransform.localScale = source.SkinnedRenderer != null
            ? sourceTransform.parent != null ? sourceTransform.parent.lossyScale : Vector3.one
            : sourceTransform.lossyScale;
        part.SnapshotRenderer.enabled = true;
        return true;
    }

    private static void DisablePart(SnapshotPart part)
    {
        if (part.SnapshotRenderer != null)
        {
            part.SnapshotRenderer.enabled = false;
        }
    }

    private Snapshot AcquireSnapshot(SandevistanTrailSettings settings)
    {
        int quality = Mathf.Clamp(settings.Quality, 1, 4);
        float qualitySnapshotScale = quality == 1 ? 0.55f : quality == 3 ? 1.35f : quality == 4 ? 1.6f : 1f;
        float sampleInterval = Mathf.Max(
            0.05f,
            settings.SampleInterval * QualityIntervalScale(quality));
        int snapshotsForLifetime = Mathf.CeilToInt(
            Mathf.Max(0.01f, settings.Lifetime) / sampleInterval) + 1;
        int configuredSnapshots = Mathf.Clamp(
            Mathf.RoundToInt(settings.SnapshotCount * qualitySnapshotScale), 1, 64);
        // Keep enough snapshots to honor the configured lifetime, but cap each
        // enemy independently so its pool cannot grow without bound.
        int maxSnapshots = Mathf.Clamp(
            Mathf.Min(configuredSnapshots, snapshotsForLifetime), 4, 64);

        if (_activeSnapshots.Count >= maxSnapshots)
        {
            Snapshot oldest = _activeSnapshots[0];
            _activeSnapshots.RemoveAt(0);
            RecycleOrDestroy(oldest);
        }

        while (_snapshotPool.Count > 0)
        {
            Snapshot pooled = _snapshotPool.Pop();
            if (pooled != null && pooled.Root != null)
            {
                return pooled;
            }

            DestroySnapshot(pooled);
        }

        return CreateSnapshot();
    }

    private Snapshot CreateSnapshot()
    {
        Snapshot snapshot = new Snapshot
        {
            Root = new GameObject("SandevistanEnemyAfterimage")
        };
        snapshot.Root.layer = AfterimageLayer;
        snapshot.Root.transform.SetParent(null, false);
        snapshot.Root.SetActive(false);

        foreach (SourcePart source in _sourceParts)
        {
            if (source.Renderer == null || source.SourceTransform == null)
            {
                continue;
            }

            GameObject partObject = new GameObject(source.SourceTransform.name);
            partObject.layer = AfterimageLayer;
            partObject.transform.SetParent(snapshot.Root.transform, false);

            MeshFilter meshFilter = partObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = partObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshRenderer.enabled = false;
            AssignMaterial(meshRenderer, source.Renderer);

            SnapshotPart part = new SnapshotPart
            {
                Source = source,
                SnapshotTransform = partObject.transform,
                SnapshotMeshFilter = meshFilter,
                SnapshotRenderer = meshRenderer
            };

            if (source.SkinnedRenderer != null)
            {
                part.BakedMesh = new Mesh
                {
                    name = "SandevistanEnemyAfterimageMesh",
                    hideFlags = HideFlags.HideAndDontSave
                };
                meshFilter.sharedMesh = part.BakedMesh;
            }
            else if (source.SourceMeshFilter != null)
            {
                meshFilter.sharedMesh = source.SourceMeshFilter.sharedMesh;
            }

            snapshot.Parts.Add(part);
        }

        if (snapshot.Parts.Count > 0)
        {
            return snapshot;
        }

        Object.Destroy(snapshot.Root);
        return null;
    }

    private void AssignMaterial(MeshRenderer snapshotRenderer, Renderer sourceRenderer)
    {
        Material[] sourceMaterials = sourceRenderer.sharedMaterials;
        int materialCount = Mathf.Max(1, sourceMaterials.Length);
        Material[] materials = new Material[materialCount];
        for (int i = 0; i < materials.Length; i++)
        {
            Material sourceMaterial = i < sourceMaterials.Length ? sourceMaterials[i] : null;
            materials[i] = GetSnapshotMaterial(sourceMaterial);
        }

        snapshotRenderer.sharedMaterials = materials;
    }

    private Material GetSnapshotMaterial(Material source)
    {
        if (source == null)
        {
            if (_defaultMaterial == null)
            {
                _defaultMaterial = CreateSnapshotMaterial(null);
            }
            return _defaultMaterial;
        }

        if (_materialCache.TryGetValue(source, out Material cached) && cached != null)
        {
            return cached;
        }

        Material created = CreateSnapshotMaterial(source);
        _materialCache[source] = created;
        return created;
    }

    private Material CreateSnapshotMaterial(Material source)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("UI/Default");
        }
        if (shader == null)
        {
            return null;
        }

        Material material = new Material(shader)
        {
            name = "SandevistanEnemyAfterimageMaterial",
            hideFlags = HideFlags.HideAndDontSave,
            renderQueue = 3000
        };
        if (source != null && source.mainTexture != null)
        {
            material.mainTexture = source.mainTexture;
        }
        return material;
    }

    private bool EnsureDefaultMaterial()
    {
        if (_defaultMaterial != null)
        {
            return true;
        }

        _defaultMaterial = CreateSnapshotMaterial(null);
        return _defaultMaterial != null;
    }

    // ULTRAKILL's camera is not tagged MainCamera, so Camera.main is usually null.
    private static Camera PlayerCamera =>
    	CameraController.Instance != null && CameraController.Instance.cam != null
    		? CameraController.Instance.cam
    		: Camera.main;

    private void UpdateSnapshots(float now, SandevistanTrailSettings settings)
    {
        Camera camera = PlayerCamera;
        for (int i = _activeSnapshots.Count - 1; i >= 0; i--)
        {
            Snapshot snapshot = _activeSnapshots[i];
            if (snapshot == null || snapshot.Root == null)
            {
                _activeSnapshots.RemoveAt(i);
                DestroySnapshot(snapshot);
                continue;
            }

            float age = (now - snapshot.SpawnedAt) / snapshot.Lifetime;
            if (age >= 1f)
            {
                _activeSnapshots.RemoveAt(i);
                RecycleOrDestroy(snapshot);
                continue;
            }

            ApplySnapshotColor(snapshot, age, settings, camera);
        }
    }

    private static void ApplySnapshotColor(
        Snapshot snapshot,
        float age,
        SandevistanTrailSettings settings,
        Camera camera)
    {
        float clampedAge = Mathf.Clamp01(age);
        Color color = GetGradientColor(clampedAge, settings.Colors) *
            Mathf.Clamp(settings.Intensity, 0.5f, 3f);
        color.a = Mathf.Clamp01(settings.Opacity) * Mathf.Pow(
            1f - clampedAge,
            Mathf.Clamp(settings.FadeExponent, 0.5f, 4f));
        // Distance fade: echoes farther than FadeDistance disappear.
        // 0 disables distance fading (time-based fade only).
        float fadeDistance = Mathf.Clamp(settings.FadeDistance, 0f, 100f);
        if (fadeDistance > 0f && camera != null && snapshot.Root != null)
        {
            float dist = Vector3.Distance(camera.transform.position, snapshot.Root.transform.position);
            color.a *= Mathf.Clamp01(1f - dist / fadeDistance);
        }

        float birth = 1f - SandevistanFx.Smooth(clampedAge / 0.18f);
        float alpha = color.a;
        color = Color.Lerp(color, Color.white, birth * 0.35f);
        color.a = alpha;
        snapshot.Root.transform.localScale = Vector3.one *
            (Mathf.Clamp(settings.Scale, 0.1f, 3f) * Mathf.Lerp(1f, 0.94f, SandevistanFx.Smooth(clampedAge)));

        snapshot.PropertyBlock.Clear();
        snapshot.PropertyBlock.SetColor(ColorPropertyId, color);
        snapshot.PropertyBlock.SetColor(BaseColorPropertyId, color);

        foreach (SnapshotPart part in snapshot.Parts)
        {
            if (part.SnapshotRenderer != null)
            {
                part.SnapshotRenderer.SetPropertyBlock(snapshot.PropertyBlock);
            }
        }
    }

    private static Color GetGradientColor(float age, Color[] colors)
    {
        if (colors == null || colors.Length == 0)
        {
            return Color.white;
        }
        if (colors.Length < 6)
        {
            int idx = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(age) * (colors.Length - 1)), 0, colors.Length - 1);
            return colors[idx];
        }
        float segment = Mathf.Clamp01(age) * 5f;
        if (segment < 1f)
        {
            return Color.Lerp(colors[0], colors[1], segment);
        }
        if (segment < 2f)
        {
            return Color.Lerp(colors[1], colors[2], segment - 1f);
        }
        if (segment < 3f)
        {
            return Color.Lerp(colors[2], colors[3], segment - 2f);
        }
        if (segment < 4f)
        {
            return Color.Lerp(colors[3], colors[4], segment - 3f);
        }
        return Color.Lerp(colors[4], colors[5], segment - 4f);
    }

    private static float QualityIntervalScale(int quality)
    {
        int clampedQuality = Mathf.Clamp(quality, 1, 4);
        return clampedQuality == 1 ? 1.35f : clampedQuality == 4 ? 0.55f : clampedQuality == 3 ? 0.78f : 1f;
    }

    private void RecycleOrDestroy(Snapshot snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        if (snapshot.Root == null)
        {
            DestroySnapshot(snapshot);
            return;
        }

        snapshot.Root.SetActive(false);
        _snapshotPool.Push(snapshot);
    }

    private static void DestroySnapshot(Snapshot snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        foreach (SnapshotPart part in snapshot.Parts)
        {
            if (part.BakedMesh != null)
            {
                Object.Destroy(part.BakedMesh);
            }
        }

        if (snapshot.Root != null)
        {
            Object.Destroy(snapshot.Root);
        }
    }
}
