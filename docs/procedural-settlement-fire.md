# Procedural settlement fire

The existing Trivium World presentation installs these effects automatically when the world starts. No prefab rebuild, texture import, asset-store dependency or NPC/economy change is required.

- Existing generated materials named `fire` identify the authored fuel beds (including braziers, hearth furnishings, forge stalls, furnaces and beacon flames). Nearby readable triangle submeshes supply local positions and dimensions; disconnected fires in one mesh remain separate.
- A shared vertical-billboard flame system uses a runtime-created, tileable two-channel noise texture for turbulent, tapered hot flame tongues. Separate shared systems emit sparks and outdoor wisps. Existing forge chimney smoke and embers remain in place; indoor hearths do not spawn room-filling smoke.
- Near fire submeshes become transparent only while selected; the original materials are restored when out of range or when the presentation component is disabled. No geometry, collider, terrain, prefab or generated material asset is rewritten. Unreadable or mismatched meshes retain the original emissive fire.
- The existing adaptive quality tier caps nearby source count at 3/7/12 (low/balanced/high), with particle budgets of 108/252/432 flames, 24/56/96 sparks and 0/24/48 smoke. One/two/three nearest point lights flicker without expensive realtime shadows.
- This is a visual effect, not a fuel/ignition, damage or fire-spread simulation. Volcanic plume and candle-glass systems are unchanged.

The effect lives in the existing Weathering assembly: `WorldLivedIn.Fire.cs` and `Resources/CovenantFire.shader`. All temperatures, lifetimes and source rates are presentation parameters; no external animation or flipbook is needed.
