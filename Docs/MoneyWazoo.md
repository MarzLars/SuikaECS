# Money Wazoo · Night Vault

## Running the game

Open `Assets/Scenes/Suika/InitBoot.unity` and enter Play Mode. Choose offline play for a local profile or sign in for online features. The board fits a portrait region inside a Windows window. Aim with A/D or the arrows, then press Space. Mouse movement aims and releasing the left button drops. On a phone, drag and release, or enable motion and use tilt and shake. Center recalibrates tilt. Leave abandons the current run.

In the Editor you can also press Play directly from `MergeGame.unity` for an offline session.

Two Unity 7000.0.0b2 faults shape the setup. Burst-compiled sphere contacts produce NaN positions, so small coins use a cylinder collider facing the camera. The first Play of an Editor session can also stop on an allocation error; press Play again, or turn off Jobs > Burst > Enable Compilation and restart the Editor.

The casual seed field accepts an unsigned number. Zero chooses a fresh seed. The game awards one point per drop by default, then merge points and a final cash-out for remaining playable items. A second merge from the same originating drop earns a combo. Ten combos in one run unlock Wombo Combo. Shards buy permanent casual preview and a switchable fast drop. Fast runs stay local. Competitive play always shows the preview and uses normal speed.

## Online configuration

The existing boot flow selects the production UGS environment. In the same environment, enable anonymous and Unity Player Accounts authentication, Friends, Cloud Save, Cloud Code and a descending **Keep Best** leaderboard with ID `Suika`. The client stores its bank, shards, badge, controls and upload queue per player on this device. Online personal bests also load from the leaderboard. Scores without compatible seed and version metadata are visible but cannot be challenged.

Before deploying `Assets/CloudCode/VaultDuels.js`, provision a private Cloud Save game data record with custom ID `vault_v2` and key `duels` containing the JSON array `[]`. Initialize it only once. The script requires the returned write lock for each update. Publish as `VaultDuels` with the five in-script parameters. Run `node --test CloudCode/VaultDuels.test.js` for the simulated storage tests.

For a two-player check, use separate signed-in accounts. Select Find a match on each, finish in either order and refresh Duels. For a direct invitation, exchange player IDs in Friends and accept the request. A 110–100 finish awards the winner 11 extra bank credits. Ties and zero losing scores award zero extra credits. A result can retry after disconnection. The service retains three-day matches for 30 more days. This small development board holds 500 records. The server checks identity, match, seed, score bounds, expiry and retries. It trusts client scoring within those bounds. The bank is device-local and accepts each bonus once per local profile.

## Design and original milestones

Windows x64 is the development target. Use a portrait 9:16 play area with pillarboxing on wide displays. The release design targets portrait phones. This plan updates the prototype priorities in Assets/Code/plan.md.

![Handmade vault reference](NightVault.png)

## Art direction

Build the case from layered navy card with scuffed amber paint. Reserve cyan for aim and red for overflow. Keep torn edges inside the visual silhouette so players can judge collisions. Use a quiet recessed field and a high-contrast UI Toolkit score, best, target and preview. Keep numbers live. Reuse the exact token art for the preview.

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
