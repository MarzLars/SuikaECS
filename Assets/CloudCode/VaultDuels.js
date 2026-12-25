// Unity Cloud Code script. The private board is provisioned once with a write lock.
const { DataApi } = require("@unity-services/cloud-save-1.4");

const day = 86400000;
const boardId = "vault_v2";
const key = "duels";

function settle(match) {
    const [first, second] = match.scores;
    if (first === null || second === null || match.bonuses) return;
    const winner = first > second ? 0 : 1;
    const high = Math.max(first, second);
    const low = Math.min(first, second);
    match.bonuses = [0, 0];
    if (low > 0) match.bonuses[winner] = Math.floor(high * (high - low) / low);
}

function processRequest(matches, player, params, now) {
    const { action, version, id, score, seed } = params;
    if (!player || version !== 2) throw Error("Update required");
    const active = match => match.expires > now && !match.bonuses;
    const mine = match => match.players.includes(player);
    if (action === "finish") {
        const match = matches.find(row => row.id === id && mine(row));
        if (!match || match.seed !== seed || match.version !== version)
            throw Error("Invalid attempt");
        const side = match.players.indexOf(player);
        if (!Number.isSafeInteger(score) || score < 0 || score > 1000000) throw Error("Invalid score");
        if (match.scores[side] !== null) {
            if (match.scores[side] !== score) throw Error("Result already recorded");
        } else if (active(match)) {
            match.scores[side] = score;
            settle(match);
        }
    } else if (action === "find" || action === "invite") {
        const direct = action === "invite";
        if (direct && (id === player || !/^[a-zA-Z0-9_-]{5,64}$/.test(id))) throw Error("Invalid opponent");
        const open = matches.filter(active);
        const existing = open.find(row => mine(row) &&
            (direct ? row.players.includes(id) : !row.direct && row.scores[row.players.indexOf(player)] === null));
        if (!existing) {
            const waiting = !direct && open.find(row => !row.direct && !mine(row) && !row.players[1]);
            if (waiting) waiting.players[1] = player;
            else {
                if (matches.length >= 500 || open.filter(mine).length >= 12) throw Error("Queue full");
                const value = 1 + Math.floor(Math.random() * 2147483646);
                matches.push({
                    id: now.toString(36) + "-" + value.toString(36),
                    version, seed: value, expires: now + 3 * day, direct,
                    players: [player, direct ? id : null], scores: [null, null]
                });
            }
        }
    } else if (action !== "list") throw Error("Unknown action");

    return matches.filter(mine).reverse().map(match => {
        const side = match.players.indexOf(player);
        return {
            id: match.id, version: match.version, seed: match.seed,
            mine: match.scores[side] ?? -1, theirs: match.scores[1 - side] ?? -1,
            opponent: match.players[1 - side] || "",
            bonus: match.bonuses ? match.bonuses[side] : 0,
            expired: !match.bonuses && match.expires <= now
        };
    });
}

module.exports = async ({ context, params }) => {
    const { projectId, serviceToken, playerId } = context;
    const api = new DataApi({ accessToken: serviceToken });
    for (let attempt = 0; attempt < 4; attempt++) {
        const response = await api.getPrivateCustomItems(projectId, boardId, [key]);
        const item = response.data.results[0];
        if (!item || !item.writeLock) throw Error("Provision the private duel board first");
        const now = Date.now();
        const matches = item.value.filter(row => row.expires + 30 * day > now);
        const result = processRequest(matches, playerId, params, now);
        if (params.action === "list") return result;
        try {
            await api.setPrivateCustomItem(projectId, boardId, { key, value: matches, writeLock: item.writeLock });
            return result;
        } catch (error) {
            if (error.response?.status !== 409 || attempt === 3) throw error;
        }
    }
};

module.exports.params = {
    action: "String",
    version: "Numeric",
    id: "String",
    score: "Numeric",
    seed: "Numeric"
};
