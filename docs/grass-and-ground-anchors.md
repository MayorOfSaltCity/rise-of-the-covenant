# Grass and ground anchor repair

In GameWorld, run **Covenant > World > Repair Grass and Ground Anchors**, then save the scene.

The grass layer previously selected the imported `grass_ground` scan, whose albedo is predominantly dry brown. Inspection of its packed RGB showed the same colours as the original image: mean RGB approximately (110, 96, 62). The terrain texture packing was retaining the image correctly. The grass assignment now uses the greener indexed `leafy_grass` set, with its matching normal, height and roughness maps. Forest grass retains the same indexed set. Packing is shared when both layer assignments use the same source set.

The combined repair applies those two grass layers through the HD material workflow, refreshes weather/height bindings, and raises buried population bodies and the main camera to the current terrain. **Refresh Spawn and Camera Heights** provides the anchor update independently. Existing grass paint weights, coastline heights and the inland elevation snapshot remain in place.

The settlement refit previously resnapped only objects with authored CharacterController or NavMeshAgent components. Iren's authored population body gains its controller at runtime, so it was omitted. The refit now also includes PopulationMember bodies and updates the main camera before saving.

At runtime, Iren's initial position is resolved against the current terrain before save registration. Restored player positions below the terrain are raised as well. Placement accounts for the CharacterController capsule bottom and preserves higher positions. The menu vista resamples its hillside anchor, places Iren safely, and gives its camera at least 2.2 m clearance at the actual camera coordinates. Leaving the menu also restores terrain-safe camera and character positions.

The source repair introduces no further inland lift. Its application command updates the existing scene and shared grass layers without rerunning settlement generation.
