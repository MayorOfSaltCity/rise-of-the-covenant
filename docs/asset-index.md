# Local asset index

Asset payloads live on Paul's local machine. Game source remains tracked. Preserve original .meta files locally. A fresh clone needs the local asset library; never regenerate authored terrain or scenes to fill missing content.

The previously tracked asset inventory records paths and sizes at removal. Blob IDs describe the previously committed version, which can differ from local edits. Blob IDs are not Unity GUIDs.

Removal affects future commits, not historical Git objects. Other machines must back up their assets before syncing tracked deletions and restore them afterward. Online agents must request relevant local serialized content or metadata when needed.

## Local-only imports

- [HD texture maps](asset-index/assets-040.md) (131 maps in 29 sets, with map roles, paths, Unity GUIDs and SHA-256 hashes). Imported locally into `Assets/World/Textures/HD/`; preserve image and metadata files together.
- [Realistic Terrain Textures Lite](asset-index/assets-039.md) (118 files, including the folder `.meta` file). Restore the directory and its `.meta` files separately on a fresh checkout.

## Previously tracked assets

- [assets-001.md](asset-index/assets-001.md) (200 files)
- [assets-002.md](asset-index/assets-002.md) (200 files)
- [assets-003.md](asset-index/assets-003.md) (200 files)
- [assets-004.md](asset-index/assets-004.md) (200 files)
- [assets-005.md](asset-index/assets-005.md) (200 files)
- [assets-006.md](asset-index/assets-006.md) (200 files)
- [assets-007.md](asset-index/assets-007.md) (200 files)
- [assets-008.md](asset-index/assets-008.md) (200 files)
- [assets-009.md](asset-index/assets-009.md) (200 files)
- [assets-010.md](asset-index/assets-010.md) (200 files)
- [assets-011.md](asset-index/assets-011.md) (200 files)
- [assets-012.md](asset-index/assets-012.md) (200 files)
- [assets-013.md](asset-index/assets-013.md) (200 files)
- [assets-014.md](asset-index/assets-014.md) (200 files)
- [assets-015.md](asset-index/assets-015.md) (200 files)
- [assets-016.md](asset-index/assets-016.md) (200 files)
- [assets-017.md](asset-index/assets-017.md) (200 files)
- [assets-018.md](asset-index/assets-018.md) (200 files)
- [assets-019.md](asset-index/assets-019.md) (200 files)
- [assets-020.md](asset-index/assets-020.md) (200 files)
- [assets-021.md](asset-index/assets-021.md) (200 files)
- [assets-022.md](asset-index/assets-022.md) (200 files)
- [assets-023.md](asset-index/assets-023.md) (200 files)
- [assets-024.md](asset-index/assets-024.md) (200 files)
- [assets-025.md](asset-index/assets-025.md) (200 files)
- [assets-026.md](asset-index/assets-026.md) (200 files)
- [assets-027.md](asset-index/assets-027.md) (200 files)
- [assets-028.md](asset-index/assets-028.md) (200 files)
- [assets-029.md](asset-index/assets-029.md) (200 files)
- [assets-030.md](asset-index/assets-030.md) (200 files)
- [assets-031.md](asset-index/assets-031.md) (200 files)
- [assets-032.md](asset-index/assets-032.md) (200 files)
- [assets-033.md](asset-index/assets-033.md) (200 files)
- [assets-034.md](asset-index/assets-034.md) (200 files)
- [assets-035.md](asset-index/assets-035.md) (200 files)
- [assets-036.md](asset-index/assets-036.md) (200 files)
- [assets-037.md](asset-index/assets-037.md) (200 files)
- [assets-038.md](asset-index/assets-038.md) (188 files)

## Earlier main-branch snapshot

The [main snapshot inventory](asset-index-main-snapshot.md) records assets tracked at `d6135f210469a650be5cfbec7d1f78326b04fa13`, including the Design images. Its original collection inventories remain alongside the later numbered inventories. These are historical snapshots, not instructions to restore asset payloads to Git.
