# Garment-index branch acceptance

Run with the licensed UMA and Fantasy Garment packages installed. Do not merge until Unity reports zero compiler errors.

1. Run Covenant > Wardrobe > Migrate Existing Population. Verify Iren and male/female residents wear indexed garments; save and reopen the scene.
2. Check near/far daylight and moving sun; inspect candle glass at night.
3. E opens dialogue, T trades with merchants, F attacks. Walls must block interaction.
4. Repeatedly approach a resident after refusal. Confirm warning, report or confrontation; save/reload must preserve refusal. Ordinary neutral encounters must not create threat facts.
5. Confirm crowds can speak without exclusive player locks; concurrent crowd cleanup must not erase another conversation.
6. Advance world time across midnight; verify episodic detail compresses while structured facts and IDs survive. Pause and reload without advancing time.
7. Observe a significant witnessed event; verify off-screen rumor transmission, original evidence unchanged, no repeated receipt for the same root event and recipient.
8. Verify missing model configuration does not launch background requests. With a model configured, test malformed responses, cancellation and changing partners.

Known limitations: semantic outcome extraction and abstractive compression are not complete; rumor propagation is local to settlements; dialogue model distribution is deferred. These are manual acceptance checks, not executed automated tests.
