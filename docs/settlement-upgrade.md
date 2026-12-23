# Additive settlement / atmosphere upgrade

This branch keeps the authored civilisation hierarchy, settlement coordinates, roads, population, quests and terrain intact. **Do not run Assemble World** as part of this upgrade. Existing Generated house and landmark geometry remains in place.

## Assets and pipeline

The project uses the Built-in pipeline. The placement tool uses the verified `Assets/Realistic Tree/Prefabs/Standard` tree variants, and creates persistent Standard-material copies from the existing Medieval Props Pack 01 URP textures in `Assets/World/DressingMaterials`. Source vendor assets are not modified. The medieval environment pack currently contains demo scene material rather than a complete, independently usable building prefab catalogue; therefore it is not used to replace canon architecture.

## Apply and verify (Windows)
Close Unity and ensure the imported licensed packs are present, including the existing UMA and garments.

```powershell
.\scripts\Upgrade-Settlements.ps1
```

Or open the project and choose **Covenant > World > Upgrade Existing Settlements**. This adds a deterministic generated root beneath each existing settlement. Rerunning replaces only this generated root, not authored buildings. Props are placed near homes/workplaces; trees are selected by existing civilisation, on dry grassy ground away from buildings and painted roads. The placement uses world colliders and conservative footprint tests; the navigation builder collects new obstacles automatically. Vendor per-tree particle emitters are disabled.

The atmosphere uses shared camera-local particle systems: variable wind and turbulence for leaves, sand and dust, with separate smoke and embers attached to actual forge/furnace landmarks. Heavy airborne debris remains High-only. Forge smoke and embers are capped by Balanced/High tiers; Low has static wear and litter only. This is presentation, not world-simulation time.

The PowerShell gate backs up the scene under ignored Logs, requires the actual editor version, runs the settlement validator and weathering Edit Mode/Play Mode tests, and fails on missing receipts, missing tests or shader/C# errors. Use `-VerifyOnly` to validate an already upgraded scene. Neither the editor tool nor the script pushes anything. Review actual lighting, material rendering, prop clearance, walking routes and particle densities in Unity before staging the saved scene and generated material assets.
