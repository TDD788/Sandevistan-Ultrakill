# Changelog

## 2.38.2 -- 2026-12-22

### Fixed

- Thunderstore CLI SubmitPackage NullReferenceException resolved by adding required thunderstore.toml project configuration.
- Validator TrackConfigEntry count updated from 43 to 45 to match actual plugin entries (new GlitchEffects and GlitchStrength settings).

### Changed

- Version bumped to 2.38.2 across manifest, plugin, validator, and Thunderstore config.
- thunderstore.toml added for proper CLI publishing workflow.
- Internal validator validate_release.py aligned with current codebase.

### Housekeeping

- Removed stale com.example.ultrakill.sandevistan.cfg legacy template reference from validator (already deleted from source).
- Build scripts (build.sh, build.ps1) and packaging (package.sh) kept stable.

---
[object Object]