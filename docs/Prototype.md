# Prototype acceptance checks

Run in the Unity editor after importing the project and creating the prototype scene. These checks have not been executed yet.

- Move Iren around the settlement, turn with movement, and verify walls block the controller.
- Approach the mount, press M, and ride at increased ground speed. Space must not lift the mount. Dismount on clear ground; confirm normal foot movement is restored.
- Approach the cave on foot. Jump between its three raised ledges and collect the ledger with E on the final ledge.
- Speak to Mara and Tovan before and after discovery. Select 1 or 2 once for each NPC, and return later to confirm their differing replies and trust are retained during the session.
- Encounter the street thug, face it and use F to strike. Its attacks must reduce Iren's health. Check that fighting in the settlement increments the disturbance counter.
- Encounter the road bandit and wild beast. Verify the same combat interaction and that wilderness combat does not increment the settlement counter.
- Confirm walls prevent attacks through solid geometry; verify defeated enemies stop moving and attacking.
- Allow Iren to be defeated and restart using R.

## Deliberate prototype boundaries

No aerial mounting or flight controls. No final combat style, combat animations, loot, finished terrain, full navigation/pathfinding, persistent saves, or guards/justice simulation. The camera and tuning are provisional; all characters and geometry are placeholders. The local NPC decisions demonstrate memory; the eventual narrative choice model remains to be designed with the game story.
