# Unity import safety: original building library

The original buildings in `Assets/World/Generated/Buildings` are passive assets, not import-time generators. At the audited main commit c42d877 there were 76 building prefabs, each referencing its own mesh asset in both MeshFilter and MeshCollider, with no MonoBehaviour or nested prefab. The committed generated GUIDs were unique, all prefab references resolved, and all building material references resolved (including the separate CovenantBuildingWear shader). This does not inspect separately installed vendors or execute the Unity importer.

Changes:
- The third-party ToonShaderInstaller is no longer InitializeOnLoad. Toon Shader is already declared in Packages/manifest.json; Unity's normal package resolution owns it. A manually invoked check/install remains available, with explicit confirmation before installation.
- Automatic world opening waits for the editor to finish updating or compiling, once per session; no startup regeneration.
- Architectural kit survey reads the existing AssetDatabase without forcing a synchronous refresh. New study folders are created only when required. The full world assembly and prefab generation are explicit commands, guarded against running during an import or Play mode.
- The 76 committed building prefabs, meshes, materials, GUIDs, scene and gameplay systems are unchanged.

If import appears stuck:
1. Close Unity (if possible). From the repository root run `powershell -ExecutionPolicy Bypass -File .\scripts\Verify-PrefabLibrary.ps1`. This reads the entire local Assets metadata tree, checks for duplicate GUIDs, and verifies the generated prefab and material references. It never edits assets. Investigate any duplicates, especially copies of imported vendor packs; do not regenerate the original city to fix them.
2. Restart Unity, let its package resolution finish. Do not run the world assembler or import a duplicate vendor package during the refresh.
3. Once the editor is responsive, use Covenant > Architecture > Verify Generated Prefab Library (Read Only). It verifies actual imported mesh, collider, materials, LOD and lack of script/nested prefab components. The batch method is CovenantPrefabLibraryAudit.Verify.
4. If refresh still repeats, preserve the Editor.log and send its last 300 lines, including the first repeated import message. On Windows: `Get-Content "$env:LOCALAPPDATA\Unity\Editor\Editor.log" -Tail 300`. The offending importer may be in a local-only package, outside the committed source.

No cache deletion, GUID rewriting, vendor package removal, scene regeneration or runtime changes are required by this patch. A successful static check cannot guarantee a successful editor import; the Unity verification must run on a machine with the installed assets and appropriate Unity version.
