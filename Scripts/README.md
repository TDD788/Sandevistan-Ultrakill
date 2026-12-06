# Diagnostic scripts

## inspect_afterimage_assets.py

Reads the installed ULTRAKILL bundles with UnityPy and prints the transforms, parent, local scale and root bone of the third-person revolver, arm and V1 model. It was used to verify the nested hierarchy preserved by the afterimage implementation.

Reproduce from the package root:

```bash
python3 -m venv Scripts/.venv
Scripts/.venv/bin/pip install UnityPy
Scripts/.venv/bin/python Scripts/inspect_afterimage_assets.py
```

The virtual environment is diagnostic-only and is not required by the mod or by `build.sh`.
