from pathlib import Path
import json
import UnityPy

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "ULTRAKILL/ULTRAKILL_Data/StreamingAssets/aa/StandaloneWindows64"
BUNDLES = [
    BASE / "campaign_scenes_level0-1.bundle",
    BASE / "assets_assets_assets/models.bundle",
]
NAMES = {
    "Revolver_Body",
    "Revolver_Cylinder",
    "RightArm",
    "v1_combined",
    "StandardRevolver_NewArm",
    "forearm.R",
    "v1_mdl",
}


def parse(obj):
    return obj.parse_as_object()


def go_name(go):
    return str(getattr(go, "m_Name", ""))


def transform_of(go):
    pointer = getattr(go, "m_Transform", None)
    return pointer.deref_parse_as_object() if pointer else None


def parent_name(transform):
    parent = getattr(transform, "m_Father", None)
    if not parent or getattr(parent, "m_PathID", 0) == 0:
        return "<root>"
    try:
        parent_transform = parent.deref_parse_as_object()
        parent_go = parent_transform.m_GameObject.deref_parse_as_object()
        return go_name(parent_go)
    except Exception:
        return "<unresolved>"


def vec(value):
    if value is None:
        return None
    return [
        round(float(getattr(value, axis, 0.0)), 6)
        for axis in ("x", "y", "z", "w")
        if hasattr(value, axis)
    ]


for bundle in BUNDLES:
    print(f"=== {bundle.name} ===")
    env = UnityPy.load(str(bundle))
    matches = []
    for obj in env.objects:
        if obj.type.name != "GameObject":
            continue
        try:
            go = parse(obj)
        except Exception:
            continue
        if go_name(go) in NAMES:
            matches.append((obj, go))
    for obj, go in matches:
        transform = transform_of(go)
        skinned = getattr(go, "m_SkinnedMeshRenderer", None)
        record = {
            "path_id": obj.path_id,
            "name": go_name(go),
            "active": bool(getattr(go, "m_IsActive", True)),
            "parent": parent_name(transform) if transform else None,
            "localPosition": vec(getattr(transform, "m_LocalPosition", None))
            if transform
            else None,
            "localRotation": vec(getattr(transform, "m_LocalRotation", None))
            if transform
            else None,
            "localScale": vec(getattr(transform, "m_LocalScale", None))
            if transform
            else None,
        }
        if skinned:
            renderer = skinned.deref_parse_as_object()
            root = getattr(renderer, "m_RootBone", None)
            record["rootBone"] = None
            if root and getattr(root, "m_PathID", 0) != 0:
                root_transform = root.deref_parse_as_object()
                root_go = root_transform.m_GameObject.deref_parse_as_object()
                record["rootBone"] = {
                    "name": go_name(root_go),
                    "localPosition": vec(
                        getattr(root_transform, "m_LocalPosition", None)
                    ),
                    "localRotation": vec(
                        getattr(root_transform, "m_LocalRotation", None)
                    ),
                    "localScale": vec(getattr(root_transform, "m_LocalScale", None)),
                }
            record["bones"] = len(getattr(renderer, "m_Bones", []) or [])
        print(json.dumps(record, ensure_ascii=False))
