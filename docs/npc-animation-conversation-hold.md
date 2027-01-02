# NPC animation and player conversation hold

Presented NPCs keep their Animator enabled and their transforms animated at every graphics tier. The legacy AnimationBudget component no longer implements IRegionalSimulation, so regional distance/quality scheduling cannot reduce its animation, IK or facial updates. Its serialized component identity and callable entry point remain compatible with existing prefabs, but only enable full animation. Population presentation and the animation driver's cached-graph path reassert the enabled/AlwaysAnimate/Normal policy.

Population animation graphs use Unity's automatic GameTime update, rather than manual pose evaluation from the AI update loop. Unity advances and evaluates the pose each game frame; NPC updates supply blend weights and activity choices. There is no separate quality-dependent animation sampling rate or frame skipping. Animation follows normal scaled game time, including pause. Hidden/evicted bodies still use the existing presentation lifecycle. Iren switches to idle blending outside movement modes, so returning to the menu does not leave the automatically running graph in its last walking blend.

An accepted player conversation owns NPC locomotion until the player selects **Dismiss**, presses Escape, or leaves the dialogue idle for **45 real seconds**. Dialogue activity and completed replies reset the timer. Time spent waiting for reply generation does not consume the player's idle allowance. Incapacitation, unavailable participants and leaving gameplay still close the interaction through the normal lifecycle.

Accepting an NPC-initiated invitation transfers ownership away from the approach controller without releasing PopulationLife's conversation hold. Pending, unaccepted approaches also use a real-time 45-second deadline instead of accelerated world time. Routine, needs and combat movement cannot take over a confirmed conversation's movement hold.

Short personality/turn-count budgets are assessed at the start of an exchange; they no longer evict a resident during an accepted conversation. A refusal, generated silence or balanced disagreement can end what the NPC has to say while leaving the resident waiting. Temporary line-of-sight obstruction from another resident no longer closes the panel or discards an otherwise valid response. New encounters still require the normal proximity and visibility checks.

These are runtime behavior changes. They require no terrain, population or material rebuild.
