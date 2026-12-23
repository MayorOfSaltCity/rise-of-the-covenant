# NPC animation possibility matrix

Audit date: 2026-12-23. Inventory snapshot: [80f1c56 — added animations](https://github.com/MayorOfSaltCity/rise-of-the-covenant/commit/80f1c5608110ff70bdbf883ee81cef1815a2d259) on `feature/animation-sets-in-world`. This is a capability/design audit, not a claim of runtime integration or a change to the narrative, occupations, settlements or cast.

## 1. Verified assets and current limitations

| Source in this branch | Animation-source files | Available |
|---|---:|---|
| Kevin Iglesias / Human Animations / Basic | 116 FBX (58 per sex) | Idle and transitions, eight-direction walk and run (including RM variants), five-direction sprint (including RM variants), turns, jump phases, fall, talk |
| Kevin Iglesias / Human Animations / Crafting | 50 FBX (25 per sex) | Plowing 3, fishing 9, gathering 3, ground hammering 6, one-handed mining 4, per sex |
| Kevin Iglesias / Human Animations / Masked Poses | 10 FBX | Shared hands-closed and object-grip poses, four shoulder grips per sex |
| Morro / Idle MoCap | 11 FBX, 17 configured named clips | 4 cold idles, coughing, 2 neutral idles, 2 looking-around idles, holding-object idle, greeting stance, 3 nods, 3 greetings |

**Inventory reconciliation:** 176 Kevin animation-source FBX files and 11 Morro animation-source FBX files = **187 animation-source FBX files** (not 187 distinct gameplay actions). The body FBX, demonstration props, controllers and ZIP archives are excluded. Root-motion variants are counted as files, not additional actions. The authoritative counted inventory in this snapshot is the per-folder breakdown below.

| Kevin directory | Files per sex |
|---|---:|
| Idles | 4 |
| Jump/fall | 7 |
| Run | 8 in-place + 8 RM = 16 |
| Sprint | 5 in-place + 5 RM = 10 |
| Turn | 2 in-place + 2 RM = 4 |
| Walk | 8 in-place + 8 RM = 16 |
| Social/Conversation | 1 |
| Farming | 3 |
| Fishing | 9 |
| Gathering | 3 |
| Hammering | 6 |
| Mining | 4 |
| **Total per sex** | **83** |

The Git trees for both imported asset roots were fully enumerated (not the truncated 300-file branch comparison). Sampled Kevin FBX import metadata for both sexes and every major category specifies `animationType: 3` (Humanoid), `importAnimation: 1`. All 11 Morro FBX metadata files specify the same; their named clip and loop settings were inspected individually. These are import settings, not proof of successful UMA retargeting in Play Mode. Individual Kevin clips outside the sample must still be inspected/validated at import.

The committed GameWorld scene has 220 PopulationMember components and 220 references to UMA's original default Locomotion controller GUID `eb280940c811fab4a9e3ddf09381c343`. It has no serialized `Role:` fields. `CovenantPopulation.Create` still assigns that original controller to each dynamic avatar; `PopulationLife.EnsureAnimation` only searches clips inside the assigned controller before enabling the routine, and `SetActivityClip` searches the same collection. Merely importing the packages therefore does not fix the stationary NPCs. The earlier verified stock UMA controller contains Idle, Run, RunLeft, RunRight, not a Walk clip. No scene or code was changed in this audit.

## 2. Stable action vocabulary and clip families

In the table, `Human{M/F}@` is a documented substitution: use `HumanM@` or `HumanF@` for the generated UMA race, **not** a literal filename. Kevin FBX paths start at `Assets/Kevin Iglesias/Human Animations/Animations/{Male|Female}/`; Morro paths start at `Assets/Idle MoCap/Animations/`. Names below are taken from actual FBX filenames; Morro names are exact clip subassets from metadata. Use explicit asset references and check clip subasset names, loop flags and humanoid avatar validity in the Unity editor. Do not use the vendor demo controllers as the game controller.

| Key | Motion | Kevin family / Morro clip | Playback and constraints |
|---|---|---|---|
| BASE | Neutral idle | Idle01, Idle02, Idle01-Idle02, Idle02-Idle01 | Random phase, infrequent variation; transitions are not perpetual idles |
| WALK | Walk/travel | Walk01_Forward, Backward, Left, Right, ForwardLeft, ForwardRight, BackwardLeft, BackwardRight | Prefer forward in-place for nav-driven NPC travel; additional directions when needed |
| RUN | Hurry/flee | Run01_ followed by same 8 directions | In-place; tune speed to character motor |
| SPRINT | Urgency/escape | Sprint01_Forward, ForwardLeft, ForwardRight, Left, Right | In-place; not a default civilian gait |
| TURN | Turn in place | Turn01_Left, Turn01_Right | Match motor rotation; no double rotation |
| JUMP | Jump/fall/recover | Jump01 - Begin, Fall01, Jump01 - Land; Jump01 | Only if gameplay traversal supports jump; do not loop landing |
| TALK | Conversation | Talk01 | Sampled male metadata is non-looping; play once then listen/idle |
| GREET | Greeting/listening | Greeting_Stance, Nod_Left, Nod_Straight, Nod_Right, Greet_Left, Greet_Straight, Greet_Right | Six one-shot subclips + looping stance; align to interlocutor |
| LOOK | Observe/watch | Looking_Around_Idle_01, Looking_Around_Idle_02, Idle_Stance_01, Idle_Stance_02 | Watch/idle variation; not evidence of an armed-guard pose |
| COLD | Weather reaction | Cold_Idle_01..04 | Loop flags set; use cold/exposure context, not everyone |
| COUGH | Contextual cough | Coughing_Idle | Loop flag set, but use brief bounded episodes; not a diagnosis or personality trait |
| HOLD | Hold/inspect/carry approximation | Looking_Around_Holding_Object_Idle, Human@ObjectGripHands01, Human@HandsClosed01, ObjectGripShoulder01/02_L/R | Stationary holding clip; grip poses need masks and walk blending for carry; not actual carry locomotion |
| GATHER | Gather resources | Gathering01, Gathering02, Gathering03 | Three loop-marked examples sampled; use eligible resource nodes only; not verified individual plant/harvest semantics |
| PLOW | Plow field | FarmingWithPlow01_R - Begin / Loop / Stop | Prop and field anchor; begin once, loop, stop once |
| FISH | Cast, wait, fight fish, pull out | FishingThrow01; Fishing01 - Begin / Loop / Stop; FishingFighting01; FishingPullOut01; FishingPullOut02 - Begin / Loop / Stop | Rod, shoreline, staged sequence; do not choose random clip from the family |
| HAMMER | Ground-level hammering | HammeringGround01_L/R - Begin / Loop / Stop | Hammer + ground work point; **not an anvil-height smithing clip** |
| MINE | One-handed mining | MiningOneHand01_L/R - Ground/Wall | Pickaxe, valid ore face/ground node; sampled wall clip loops |

Nine avatar masks are present (full body, upper body, head, both/either arm, both/either hand). Crafting demo includes hammer, pickaxe, plow, fishing pole, basket, bucket, axe, knife, sword, watering can as models/prefabs, and anvil, ore, farm, berries, tree etc. Props are **not** evidence of a corresponding animation (e.g. sword does not mean sword fighting, axe does not mean chopping, anvil does not mean anvil hammering). The vendor demo props are candidates only; use world-appropriate scale, appearance and hand/anchor alignment.

## 3. Possibility matrix by NPC role

Legend: **D** = dedicated matching animation family present; **C** = family can be composed or repurposed with context, prop, masking, alignment or behavior logic; **—** = no dedicated motion identified (or irrelevant to this role). All rows receive BASE/WALK/TURN/LOOK and contextual GREET/TALK/COLD/COUGH where appropriate. D never means implemented or Play Mode verified. The specific tasks are conditional possibilities, not newly authored occupations.

| NPC archetype | Patrol / travel | Social | Resource gather | Plow | Fish | Ground hammer | Mine | Hold / carry | Missing role-defining motion |
|---|---|---|---|---|---|---|---|---|---|
| Ordinary civilian, refugee, peasant | D | D | C | C | C | C | — | C | Sitting, sleeping, eating, household cleaning |
| Farmer / mill worker | D | D | D | D | — | C | — | C | Sowing, harvesting, watering, milling |
| Fishing villager | D | D | C | — | D | — | — | C | Net hauling, boat handling, fish processing |
| Dock/warehouse worker | D | D | C | — | C | C | — | C | Lift/set down, crates, ropes, loading |
| Miner | D | D | C | — | — | C | D | C | Two-handed heavy mining, ore hauling |
| Smith / forge worker | D | D | — | — | — | C | — | C | Anvil forging, quenching, bellows, sharpening |
| Builder / repair worker | D | D | C | — | — | D | C | C | Sawing, masonry, ladder climbing |
| Merchant / trader | D | D | — | — | — | — | — | C | Hand-over exchange, weighing, counting, selling wares |
| Guard / sentry / knight | D | D | — | — | — | — | — | C | Weapon-ready idle, guard stance, saluting, combat |
| Courier / scout / ranger | D | D | C | — | — | — | — | C | Deliver message, climb, stealth, bow usage |
| Priest / pilgrim / religious delegate | D | D | — | — | — | — | — | C | Kneeling, prayer, ritual, ceremonial posture |
| Healer / herb gatherer / care worker | D | D | D (gather only) | — | — | — | — | C | Treat wounds, administer remedy, caregiving |
| Records clerk / scholar / copyist | D | D | — | — | — | — | — | C | Writing, reading, opening book, filing |
| Official / steward / delegate / magistrate | D | D | — | — | — | — | — | C | Seated council, signing, podium, formal gestures |
| Mourner / survivor / advocate | D | D | — | — | — | — | — | C | Grief-specific, crying, kneeling, comforting |
| Navigator / relay operator | D | D | — | — | C (only if fishing) | C (repair only) | — | C | Spyglass, signal flag, controls, navigation |
| Engineer | D | D | C | — | — | D | C | C | Inspection, precision fitting, bench/anvil work |
| Bandit | D | D | — | — | — | — | — | C | Armed threat, attack, block, dodge, hit reaction, death |

## 4. Named cast possibilities (canon preserved)

The following rows use the canonical roles in [Character_Casting.md](Character_Casting.md), **not** inferred jobs from clothing. All named individuals can use base locomotion and unobtrusive ambient idle; suggested distinct activities are optional and must respect quest/narrative state. The 45 authored cast entries equal 58 spawned bodies including Iren and the three groups (5, 6, 5 bodies). Iren is the player protagonist, not a new ambient NPC. No new narrative identities or locations are proposed.

| ID | Character / canonical role | Relevant possibilities in this branch | Still missing / guardrail |
|---|---|---|---|
| CH001 | Iren — protagonist | BASE, WALK, RUN, SPRINT, TURN, JUMP, TALK, GREET | Player-driven actions, combat, interaction; don't hand her to ambient NPC autonomy |
| CH002 | Marek Flint — records supervisor | TALK, GREET, LOOK, HOLD | Writing/reading ledger |
| CH003 | Sera Flint — family advocate | TALK, GREET, LOOK | Comfort/advocacy-specific gesture |
| CH004 | Elias Ash — dissenting priest | TALK, GREET, LOOK, HOLD (staff if authored) | Prayer/ritual |
| CH005 | Nella Coal — mourning elder | BASE, LOOK, TALK, contextual HOLD | Grief, sitting; don't treat cough as permanent elder trait |
| CH006 | Tomas Flint — copyist | TALK, LOOK, HOLD (scroll if authored) | Copying/writing; smith outfit is not smith occupation |
| CH007 | Ada Cinder — survivor | BASE, LOOK, TALK, RUN when needed | Grief/injury response; no invented diagnosis |
| CH008 | Corin Ash — former guard | WALK, LOOK, TALK, RUN | Armed stance/combat; patrol only if story permits |
| CH009 | Liora Reed — healer | GATHER at eligible herb nodes, TALK, HOLD | Healing treatment |
| CH010 | Varek Coal — captured official | BASE, LOOK, TALK | Detention/captive pose; no unsolicited patrol/travel |
| CH011 | Jessa Flint — courier | WALK, RUN, SPRINT, TALK, GREET, HOLD | Message handover, satchel carry |
| CH012 | Orin Ash — scout | WALK, RUN, LOOK, TURN | Stealth/bow; don't mine because placed near mine |
| CH013 | Bela Ford — camp steward | WALK, TALK, GREET, HOLD | Supply lifting/distribution |
| CH014 | Neris Reed — water healer | GATHER where appropriate, TALK, HOLD | Healing/water handling |
| CH015 | Mara Ford — victim advocate | TALK, GREET, LOOK | Comforting, emphatic gestures |
| CH016 | Tarin Reed — divided family | TALK, GREET, WALK, HOLD | Bundle carry proper, emotional interactions |
| CH017 | Evin Ford — water steward | TALK, GREET, LOOK, HOLD | Water handling/council posture |
| CH019 | Kess Ford — relay operator | WALK, LOOK, TALK, HAMMER only for justified ground repair | Signal operation |
| CH020 | Dalen Reed — trusted collaborator | TALK, GREET, LOOK, WALK | Quest-specific exchanges; don't assume merchant job |
| CH021 | Ressa Ford — disillusioned organizer | TALK, GREET, LOOK | Narrative emotional gestures |
| CH023 | Niko Quill — archive companion | WALK, TALK, GREET, HOLD | Document use |
| CH024 | Malen Hearth — assembly elder | TALK, GREET, LOOK | Sitting/assembly gestures |
| CH025 | Rian Hearth — elected steward | TALK, GREET, LOOK, WALK | Formal council/administration |
| CH027 | Tessa Quill — care worker | TALK, GREET, LOOK, GATHER if supplies exist | Care and treatment |
| CH028 | Council of Five Voices — 5 religious delegates | TALK, GREET, LOOK with staggered speaker/listener timing | Ritual, seated council |
| CH029 | Jorin Hearth — magistrate | TALK, GREET, LOOK, HOLD | Presiding, signing, seated court |
| CH030 | Aela Quill — bereaved friend | BASE, LOOK, TALK, HOLD if keepsake | Grieving/comfort |
| CH031 | Soren Ford — rising organizer | TALK, GREET, WALK, LOOK | Rally/leadership-specific gestures; merchant outfit not a job |
| CH032 | Vessa Keel — targeted merchant | TALK, GREET, LOOK, HOLD | Goods exchange, counting |
| CH033 | Mira Salt — independent companion | WALK, TALK, GREET, HOLD | Companion/quest-specific gestures; no mandatory trader behavior |
| CH034 | Lysa Ford — pilgrim | WALK, LOOK, TALK, HOLD with walking staff | Staff-supported walk, prayer |
| CH035 | Davin Hearth — whistleblower | LOOK, WALK, TALK, GREET, RUN if appropriate | Guard outfit not proof of guard duty |
| CH036 | Open Assembly Coalition — 6 spawned citizens | TALK, GREET, LOOK, staggered stance | Collective meeting/protest gestures |
| CH037 | Tavin Keel — navigator | LOOK, WALK, TALK, HOLD with authored spyglass | Using spyglass, ship navigation; don't assume fisherman |
| CH038 | Daven Vale — low-ranking witness | TALK, LOOK, GREET | Witness/emotional gestures |
| CH039 | Oren Salt — tide priest | TALK, LOOK, GREET, HOLD | Ceremony/prayer; not assigned generic fishing |
| CH040 | Kara Vale — defecting engineer | HAMMER if ground repair appropriate, HOLD, LOOK, TALK | Precision work, anvil/bench |
| CH041 | Rovan Vale — expedition captain | WALK, RUN, LOOK, TURN, TALK | Weapon-ready, commanding, combat |
| CH042 | Bren Vale — abandoned ally | BASE, LOOK, TALK, WALK if story permits | Injury/grief, combat |
| CH043 | Selka Vale — reform delegate | TALK, GREET, LOOK | Court/assembly posture |
| CH044 | Ivara Vale — emergency steward | WALK, RUN, LOOK, TALK, GREET | Command/administration; armor alone not guard assignment |
| CH045 | Salen Crown — dynastic archivist | TALK, LOOK, HOLD with tome | Reading/writing/ritual |
| CH046 | Perrin Quill — dissident scholar | TALK, LOOK, HOLD with book | Reading/writing |
| CH047 | Edda Vale — survivor advocate | TALK, GREET, LOOK | Advocacy/comfort gestures |
| CH048 | Federation Delegates — 5 spawned delegates | TALK, GREET, LOOK with group turn-taking | Seated council/formal votes |

## 5. Background population by existing settlement

Spawn generator targets 144 ordinary background bodies across 18 settlements and 18 bandits at four locations; total 162. Counts are from `CovenantPopulation.Background` (civilian + citizen), not quotas for assigning occupations. The 220 saved members match total authored body targets. Some background roles are presently inferred from settlement/name at runtime because the saved scene has no `Role` field; persist actual work duties separately from outfits before wiring. These are location-valid suggestions, contingent on matching world interaction points.

| Existing settlement | Civilians + citizens | Candidate additional loops/actions |
|---|---:|---|
| Hearthspire (Ember city) | 14+8 | Ground repair HAMMER, merchant TALK/GREET/HOLD at market, guard LOOK/WALK; reserve forge proper pending anvil clip |
| Forge town | 5+2 | HAMMER ground repair, LOOK, HOLD; forge-specific animations missing |
| Mining village | 5+0 | MINE at ore faces, GATHER, HOLD |
| Confluence council town | 6+5 | TALK/GREET/LOOK, HOLD; council gestures missing |
| Millford village | 5+1 | PLOW if actual fields/plow exist, GATHER, HOLD; milling missing |
| Levee village | 5+1 | GATHER, HAMMER for levee repairs, PLOW only if appropriate fields |
| Estuary market | 4+2 | TALK/GREET/HOLD, WALK; exchanges missing |
| Waterfall monastery | 0+4 | TALK/LOOK/GREET, HOLD if appropriate; prayer missing |
| Western harbour | 6+4 | HOLD, HAMMER at repair anchors; FISH only on accessible shore and assigned fishing duty |
| Eastern harbour | 6+4 | HOLD, HAMMER at repair anchors; FISH only on accessible shore and assigned fishing duty |
| Fishing village | 4+0 | FISH at suitable shore nodes, HOLD |
| Eastern fishing village | 4+0 | FISH at suitable shore nodes, HOLD |
| Celestial capital | 8+8 | Guard WALK/LOOK, official TALK/GREET, HOLD |
| Border court town | 3+3 | Guard WALK/LOOK, official TALK/GREET |
| Cliff refuge | 3+0 | WALK/LOOK, COLD if climate says so, TALK/HOLD |
| Free Hearth crossroads | 8+6 | TALK/GREET/HOLD; market and assembly interactions |
| River border refuge | 4+1 | TALK/LOOK, GATHER or HAMMER if actual assigned supplies/repair task |
| Border sanctuary | 4+1 | TALK/LOOK, conditional HOLD; no invented ritual |
| Bandits: burned imperial capital (8), cliffs (4), mine (3), sanctuary (3) | 18 | LOOK/WALK, RUN/SPRINT conditional on game AI; combat animations remain missing |

## 6. Recommended integration and verification (not implemented)

1. **First fix locomotion**: create explicit race-keyed clip references in a game-owned animation library (ScriptableObject or equivalent serialized mapping); select validated `Idle01` and `Walk01_Forward` for both UMA races. Do not rely on the vendor controllers or substring search. Keep navigation/motor ownership and use in-place clips; locomotion failure must not disable safe routing and should report a distinct missing-avatar/clip error. Tune playback to measured velocity.
2. **Give all NPCs context-aware idles**: measured random variation, weather-driven cold, short optional cough episodes, watch/observe, greeting and turn-taking conversations. One-shots return to suitable idle. Avoid synchronous crowds and avoid assigning emotion/illness based on age or appearance.
3. **Assign semantic work duties independently of clothes**: named roles stay authoritative; background duty derives from actual settlement work stations and existing NPC identity. Validate reachable anchor, prop, facing, task phases, tool handedness and cancellation before starting. Fishing, mining and plowing are direct uses where eligible; ground repair is not blacksmith anvil forging.
4. **Integrate activities with code**: extend the existing `NpcActivity.Work`, `Guard`, `Socialise`, `Sleep` and `Rest` logic with explicit task/clip selection, phase-aware playback, and cleanup on movement, quest interruption or streamer unload. Standing idle is an honest placeholder for rest/sleep until their clips arrive; do not claim seated/sleeping animation. Limit full animation update to visible/near NPCs for mobile.
5. **Acceptance criteria**: Unity 6000.0.85f2 imports both humanoid avatars with no missing source refs; play-test male/female UMA at different DNA scales; walk without foot skating, turns without root-motion drift; dialogue with separated speaker/listener; each work sequence enters/loops/exits and attaches/detaches prop cleanly; no work motion while traveling; bounded cold/cough; story/quest protections respected; streamer rebuild restores correct clip library; profile representative crowded scene on target device.
6. **Next animation acquisition priority**: anvil forging, sitting/sleeping/eating, lifting/carrying/put-down, writing/reading, merchant exchange, prayer/ritual, weapon stance/combat and hit reactions, then farming harvest/water/sow and boat/dock tasks. Do not acquire replacements for already-present walk/run/talk until tested.

### Source references

- [Imported Kevin animation files](https://github.com/MayorOfSaltCity/rise-of-the-covenant/tree/80f1c5608110ff70bdbf883ee81cef1815a2d259/Assets/Kevin%20Iglesias/Human%20Animations/Animations)
- [Imported Morro animation files and clip metadata](https://github.com/MayorOfSaltCity/rise-of-the-covenant/tree/80f1c5608110ff70bdbf883ee81cef1815a2d259/Assets/Idle%20MoCap/Animations)
- [Population generator / settlement and cast assignment](https://github.com/MayorOfSaltCity/rise-of-the-covenant/blob/80f1c5608110ff70bdbf883ee81cef1815a2d259/Assets/Editor/CovenantPopulation.cs)
- [PopulationLife runtime](https://github.com/MayorOfSaltCity/rise-of-the-covenant/blob/80f1c5608110ff70bdbf883ee81cef1815a2d259/Assets/Covenant/Population/PopulationLife.cs)
- [GameWorld scene](https://github.com/MayorOfSaltCity/rise-of-the-covenant/blob/80f1c5608110ff70bdbf883ee81cef1815a2d259/Assets/Scenes/GameWorld.unity)
