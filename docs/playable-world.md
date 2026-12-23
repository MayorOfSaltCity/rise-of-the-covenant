# Player gameplay integration

This pass connects the engine to the committed GameWorld without regenerating geometry or editing canon.

## Controls
- WASD / arrows walk; Shift run; Ctrl sprint; Space jump.
- Click an NPC to select or Tab to select the nearest visible resident. E opens conversation if within 2.5 metres and the NPC consents. Escape or Leave closes.
- F light strike, G heavy strike, B block, R parry, Left Alt dodge backwards. Choose a target first; attacks have range, wind-up, stamina, recovery and obstruction checks. The NPC may counterattack or withdraw. Existing witnessed-crime handling remains authoritative.
- I inventory; J journal; Escape pause outside conversation.
- Mobile landscape: tap the on-screen direction controls, Jump, Target, Talk and combat buttons. The market, quest and dialogue panels use the same underlying transactions.

## Player participation
- Runtime catalogue contains the existing economy's goods. Iren starts with finite 30 gold, two rations and two water units (balance assumptions). Inventory persists and uses existing capacity and consumable rules.
- Dialogue runs through DialogueEngine with a deterministic contextual provider; no external model is required or contacted. The optional localDialogueEndpoint and localDialogueModel fields can be set on the player interaction component in the running inspector to use the existing loopback-only model adapter; errors fall back to local replies. Text and selected questions are supported, and confirmed conversations become memories. The provider answers bounded topics (work, locality, stock, past meetings) rather than pretending to be a trained conversational LLM. An open conversation interrupts a worker's on-site hour and NPCs can refuse or leave.
- Trade with current working suppliers, not fabricated shopkeepers. Quotes depend on the actual warehouse and reserves; gold is debited and credited across the player and finite settlement treasury. Existing manufacturing and shipping remain driven by the autonomous resource simulation. No private wage market or NPC-to-NPC monetary clearing was added.
- Supply contracts are generated from actual resident identities and shortages. Accept the work, acquire three units of the requested material and return to the giver. Goods transfer to the actual warehouse; payment comes from that town's treasury only on successful delivery. No invented narrative quest or participation reward. The journal persists accepted work.
- An authoritative game clock is installed if missing (new worlds start at 09:00); no outside-game catch-up. Old saves get explicit defaults for new inventory, journal and clock participants; treasury migration is one-time. The committed city remains unchanged.

## Verification
Run PlayMode test PlayableWorldSmokeTests.RealWorldBootstrapsPlayerAndConservesMarketStocksAndGold in the restored Unity project. It opens the real scene, asserts the real player has the interaction/combat/inventory components and that a purchase and sale conserve warehouse/player inventory and gold. Also manually check conversation consent, attacks and reprisals, contract delivery, saved/reloaded cash and inventory, mobile controls and combat clips. Unity is not installed in the remote editing environment, so neither compilation nor live play has been verified.

Known scope: free-text local replies are bounded; no new authored story quests, shops, weapons or bosses are invented. Combat starts unarmed with two committed fighter animations; humanoid clip compatibility must be checked in Unity.
