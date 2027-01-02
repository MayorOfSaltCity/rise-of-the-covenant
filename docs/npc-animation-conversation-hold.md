# NPC animation and player conversation hold

Presented NPCs keep their Animator enabled and their transforms animated at every graphics tier. Regional simulation budgets can still reduce auxiliary IK and facial work; they no longer disable the base Animator. Population presentation and the animation driver's cached-graph path reassert that policy when a body becomes visible or a quality change leaves it disabled.

An accepted player conversation owns NPC locomotion until the player selects **Dismiss**, presses Escape, or leaves the dialogue idle for **45 real seconds**. Dialogue activity and completed replies reset the timer. Time spent waiting for reply generation does not consume the player's idle allowance. Incapacitation, unavailable participants and leaving gameplay still close the interaction through the normal lifecycle.

Accepting an NPC-initiated invitation transfers ownership away from the approach controller without releasing PopulationLife's conversation hold. Pending, unaccepted approaches also use a real-time 45-second deadline instead of accelerated world time. Routine, needs and combat movement cannot take over a confirmed conversation's movement hold.

Short personality/turn-count budgets are assessed at the start of an exchange; they no longer evict a resident during an accepted conversation. A refusal, generated silence or balanced disagreement can end what the NPC has to say while leaving the resident waiting. Temporary line-of-sight obstruction from another resident no longer closes the panel or discards an otherwise valid response. New encounters still require the normal proximity and visibility checks.

These are runtime behavior changes. They require no terrain, population or material rebuild.
