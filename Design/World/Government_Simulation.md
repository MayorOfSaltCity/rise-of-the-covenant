# Government and standing orders — Rise of the Covenant

## Canon, authority and jobs

Government is an institution with its own durable state, not a special NPC species or a biography label. A person's character sheet, stable ID, family history, memory, relationships, learned qualifications and former careers survive entry into and departure from the civil service. Existing quest biographies remain canon; the current job is the roster assignment.

| Polity | Canon institution | Operational administrative seat used in this first implementation | Selection |
|---|---|---|---|
| C01 Ember hearth-clans | clan councils and forge guilds | Hearthspire, City archive (vacant administrative post initially; does not invent a ruler) | Council selection |
| C02 River covenant | water councils and elected stewards | Confluence, Water council hall; CH017 water steward | Periodic election |
| C03 Strait confederacy | port councils and navigators | Western harbour, Port council house (vacant administrative post initially; not a new sovereign) | Council selection |
| C04 Highland dominion | hereditary military aristocracy validated by celestial priests | Celestial capital, existing CH044 emergency steward posting at Coronation ground | Explicit charter-validated dynastic appointment, no popular election or invented heirs |
| C05 Free hearth communities | elected assemblies | Free Hearth crossroads, Assembly hall; CH025 elected steward | Periodic election |

C06 First Empire is extinct, not a living government. CH029's magistrate and CH002/CH006's records posts are protected civil-service job slots and do not confer executive command. CH010's captured-official history is not an incumbent executive. Additional cabinet offices, councils with individually modeled voting seats, courts, military command ranks and tax departments are possibilities, not newly authored canon. A council's initial administrative selection uses local consultation scores, not a constitutional popular election. New roles use existing landmarks; no new people or buildings are created.

### Separate legal domains

- Permanent person: identity and authored biography; career and memory history.
- Roster job: current position, local workplace, active employee, qualifications and vacancy.
- Office: institutional post with selection rule, powers and term; the lawful current holder is read from the roster, not duplicated in identity.
- Charter: regime and authorized jurisdiction. Incumbents may issue orders only in their polity while holding the relevant office. Government staff require deliberate authorized appointment and qualification; political and civil-service slots are excluded from automatic trade succession.
- Standing order: operational instruction to the serving city watch, guards and soldiers at a particular settlement. An ex-soldier's civilian routine is not affected.

## Decision model

Each authored settlement of an extant polity has its own security pressure, public legitimacy and hardship (0–100), current order, issuer, reason and order revision. The five charters have differing baseline policy; Hearthspire and the populated Dominion towns start with checkpoint orders. All can receive local reports while streamed out. Simulation advances on the world clock in whole hours (bounded catch-up, deterministic tie-breaking; default term **168 game hours**, by-election within 24 hours of detecting a vacated elected office; these are tunable simulation defaults, not historical canon). All state, queued reports, receipt IDs, case evidence, order and election history, nominees and mandates are persisted with the population roster.

| Event | Institutional effect | Evidence boundary |
|---|---|---|
| Assault | Security pressure increases; potential local case | Surviving victim who can see attacker or another visible local witness must report |
| Resident or serving-personnel death | Security pressure rises, legitimacy falls; a durable vacancy if the victim was employed | Attributed only with local eyewitness; otherwise an anonymous confirmed loss after a six-hour simulated reporting delay, not a magically identified killer |
| Protected item theft | Security pressure and hardship rise | Existing container transaction succeeds and a nearby local witness can see the actor; requires matching government jurisdiction |
| Aid / relief | Security and hardship decrease, legitimacy improves | Only explicit authenticated quest outcome effect / world report |
| Corruption evidence | Legitimacy drops, pressure for investigation rises | Explicit filed evidence, not an arbitrary dialogue line |
| Petition / protest | Changes legitimacy and security pressure | Real attributed civic event |
| Supply disruption | Hardship increases | Explicit verified world event; no suspect invented |

A witnessed report arrives after one world hour. Repeated event receipts are ignored. Cases are local and separate from faction reputation; they identify a person of interest, never automatically convict. An authenticated holder may close a case after review. There are no omniscient instant criminal labels, magical replacements, or worldwide hostility from a single local crime. Unattributed loss's six-hour report is an abstract discovery/absence approximation; physical body discovery, arrest/trial/sentencing, search warrants and masking/disguises remain future work. Security pressure gradually declines; hard checkpoints reduce legitimacy over time. Public hardship and confidence contribute to policy selection.

| Order | Runtime duty |
|---|---|
| Routine patrol | Regular guard route using current occupation |
| Hold checkpoints | Move to suitable gate/watchtower/customs/garrison; hold and observe |
| Reinforced patrol | Alternate work/public anchors more frequently |
| Investigate reports | Route to guard/court/detention landmark; approach and observe visible persons of interest without automatic attack |
| Protect assembly | Hold assembly/council/public post |
| Stand down / relief | Reduced guard coverage, rest and social slots |

A guard observing a locally reported suspect needs proximity and line of sight. Checkpoint personnel hold position; investigators may approach to conversational distance. This is not yet a physical arrest, curfew gate barrier, combat encounter or military formation simulation. Existing patrol locomotion/observe clips only. Temporary direct orders issued by the holder expire after at most 24 game hours and then return to charter decision logic. An automatic institutional decision records the institution and reason; a direct order records the actual holder ID.

## Elections and transitions

Actual living non-bandit civilian constituents vote once; candidates must be in the seat settlement because roster jobs are local. Voluntary nominations can be explicit; a small deterministic slate of unemployed background NPCs may stand as simulated candidates. Named story NPCs are not automatically nominated, but incumbent story characters can lose an election and deliberate nominations can appoint them. Candidate platforms are security, reform and relief. Voters score them from local pressure, legitimacy, hardship, institutional performance, deterministic individual variation and their own accessible structured aid/harm memories concerning candidates. The winning mandate influences response thresholds. No support is fabricated by sharing inaccessible memories. Council appointments are distinct from elections; no automatic dynasty election or family-tree invention. A verified narrative succession can explicitly appoint a qualified claimant to a vacant dynastic administrative seat. The full hereditary throne is not simulated without authored lineage.

The winner is appointed to the same institutional roster job, and a losing incumbent becomes jobless and free to work an independently qualified civilian role. An election mandate qualifies a person for that civic role, not unrelated technical skills. Former officials retain all history and no longer have command authority. A dead official remains dead; the seat becomes vacant and lawful selection proceeds. The institution can continue standing-law decisions during a vacancy; no person is fabricated to hold the post. The same career-memory and duty animation pipeline used by civilian workers records these moves.

## Integration and verification

- `PopulationStreamer.Government` exposes current districts, offices, election and decision history, nominations, authorized orders, cases and authenticated report APIs.
- `Combatant.DamageReceived` feeds actually received harm to the population adapter. It does not label all deaths as player crimes. `ItemContainer.ProtectedItemTaken` fires only on successful protected transfer. The quest journal exposes committed `QuestOutcome.CivicImpacts` with explicit settlement, witness, subject and kind; authors must bind them to real completed branches (no arbitrary guessed quest outcome IDs). Existing narrative quest text is not yet an executable set of civic impact assets.
- `PopulationLife.RefreshDuty` responds to government order revisions independently of occupation or streaming, and evaluates route anchors/navigation rather than teleporting.
- New supplemental offices may be absent in a preceding compatible roster save; they initialize vacant. Existing roster identities/jobs must still match. Government snapshots absent in a compatible prior save initialize from the charter baseline. Pre-soldiery saves with a different population manifest still need migration.
- Existing faction reputation, territory control, quest flags, trade and combat systems are not replaced. Territorial capture-to-jurisdiction transfer, diplomacy, public economic production/tax budgets, legislative committees, government UI, player campaigning dialogue, physical arrest and judicial simulation are next extensions. Local office appointment and order APIs assume trusted simulation/quest calls, not untrusted client authority.
- Integration specifications cover witnessed vs anonymous harm, no cross-district accusation, idempotent report, order authorization/expiry, election vote and job transfer, no automatic hereditary succession, civic effects, snapshot round trip and legacy optional office. Verify in Unity 6000.0.85f2 after applying the soldiery scene upgrade: use a witnessed harm or completed civic-impact quest, advance the world clock, observe updated guards, check local vs distant order, test an election and save/reload. The actual Unity scene and avatars require local Play Mode verification.
