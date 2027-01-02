# Substantial inland elevation pass

The HD terrain material upgrade does not change TerrainData elevation. Inspection of the saved GameWorld terrain found sea level at 18 m, with the regional point (640, 1250) at approximately 46.9 m and inland low samples around 21.3 m. The existing paint rule assigns sand by absolute height near sea level, including inland valleys. The requested elevation change is an intentional landscape revision, rather than recovery of height lost during the HD material upgrade.

## Apply to the existing world

Save GameWorld, then select **Covenant > World > Raise Inland Terrain (Preserve Coast)**. Its confirmation reports the number of changing regional samples and maximum elevation change before applying them.

The pass raises inland lowlands by up to **24 m**. It preserves existing local relief instead of replacing the interior with a flat elevation floor. The first 100 m from the ocean remains unchanged, with a smooth transition to full inland lift at 400 m. Coast distance is measured in world metres from boundary-connected ocean using a Euclidean distance field, across the full regional grid rather than separately per tile.

The existing river strip establishes the channel protection mask. The wetted strip and an 8 m margin remain fixed; banks rise smoothly over the next 150 m. Bridges, watermills, piers and ships have additional protection measured from their renderer bounds, so their contact areas and approaches do not receive the full uplift. Water surfaces are never moved.

The lift fades above 60 m and reaches zero at 110 m. The authored crater is also protected within 160 m of (600, 1624), with a transition to normal treatment at 230 m. Near-water elevations below 18.75 m stay unchanged and the dry-land contribution blends in up to 22 m.

The command supplies the adjusted regional heights to **Refit Settlements to Landscape**. That existing workflow retains building identities, horizontal positions and yaw; updates vertical placement, foundations, routes, terrain colliders, dressing and population spawn heights; repaints natural surfaces; regenerates forests; and refreshes depression/weather/height-map bindings. It does not call Assemble World or recreate settlements. Its normal footprint-retention rules still apply around unsuitable coastal or channel plots.

## Repetition and restoration

The first application captures the unraised regional height grid in `Assets/World/InlandElevation/original-regional.bytes`. Subsequent applications calculate from that same original grid, so the lift does not accumulate. After a successful refit, `last-applied-regional.bytes` records the actual persisted regional grid. The command refuses to replace unrelated later elevation changes that disagree with this record by more than 2 cm.

**Covenant > World > Restore Inland Elevation Baseline** returns to the captured heights through the same refit workflow. It is an elevation restoration, not a rollback of unrelated later scene edits.

Recovery copies are written under `Logs/InlandElevation/<timestamp>/`, mirroring the original paths for GameWorld, active TerrainData, regional baselines/street networks, depression masks, terrain weather materials and the previous inland snapshot/state. The existing refit also makes its own recovery copy. An interrupted operation is recorded as incomplete and blocks another elevation pass until recovery; restore the affected scene/data/state with Unity closed before retrying. If the first operation failed, the original recovery directory has no prior `Assets/World/InlandElevation` folder: retain its newly captured original grid elsewhere for reference, then remove the incomplete new state folder when restoring the pre-operation world.

Original R16 source files are not regenerated. Later ordinary settlement refits use the raised saved regional baseline, retaining the inland revision. A newly assembled world starts from its normal canonical source and can receive this pass separately.

## Source review

The change is isolated to the new editor command and a regional-height handoff immediately before the existing refit's building placement. The coast and river masks are evaluated on one shared 2 m regional grid, preserving cross-tile sample identity before the existing high-resolution terrain pass runs. Saved TerrainData, scene geometry and materials change only when the menu command is applied.
