# NPC construction: first playable vertical slice

No Magic Pig asset dependencies. The runtime generates original, UV-mapped meshes from reusable, native-scale structural modules. Existing world materials are reused when available; fallback materials are generated from the Built-in pipeline Standard shader.

## First workshop
A 4.8 m square two-bay workshop uses a running-bond masonry foundation, entry steps, plank floor, timber/masonry wall bays, genuine open door and window openings, gables, visible rafters, overlapping roof courses and shutters. Five regional palettes choose existing stone, timber, infill and roof materials. Materials are not mutated. Meshes are grouped by surface per module. Physical walls and floors use separate bounded colliders; doors remain open.

## Autonomy and resources
Living ordinary Smiths, Repairers and Engineers can commission a workshop in their existing town. Survey sites must be inside the existing settlement's rendered envelope, on suitably level grass (or suitable volcanic ash in Ember settlements), clear of road layers, structures, collider footprints and other construction plots. No town or canon landmark is repositioned. If there is no suitable plot, no project is created.

The first release explicitly grants a one-time finite construction allocation per eligible town, equal to one workshop's bill of materials. It is saved and consumed module-by-module. Visual stakes and staged supplies mark the site. This is a baseline allocation, **not** mining, forestry, inventory transport or a functioning trade market. Each eligible town can produce one workshop in this slice. Additional plans, deliveries and construction contracts can extend the system without modifying the original scene.

Eligible workers only contribute during scheduled work hours and when FreeWill allows duty. Streamed-out workers contribute in the durable roster; streamed-in workers must be at a reachable site, with construction-oriented work animation. Project progress uses authoritative simulation hours, never system time, and evaluates each observed hour at most once. Loading an earlier save restores its structures and resources; older saves start without construction. Upon completion the actual contributing resident records a memory. The local navigation mesh is invalidated as structural colliders change.

## Verification
Pull the branch, close Unity and run the existing `Validate-GameMenus.ps1` to compile and run EditMode tests, including `Covenant.Construction.Tests`. The tests cover ordered construction, material consumption, partial progress across serialization and invalid progress. In GameWorld, allow world time to advance through several work shifts. Look for the log `NPC construction commissioned:` and survey stakes. Walk to a construction project to inspect the actual workers and later geometry. If no plot meets constraints, construction must not be forced. The Unity scene itself is not edited by the runtime feature.

Known follow-ups: local Unity execution/visual clearance, more blueprint topologies, per-civilisation architectural variation beyond the initial shared bay system, physical supply-chain integration and repair/demolition. No NPC is forced to change occupation.
