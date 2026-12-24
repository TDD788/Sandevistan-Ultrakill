# Diagnostic and release scripts

## inspect_afterimage_assets.py

Reads the installed ULTRAKILL bundles with UnityPy and prints the transforms,
parent, local scale and root bone of the third-person revolver, arm and V1
model. It was used to inspect the nested hierarchy relevant to afterimages;
it does not establish current in-game visual correctness.

Reproduce from the package root:

```bash
python3 -m venv Scripts/.venv
Scripts/.venv/bin/pip install UnityPy
Scripts/.venv/bin/python Scripts/inspect_afterimage_assets.py
```

The virtual environment is diagnostic-only and is not required by the mod,
`build.sh`, or `package.sh`.

## validate_release.py

Uses only the Python standard library and repository text/assets; it does not
need proprietary DLLs. From the repository root:

```bash
python3 Scripts/validate_release.py
```

This checks the 3.2.2 plugin/manifest versions, the
`com.sadevgod.sandevistan` GUID and configuration template, all BepInEx bindings
against the template, Thorn registration and synchronization maps, in-game
slider ranges, required documents, and the four external WAV assets.

`package.sh` invokes this validator before building and again with `--zip`
after packaging. To validate an existing ZIP directly:

```bash
python3 Scripts/validate_release.py --zip out/Sandevistan-3.2.2.zip
```

ZIP validation requires exactly the documented DLL/audio/document layout,
verifies CRCs, and rejects PDB, `.deps.json`, `.cfg`, duplicate, missing, or
unexpected files. No configuration migration is automated by this script.
