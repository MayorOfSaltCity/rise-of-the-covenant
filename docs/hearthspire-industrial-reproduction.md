# Hearthspire industrial reproduction

Source: `Assets/Scenes/GameWorld.unity` (blob `32511d3ba76ea4f5b58ef2c86e9267a4e177fdcf`). The survey decoded the generated prefab mesh triangle surfaces and material bindings, counted actual scene instances, and mapped each material to a balanced game unit (not real mass/volume). 279 structures, 27 archetypes, plus a separate infrastructure order for the authored streets. Existing buildings and canon sites are not relocated or replaced by a vendor asset.

## Whole-city bill

| Finished material | Units |
|---|---:|
| Masonry | 8973 |
| Marble | 106 |
| Bronze | 168 |
| Timber | 5786 |
| Iron | 270 |
| Glass | 1600 |
| Gilt | 6 |
| Slate | 4006 |
| Cloth | 191 |
| Brick | 13 |
| Mortar | 2276 |
| CeramicTile | 4 |
| Total | 23399 |

| Raw materials | Units |
|---|---:|
| RoughStone | 13488 |
| RawMarble | 144 |
| CopperOre | 168 |
| TinOre | 42 |
| Logs | 3426 |
| Ore | 540 |
| Sand | 1608 |
| GoldOre | 8 |
| RawSlate | 4008 |
| Fiber | 256 |
| Clay | 36 |
| Water | 768 |

Baseline recipe labour: 17096 hours at novice effort and ideal workshop condition; excludes maintenance, freight, waiting, free-will breaks, construction labour, food, and replenishment. No assumption that those hours can be executed simultaneously. The pavement order is an upper-bound estimate from authored city road rectangles and plaza (18,932 m² before intersections), not measured terrain triangles.

## Runtime

- Hearthspire's existing mesh instances are registered as embodied capital with persistent condition, one active materials requisition, reserved goods and labour. Ordinary wear is driven by simulated days; actual destroyed structures need their complete original bill. Paving is a separate accounting asset; the terrain paint is not dynamically erased.
- Field harvest and timber regrowth use coarse 90/365-day cohorts; fishing and well replenishment use daily capacity. Mineral seams are finite. Resource assignments are balance assumptions at existing mine heads, not geological surveys. Initial mineral capacity is sized against the full reproduction bill plus headroom (6,000 iron ore units allow the additional iron consumed by workshop maintenance); timber/crops must replenish.
- Actual forge stalls, workshops, mine heads, fields, wells and docks host the production chains. Some inputs are produced by purpose-specific lanes at a shared anchor rather than by new physical machines. Existing road connectivity limits shipments. NPCs are allocated through the roster and free-will system; construction, hauling and industry share labour. Per-town warehouse stores are finite.
- Every living roster resident consumes food and water in simulated days; shortages and slag disposal are persisted. Opening rations are explicit, finite. No external wall clock. This is a resource economy, not yet a private monetary marketplace.
- New facility and stock fields migrate the previous industry snapshot, preserving previously extracted resources and in-flight cargo. The original authored city's initial capital is grandfathered rather than requiring players to build it again.

## Verify

Open GameWorld in Play mode. On the PopulationStreamer component, run `Industry/Report Hearthspire capital` to inspect the actual register, stores, stations, cargo and shortages. To test reproduction, run `Industry/Commission complete Hearthspire reproduction` once; it commissions 280 capital orders without removing existing meshes or resetting the population. Actual production, shipment and on-site work must complete each order. Save/load retains the pending orders.

Run EditMode tests for Covenant.Industry.Tests, including HearthspireEconomyTests. The independent recipe audit checks materials and baseline hours for the complete bill. It is NOT an end-to-end world throughput proof. Verify sustained food supply, staff availability, navigation, transport throughput, resource renewal, factory repairs, and completion under the live world clock before calling the reproduction scenario validated.

## Remaining boundaries

No private prices or wages, cart geometry, new industrial machine geometry, visual terrain wear, or new population growth is implied. Food and water are municipal rations; population limits and routes can still stall supply, which should appear in the ledger rather than spawning missing goods. The existing repair scene geometry is reused, not converted to destruction animation.
