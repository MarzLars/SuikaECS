const { test } = require("node:test");
const assert = require("node:assert/strict");
const vm = require("node:vm");
const fs = require("node:fs");

function setup() {
    let data = [], lock = 1, now = 0;
    class DataApi {
        async getPrivateCustomItems() {
            return { data: { results: [{ value: structuredClone(data), writeLock: lock }] } };
        }
        async setPrivateCustomItem(project, board, item) {
            if (item.writeLock !== lock) throw { response: { status: 409 } };
            lock++;
            data = item.value;
        }
    }
    const sandbox = { module: {}, require: () => ({ DataApi }), Date: { now: () => now } };
    vm.runInNewContext(fs.readFileSync(__dirname + "/../Assets/CloudCode/VaultDuels.js", "utf8"), sandbox);
    const request = (playerId, action, id = "", seed = 0, score = 0) => sandbox.module.exports({
        context: { playerId }, params: { version: 2, action, id, seed, score }
    });
    return { request, expire: () => now += 4 * 86400000 };
}

test("concurrent matchmaking and settlement retry use one shared seed", async () => {
    const { request } = setup();
    const [[a], [b]] = await Promise.all([request("alice", "find"), request("bobby", "find")]);
    assert.equal(a.id, b.id);
    assert.equal(a.seed, b.seed);
    const finish = (player, score) => request(player, "finish", a.id, a.seed, score);
    await assert.rejects(finish("other", 100));
    await assert.rejects(request("alice", "finish", a.id, 0, 110));
    await assert.rejects(finish("alice", -1));
    await Promise.all([finish("alice", 110), finish("bobby", 100)]);
    assert.equal((await finish("alice", 110))[0].bonus, 11);
    assert.equal((await finish("bobby", 100))[0].bonus, 0);
    await assert.rejects(finish("alice", 200));
});

test("friends, ties, zero scores and expiry", async () => {
    const { request, expire } = setup();
    for (const low of [0, 50]) {
        const [match] = await request("alice", "invite", "bobby");
        assert.equal((await request("bobby", "list"))[0].id, match.id);
        await request("alice", "finish", match.id, match.seed, low);
        const [result] = await request("bobby", "finish", match.id, match.seed, 50);
        assert.equal(result.bonus, 0);
    }
    const [last] = await request("alice", "find");
    expire();
    assert.equal((await request("alice", "finish", last.id, last.seed, 9))[0].expired, true);
});
