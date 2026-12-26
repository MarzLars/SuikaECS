// Unity Cloud Code. One record per attempt. A completed attempt is also a publication.
// The target is frozen when the challenger accepts so its expiry cannot change the deal.
const { DataApi } = require("@unity-services/cloud-save-1.4");
const day = 86400000;
const boardId = "vault_v2";
const key = "duels";
// Score floor and payout percentage per tier. Keep in step with ScoreTier.cs; the tests compare them.
const tiers = [[0, 100], [100, 125], [250, 150], [500, 200], [1000, 250], [2000, 300]];
const bonus = score => tiers.filter(t => score >= t[0]).pop()[1];

function processRequest(board, player, params, now) {
    const { action, version, id = "", score, seed } = params;
    if (!player || version !== 2) throw Error("Update required");
    const rows = board.filter(r => r.owner && r.version === version);
    const mine = rows.filter(r => r.owner === player);
    const live = r => r.expires > now;
    const finished = r => r.score !== null;
    const tried = new Set(mine.map(r => r.seed));
    const eligible = r => live(r) && finished(r) && r.owner !== player &&
        (!r.invited || r.invited === player) && !tried.has(r.seed);
    const summary = r => ({
        format: 3, id: r.id, version, seed: r.seed, mine: r.score ?? -1, theirs: r.target,
        opponent: r.rival || r.invited || "", expired: !live(r), payout: r.payout || 0,
        direct: !!r.invited
    });
    const mail = r => ({
        id: r.id, seed: r.seed, mine: r.target, theirs: r.score, opponent: r.owner,
        bonus: r.reward, claimed: !!r.claim
    });
    if (action === "inbox") {
        return rows.filter(r => r.rival === player && r.reward > 0 && !r.claim).reverse().map(mail);
    }
    if (action === "claim") {
        const [attempt, token] = id.split(":");
        const r = rows.find(row => row.id === attempt && row.rival === player && row.reward > 0);
        if (!/^[a-f0-9]{32}$/.test(token || "")) throw Error("Invalid reward");
        if (!r && !board.some(row => row.id === attempt)) return [];
        if (!r) throw Error("Invalid reward");
        // Only the original receipt can recover a lost response.
        if (r.claim && r.claim !== token) return [];
        r.claim = token;
        return [mail(r)];
    }
    if (action === "rivals") {
        // One box per player: their best score this player can still challenge, invitations first.
        const best = new Map();
        for (const r of rows.filter(eligible)) {
            const old = best.get(r.owner);
            if (!old || !!r.invited > !!old.invited || (!!r.invited === !!old.invited && r.score > old.score))
                best.set(r.owner, r);
        }
        return [...best.values()].sort((a, b) => b.score - a.score)
            .map(r => ({ ...summary(r), mine: -1, theirs: r.score, opponent: r.owner, payout: 0 }));
    }
    if (action === "list") {
        const invitations = rows.filter(r => r.invited === player && eligible(r))
            .map(r => ({ ...summary(r), invitation: true, mine: -1, theirs: r.score, opponent: r.owner }));
        return [...invitations, ...mine.filter(live).reverse().map(summary)];
    }
    if (action === "finish") {
        const [attempt, receipt] = id.split(":");
        let r = mine.find(row => row.id === attempt);
        // Allow an in-flight v2 upload to finish against its original seed.
        if (!r) {
            const old = board.find(row => row.id === attempt && row.players?.includes(player));
            if (old && old.version === version && old.seed === seed) {
                const side = old.players.indexOf(player);
                r = { id: old.id, owner: player, seed, version, score: old.scores[side],
                    target: old.scores[1-side] ?? -1, rival: old.players[1-side],
                    expires: old.expires, payout: 0 };
                if (!finished(r) && live(r)) board.push(r);
            }
        }
        if (!r || r.seed !== seed) throw Error("Invalid attempt");
        if (!Number.isSafeInteger(score) || score < 0 || score > 1000000) throw Error("Invalid score");
        if (receipt && !/^[a-f0-9]{32}$/.test(receipt)) throw Error("Invalid receipt");
        if (finished(r)) {
            if (r.score !== score) throw Error("Result already recorded");
            return [{ ...summary(r), payout: r.receipt === receipt ? r.payout : 0 }];
        }
        if (!live(r)) return [summary(r)];
        r.score = score;
        r.receipt = receipt;
        r.expires = now + 3 * day;
        // The tier of the score being paid sets the bonus, so a higher score always pays more.
        const win = r.target >= 0 && score > r.target ? 2 : 1;
        r.payout = Math.floor(win * score * bonus(score) / 100);
        // The posting player's base score, never the challenger's payout.
        if (score < r.target) r.reward = Math.floor(3 * r.target * bonus(r.target) / 200);
        return [summary(r)];
    }
    if (!["challenge", "find", "invite"].includes(action)) throw Error("Unknown action");
    const invite = action === "invite";
    if (invite && (id === player || !/^[a-zA-Z0-9_-]{5,64}$/.test(id))) throw Error("Invalid opponent");
    const existing = mine.find(r => live(r) && !finished(r) &&
        (invite ? r.invited === id : action === "challenge" ? r.source === id : !r.invited));
    if (existing) return [summary(existing)];

    let source;
    if (action === "challenge") {
        source = rows.find(r => r.id === id && eligible(r));
        if (!source) throw Error("Score unavailable or already played");
    } else if (!invite) {
        const pool = rows.filter(r => !r.invited && eligible(r));
        source = pool[Math.floor(Math.random() * pool.length)];
    }
    if (board.length >= 500) throw Error("Queue full");
    const value = 1 + Math.floor(Math.random() * 2147483646);
    const r = {
        id: now.toString(36) + "-" + value.toString(36) + "-" + board.length.toString(36),
        version, owner: player, seed: source ? source.seed : value, score: null,
        source: source?.id, rival: source?.owner, target: source?.score ?? -1,
        invited: invite ? id : undefined, expires: now + 3 * day
    };
    board.push(r);
    return [summary(r)];
}

module.exports = async ({ context, params }) => {
    const { projectId, serviceToken, playerId } = context;
    const api = new DataApi({ accessToken: serviceToken });
    for (let attempt = 0; attempt < 4; attempt++) {
        const response = await api.getPrivateCustomItems(projectId, boardId, [key]);
        const item = response.data.results[0];
        if (!item || !item.writeLock) throw Error("Provision the private duel board first");
        const now = Date.now();
        const board = item.value.filter(r => r.expires + 30 * day > now);
        const result = processRequest(board, playerId, params, now);
        if (["list", "inbox", "rivals"].includes(params.action)) return result;
        try {
            await api.setPrivateCustomItem(projectId, boardId, { key, value: board, writeLock: item.writeLock });
            return result;
        } catch (error) {
            if (error.response?.status !== 409 || attempt === 3) throw error;
        }
    }
};

module.exports.params = {
    action: "String", version: "Numeric", id: "String", score: "Numeric", seed: "Numeric"
};
