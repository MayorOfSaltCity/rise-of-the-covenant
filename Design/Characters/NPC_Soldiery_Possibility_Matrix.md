# Soldiery possibility matrix — Rise of the Covenant

## Initial world density (2 active uniformed personnel : 1 civilian resident)

Civilian means every living non-serving resident, including named civilian characters, workers, unemployed residents and former service personnel. Iren (the player), non-resident bandits and unrelated travellers are excluded. A guard's outfit or former service biography does not make them an active guard. These numbers are derived from the 220 PopulationMember objects in the existing GameWorld scene and its character sheets, not from speculative city sizes.

| Settlement | Civilian residents | Existing active service | Initial target | Add | Initial total |
|---|---:|---:|---:|---:|---:|
| C01 Hearthspire (city watch) | 32 | 0 | 64 | 64 | 96 |
| C04 Celestial capital (soldiers) | 13 | 7 | 26 | 19 | 39 |
| C04 Border court town (soldiers) | 5 | 2 | 10 | 8 | 15 |
| Total | 50 | 9 | 100 | 91 | 150 |

The two C04 strait forts are authored military installations, but the current population scene has no permanent civilian or garrison bodies there; their garrison strengths require a separate authored number. No soldiers are added to Free Hearth crossroads by this policy (local corruption is not an occupation). The counts above yield 311 authored bodies world-wide including Iren if applied exactly to the current scene. New world generation calculates actual deficits rather than assuming population counts.

The two-to-one figure is the initial establishment, not a perpetual quota. Deaths, discharge, retirement, desertion, migration and civilian recruitment can legitimately change it. Never create a replacement person or conscript a civilian just to restore a ratio. The streaming cap remains 30 active UMA characters; when nearby candidates permit, activation favours a two-to-one mix in controlled towns. Physical movement and finite visibility can change what the player sees.

## Service and ranks are modules, not identities

A permanent character record owns ID, origin, biography, relationships, personal memories, acquired qualifications and appearance. A service record owns branch, current posting, service status, rank, duty, training and service events. A civilian occupation owns its own qualification, workplace and animation profile. The two can change over time without overwriting either identity or history.

| Branch | Rank / appointment possibilities | Eligibility | Civilian progression (examples, not automatic qualifications) |
|---|---|---|---|
| City watch | recruit, watch officer, patrol lead, watch captain | local recruit, approved training, command qualification for leaders | merchant, clerk, smith apprentice, courier |
| Dominion garrison | recruit, soldier, squad leader, officer, commander | military appointment and appropriate branch/rank training | farmer, dock worker, repairer, merchant |
| Reconnaissance | scout, messenger, patrol lead | navigation, reconnaissance training | courier, navigator, scout |
| Logistics | porter, quartermaster, supply officer | provisioning, records or logistics training | dock worker, merchant, clerk, steward |
| Engineering | engineer, maintenance lead | actual engineering qualification | repairer, engineer, smith |
| Medical/support | field medic, orderly | actual medical qualification | healer, herbal gatherer |
| Reserve/veteran | former rank retained as history | prior service; explicit reappointment only | any independently qualified civilian trade |

Branch/rank subtypes are possibilities, not newly established canon assignments. The implemented initial appointments are CityWatch and Soldier (ordinary serving personnel). Rank ladders and specializations above remain design data until individually authored and trained. A former soldier is a free civilian by default; legal consequences of desertion, reserve mobilization, and military command are separate future systems.

## Duty / animation matrix

The existing animation library contains humanoid male and female idle, alternate idle, walk, run, talk, gather, mine, ground repair hammer phases, plowing and fishing, plus shared look, greet, nod, hold and cold motions. It does NOT currently provide verified military weapon handling, shield, combat, salute, handcuff, drill, marching formation, medical treatment or sitting/sleep clips. Do not present generic motions as those missing actions.

| Posting / duty | Available building blocks | Missing / future | Civilian reusable capability |
|---|---|---|---|
| Sentry / city gate | idle, look, observe, walk | spear/shield guard pose, challenge gesture | observation, walking |
| Town patrol | walk, run, look, talk, greet | formation marching, weapon draw | courier, navigation |
| Court / detention guard | idle, observe, talk, patrol | restraint/escort, arrest animation and systems | observation, dialogue |
| Barracks / garrison | idle, patrol, observe, talk | drill, salute, barracks rest, equipment rack | socialization |
| Scout / messenger | walk, run, observe, talk | crouch reconnaissance, signal gestures | courier, scout |
| Officer / command | talk, look, greet, nod | command signals, map-table gestures | clerk, steward |
| Quartermaster | walk, talk, observe; hold asset available for future prop binding | lifting/carrying crates, inventory handoffs | merchant, clerk, dock work |
| Military engineer | ground repair hammer sequence at verified ground repair anchors | anvil forge, construction/weapon repairs | repairer, engineer |
| Field medic | walk, gather at herb anchor if also assigned healer task | kneeling aid, bandaging, stretcher | healer, gatherer |
| Combat soldier | run and idle fallback; trained combat rank initially | armed attacks, blocks, parries, hit reactions, defeat and weapon grips | retained training, not aggression |
| Discharged / retired / deserter | civilian profile for assigned job; idle/walk/social without a job | wardrobe/equipment turnover as a separate runtime system | any independently qualified job |

Only generic CityWatch/Soldier patrol profiles are wired in this change; specific specialist animation profiles, prop positioning, uniform replacement and patrol enforcement are subsequent work. The world must not treat a person as serving simply because they still own a uniform.

## Lifecycle and integration

- Initial service is a roster job. Explicit military assignment uses `TryAssign` with valid qualification and vacant local post; military posts are excluded from automatic civilian vacancy filling.
- `EndService(id, Discharged|Retired|Deserted)` releases the active service post and appends a career event. `ServiceStatusOf(id)` uses active job and persistent career history; service-exit memories are recorded on the existing mind.
- The now jobless living person can take an independently qualified civilian job, including by normal civilian vacancy succession. A Hearthspire recruit can apprentice in the established local smith trade; C04 military personnel have no automatically granted civilian specialty, so use `GrantQualification` for actual training. No biography rewrites. If qualified, a veteran can explicitly reenlist. The army does not automatically reappoint a former member.
- A civilian job assignment uses its own existing animation routine. Trained combat rank is retained on NPCs initialized as soldiers even after discharge; formal combat training on later enlistment, service rank, allegiance/neutrality handling and runtime garment exchange remain follow-up work. Corin Ash's canonical former-guard biography is preserved, not counted as current service or fabricated into a new historical event.

## Applying and verifying in Unity

With Unity 6000.0.85f2, pull the animation branch. In the existing GameWorld scene select **Covenant > World > Add Controlled Settlement Soldiery** (additive, deterministic generation; does not recreate existing characters; repeated execution adds only deficits). Back up the scene and use a fresh game/save for this roster version: prior exact-roster snapshots have not been migrated to the expanded population. Then **Covenant > World > Verify Character Sheets and Occupations** checks unique stable identities, original character sheets, the 2:1 authored ratios and humanoid clip references. World regeneration through **Populate** also calculates the required initial service establishment. Actual placement depends on terrain/collider availability; generation rolls back newly added people if it cannot place the full target. No Unity scene edits or binaries were generated by this commit. Verify animation transitions, spacing, streaming, uniforms and ground anchors in Play Mode before merging.
