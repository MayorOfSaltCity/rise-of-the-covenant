# Procedural settlement fire

The existing Trivium World presentation installs these effects automatically. No prefab rebuild, texture import, asset-store dependency or NPC/economy change is required.

- Existing generated materials named `fire` identify authored fuel beds. Nearby readable triangle submeshes supply local positions and dimensions; disconnected fires in one mesh remain separate.
- The primary flame is a bounded ray-marched three-dimensional combustion field. A pooled proxy box samples a runtime-created tileable RGB 3D noise texture, advects turbulence upward, bends with wind and integrates emission/transmittance along the viewing ray. The field remains in world space and uses the camera's opaque depth to stop at surfaces. Its root is wider, its upper tongues irregular and its emission less clipped than the original particle-card effect.
- Shared particle systems provide small rising sparks and outdoor wisps. On hardware without supported volume/depth textures or on an orthographic camera, shared broader and dimmer flame particles provide a fallback. Existing forge chimney smoke and embers remain in place; indoor hearths do not spawn room-filling smoke.
- Nearby fire submeshes become transparent only while selected; their original materials are restored farther away or when presentation is disabled. No authored geometry, collider, terrain, prefab or generated material asset is rewritten. Unreadable or mismatched meshes retain original fire.
- Adaptive source caps are 3/7/12 (low/balanced/high), with 14/20/28 ray steps, 24/56/96 sparks, 0/24/48 smoke and 1/2/3 flickering point lights without realtime shadows. The flame-particle fallback has a budget of 108/252/432. The depth texture is enabled for the perspective gameplay camera when using the volume.
- Presentation only; no fuel, damage or fire-spread simulation. Volcanic plume and candle-glass systems are unchanged.

Implementation: `WorldLivedIn.Fire.cs`, `WorldLivedIn.FireVolume.cs`, `Resources/CovenantFireVolume.shader` and the existing particle shader `Resources/CovenantFire.shader`.
