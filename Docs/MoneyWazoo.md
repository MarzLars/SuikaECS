# Money Wazoo · Night Vault

## Running the game

Open `Assets/Scenes/Suika/InitBoot.unity` and enter Play Mode. Choose offline play for a local profile or sign in for online features. The board fits a portrait region inside a Windows window. Aim with A/D or the arrows, then press Space. Mouse movement aims and releasing the left button drops. On a phone, drag and release, or enable motion and use tilt and shake. Center recalibrates tilt. Leave abandons the current run.

In the Editor you can also press Play directly from `MergeGame.unity` for an offline session.

Two Unity 7000.0.0b2 faults shape the setup. Burst-compiled sphere contacts produce NaN positions, so small coins use a cylinder collider facing the camera. The first Play of an Editor session can also stop on an allocation error; press Play again, or turn off Jobs > Burst > Enable Compilation and restart the Editor.

## Modes and cash

**Endless** starts a fresh board each round. The dollar counter shows the cash at risk. It includes unspent cash carried forward, this round's score, remaining playable coins and active upgrade bonuses. The held preview and dust have no value.

Cash Out freezes the board and shows the unbanked total. After the bill animation, choose either option.

- **Bank & Finish** transfers the full pot to the wallet once and ends the run.
- **Upgrade shop** offers three different upgrades. Tap to buy, and repeat to stack levels. Prices come out of the pot. The next board starts with the remainder and every upgrade purchased in this run. Unspent cash also multiplies the next board's earnings: +0.1x per $10 after round 1, +1x per $10 after round 2, then blocks ten times larger each round. The pot itself is never multiplied. Earn new cash on that board before cashing out again.

There is no fixed round limit. Overflow takes priority over a simultaneous cash-out request. After an overflow the player may watch a rewarded ad to bank the whole unbanked pot, or skip and lose it. Either way the run ends. Forfeiting or ending the session loses the pot and all temporary upgrades. Upgrades are never saved to the profile or applied to seeded matches.

| Run upgrade | Additional earnings per level | Base price |
| --- | --- | --- |
| Loose change | $1 per drop | $6 |
| Double act | $3 per merge | $8 |
| Chain reaction | $12 per combo | $10 |
| Treasure hoard | 50% of the remaining coin value | $12 |
| High roller | 25% of the round score | $15 |

The price is the base price times the level being purchased, capped at a third of the pot rounded up. Levels stack additively. Percentage bonuses round down to whole dollars and apply only to this board's base values.

Cash buys a permanent preview and a switchable fast drop in Upgrades. Old shard balances convert to cash one-for-one on first load. The cash-out bill and smoke source artwork is in `ArtSource/CashBill.svg` and `ArtSource/CashSmoke.svg`.

**Seeded Multiplayer** uses completed scores as asynchronous challenges. Matchmaking is a wall of deposit boxes. Each box is one player's best open score, shelved by tier. Pick a box to challenge that score, or spin the dial for a random one. Spinning resumes an open attempt first. The Friends wall shows every friend with their best score, plus requests and a spare box for adding someone. My Rounds lists open attempts and published scores. If there is no eligible opponent it starts a fresh seed. The target is fixed for the attempt. Everyone gets preview and normal speed. Play until overflow. Survival time is shown for context. The server compares scores.

| Result | Challenger gets | Publisher receives in PostBox |
| --- | --- | --- |
| Strict win | Twice the challenger's score x tier | Nothing |
| Tie | Challenger's score x tier | Nothing |
| Loss | Challenger's score x tier | 1.5 times the publisher's original score x tier, rounded down |
| No opponent | Player's score x tier | Nothing |

The tier always comes from the score being paid, not from the opponent.

| Tier | Score | Cash per point |
| --- | --- | --- |
| Star | 0+ | 1x |
| Lock | 100+ | 1.25x |
| Skull | 250+ | 1.5x |
| Emerald | 500+ | 2x |
| Crown | 1,000+ | 2.5x |
| Diamond | 2,000+ | 3x |

The server pays from `tiers` in `VaultDuels.js`. The client shows the same table from `ScoreTier.cs`. Change both together; the Cloud Code tests fail when they differ. Endless cash has no tier bonus.

Every finished seeded run is eligible for publication for three days. Friend challenges restrict the original invitation to its recipient. The leaderboard keeps the best score while the private board keeps multiple scores per player. Each failed challenge creates a separate reward. Home checks the PostBox on entry and every 45 seconds. Claiming a reward saves a receipt before sending, so an interrupted claim can resume. Round payments and defense claims have independent receipt keys.

To check settlement, start with a known wallet balance. Cash out and buy an upgrade. Check that the next board shows the remainder and that the wallet is unchanged. Bank after the next round and verify that Home shows a single credit. Repeat with overflow on the second board and verify that the wallet stays unchanged. Start a fresh run and check for round one with no perks. In a seeded match check that Cash Out is absent.

## Transitions

`VaultTransitions.cs` owns every change of view. `Turn` and `Back` roll a quick shutter between pages. Entering or leaving the game and starting, losing, banking or abandoning a run close the vault doors and play a short scene. Click or press a key to shorten a scene. The new page or board is built while the screen is covered, so call `Go` rather than building a page directly.

The doors, shutter slats, wheel, bank slot, duel cards and bills are Blender renders in `Assets/Resources/Transition`. Rebuild them with `uv run --python 3.13 --with bpy==5.3.1 ArtSource/transitions.py`.

## Rewarded ads

`RewardedAds.cs` shows ads through Unity LevelPlay on Android and iOS. Put the app keys and rewarded ad unit ids from the LevelPlay dashboard in `Assets/Resources/AdConfig.json`. Without them, the Editor and development builds show a three second test ad, and release builds make no offer. Set up consent and child-directed flags before a store release.

## Online configuration

The existing boot flow selects the production UGS environment. In the same environment, enable anonymous and Unity Player Accounts authentication, Friends, Cloud Save, Cloud Code and a descending **Keep Best** leaderboard with ID `Suika`. The client stores its cash, upgrades, badge, controls and upload queue per player on this device. Online personal bests also load from the leaderboard. Scores without compatible seed and version metadata are visible but cannot be challenged.

Before deploying `Assets/CloudCode/VaultDuels.js`, provision a private Cloud Save game data record with custom ID `vault_v2` and key `duels` containing the JSON array `[]`. Initialize it only once. The script requires the returned write lock for each update. Publish as `VaultDuels` with the five in-script parameters. Run `node --test CloudCode/VaultDuels.test.js` for the simulated storage tests.

For a two-player check, use separate signed-in accounts. Publish 100 points on an empty board with player A. Player B should see the same seed and target 100. A score of 110 gives B $275. Repeat on a new seed with A scoring 100 and B scoring 90. B gets $90 and A can claim $187 in PostBox once. For a direct challenge, use Friends and finish the publishing round first.

Deploy the updated endpoint and matching client together. The action names are `rivals`, `find`, `challenge`, `invite`, `finish`, `list`, `inbox` and `claim`. An older endpoint without `rivals` leaves the Rivals and Friends walls empty and pays without tier bonuses. Finish and claim use the existing id parameter to carry the attempt ID and a per-request receipt separated by a colon. The development board holds 500 records, retained for 30 days after the three-day publication or attempt window. Uncollected mail expires with its challenge record. The server checks identity, seed, score bounds, claims and retries. It trusts client scores within those bounds. Cash and receipts are device-local, so reinstalling does not restore a wallet.

## Design and original milestones (historical)

Windows x64 is the development target. Use a portrait 9:16 play area with pillarboxing on wide displays. The release design targets portrait phones. This plan updates the prototype priorities in Assets/Code/plan.md.

![Handmade vault reference](NightVault.png)

## Art direction

Build the case from layered navy card with scuffed amber paint. Reserve cyan for aim and red for overflow. Keep torn edges inside the visual silhouette so players can judge collisions. Use a quiet recessed field and a high-contrast UI Toolkit score, best, target and preview. Keep numbers live. Reuse the exact token art for the preview.

The interface uses Knewave for titles, buttons and cash, and Anton for reading text. Both are OFL fonts in `Assets/Resources/Fonts`. Draw panels with `StreetPanel`, not borders and rounded corners. Use `VaultPanel` for anything made of steel, brass or paper: the box room, its boxes and slips, and the vault doors. Print effects use flat key colors and halftone dots, never soft fades. They live in `StreetFx.shader` and react to merges, combos, sprays and overflow. "Print effects: Calm" in Upgrades removes the screen distortion.

| Existing tier | Proposed artwork | Configured points |
| --- | --- | --- |
| 0 | Copper star | 1 |
| 1 | Silver crescent | 2 |
| 2 | Gold sun | 3 |
| 3 | Teal roll with one stripe | 4 |
| 4 | Plum roll with two stripes | 5 |
| 5 | Amber roll with three stripes | 10 |

The extra purple coin and 5¢ preview in the sketch are illustrative. Check roll silhouettes against the actual cylinder projection. Start with a shared atlas and material, baked shadows and simple mesh faces. Test at 360 logical pixels wide and in grayscale.

## Windows milestone 1 · Reproducible challenge

1. Keep prefab, size, scoring, visual key and spawn eligibility in SuikaGameConfigData. Validate tier references when baking. Extend the existing baked tier buffer. Keep mutable run state separate from authored rules.
2. Make casual start, challenge and restart use one ECS transition. Clear old items, queued score events, warnings, preview and spawn index before enabling input. Record the effective unsigned seed, rules version, mode and target once. Disable mid-run seed edits. Disable challenges for incompatible or missing metadata.
3. Replace the short repeating three-tier pattern in DropperSpawnSequenceService with a versioned integer hash of seed and index. Preview and spawn share one lookup. Keep legacy sequences identifiable. Equal inputs must yield equal tiers across devices. Physics outcomes depend on placement.
4. Feed keyboard and mouse actions into the same aim and drop commands as mobile input. Keep physics and merge processing in fixed-step ECS systems. Use Burst jobs for parallel work and command buffers for structural changes. Aggregate points once per simulation step. UI Toolkit and managed service adapters consume snapshots and events.
5. Finish once after pending scores settle. Pass the actual run seed and score through a single completion path. Update local best and queue one submission. Consolidate direct leaderboard calls and MatchComplete listeners to avoid duplicate writes. Discard abandoned runs.

**Acceptance** — Launch two Windows clients with separate profiles. Compare 100 preview and drop pairs on the same seed, including after a restart. Check a second seed produces a different sequence. Challenge a saved entry and inspect the submitted seed. Confirm a stale leaderboard response cannot overwrite the challenge target. Quit mid-run and confirm no award.

## Milestone 2 · Async duels

Use UGS Authentication for identity, Friends for invitations, Cloud Code for match creation and settlement, protected Cloud Save records for persistence and Leaderboards for published scores. Each player can finish while the other is offline. Exchange a match ID, rules version, seed and results. Reserve Unity Netcode replicated worlds and Relay for a future simultaneous mode.

Bind each attempt to its authenticated player and match. Validate membership, expiry, rules and score bounds on the server. Treat client scores as untrusted. Define stronger score verification before ranked rewards. Persist pending finished attempts across connection loss. Deduplicate retries by match and player. Resolve once when both valid results arrive and record payout before publishing rankings.

Use the brief’s winner bonus of (winner − loser) / loser for positive losing scores. Proposed defaults for ties and zero denominators give no bonus. Confirm rounding, expiry and bonus limits before implementation. Keep the points leaderboard independent of the currency wallet.

## Milestone 3 · Mobile and rewards

Add calibrated gyro aim, accelerometer shake with a cooldown, and touch fallback. Check sensor availability, safe areas, pause/resume, low connectivity and interrupted submissions on physical phones. Profile the fullest board and the configured 100-body burst with Unity Profiler and Burst enabled. Track frame time, allocations, physics cost and draw calls against a provisional 60 fps budget.

Define drop points and overflow cash-out values in the rules asset. Count chains by originating drop. Award one Credit Shard per qualifying chain and Wombo Combo after ten in a run. Keep preview access equal in duels. Decide on casual preview costs and speed upgrades separately.

## Project references

Reviewed Packages/packages-lock.json, the installed Unity Netcode guide choose-network-topology.md, SuikaGameConfig.asset, DropperSystem.cs, SuikaUISystem.cs and LeaderboardManager.cs. The current editor is 7000.0.0b2. Recheck package compatibility when changing editor versions.
