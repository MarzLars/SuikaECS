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

async function play(request, player, score) {
    const [round] = await request(player, "find");
    const [result] = await request(player, "finish", round.id, round.seed, score);
    return result;
}

test("no opponent gives 1x, strict win gives 2x, both scores stay published", async () => {
    const { request } = setup();
    const a = await play(request, "alice", 100);
    assert.equal(a.theirs, -1);
    assert.equal(a.payout, 100);
    const b = await play(request, "bobby", 120);
    assert.equal(b.seed, a.seed);
    assert.equal(b.theirs, 100);
    assert.equal(b.payout, 240);
    assert.equal((await request("alice", "inbox")).length, 0);
    const next = await play(request, "alice", 60);
    assert.notEqual(a.seed, next.seed);
    assert.equal(next.payout, 60);
    assert.equal((await request("alice", "list")).length, 2);
    const [target] = await request("carol", "challenge", b.id);
    assert.equal(target.theirs, 120);
    assert.equal(target.seed, a.seed);
    await assert.rejects(request("alice", "challenge", a.id));
    await assert.rejects(request("bobby", "challenge", a.id));
});

test("concurrent challengers generate independent defense mail, never duplicate on finish retry", async () => {
    const { request } = setup();
    const a = await play(request, "alice", 101);
    const [b,c] = await Promise.all([play(request, "bobby", 50), play(request, "carol", 0)]);
    assert.equal(b.payout, 50);
    assert.equal(c.payout, 0);
    assert.equal(b.seed, a.seed);
    assert.equal(c.seed, a.seed);
    await request("bobby", "finish", b.id, b.seed, 50);
    const inbox = await request("alice", "inbox");
    assert.equal(inbox.length, 2);
    assert.ok(inbox.every(r => r.bonus === 151 && r.mine === 101));
    const first = b.id + ":" + "a".repeat(32);
    const second = b.id + ":" + "b".repeat(32);
    await assert.rejects(request("carol", "claim", first));
    const claims = await Promise.all([request("alice", "claim", first), request("alice", "claim", second)]);
    assert.equal(claims.flat().length, 1);
    const receipt = claims[0].length ? first : second;
    assert.equal((await request("alice", "claim", receipt))[0].bonus, 151);
    assert.equal((await request("alice", "inbox")).length, 1);
});

test("open attempts are resumable, unscored attempts never become targets, ties pay base", async () => {
    const { request, expire } = setup();
    const [[a],[b]] = await Promise.all([request("alice","find"),request("bobby","find")]);
    assert.equal(a.theirs, -1);
    assert.equal(b.theirs, -1);
    assert.equal((await request("alice","find"))[0].id, a.id);
    await assert.rejects(request("other", "finish", a.id, a.seed, 100));
    await assert.rejects(request("alice", "finish", a.id, 0, 100));
    await assert.rejects(request("alice", "finish", a.id, a.seed, -1));
    const id = a.id + ":" + "c".repeat(32);
    for (let i=0;i<2;i++) assert.equal((await request("alice", "finish", id, a.seed, 100))[0].payout,100);
    assert.equal((await request("alice", "finish", a.id, a.seed, 100))[0].payout,0);
    await assert.rejects(request("alice", "finish", id, a.seed, 110));
    assert.equal((await play(request, "carol", 100)).payout, 100);
    assert.equal((await request("alice","inbox")).length,0);
    expire();
    assert.equal((await request("bobby","finish",b.id,b.seed,1))[0].expired,true);
    assert.equal((await request("david","find"))[0].theirs,-1);
});

test("direct invitations only expose completed targets to the intended opponent", async () => {
    const { request } = setup();
    const [a] = await request("alice", "invite", "bobby");
    assert.equal((await request("bobby","list")).length,0);
    await request("alice","finish",a.id,a.seed,50);
    await assert.rejects(request("carol","challenge",a.id));
    const [invite] = await request("bobby","list");
    assert.ok(invite.invitation);
    const [attempt] = await request("bobby","challenge",invite.id);
    assert.equal(attempt.theirs,50);
    assert.equal((await request("bobby","finish",attempt.id,attempt.seed,51))[0].payout,102);
});test("a defense uses the published score, not a prior double payout", async () => {
    const { request } = setup();
    await play(request, "alice", 10);
    const posted = await play(request, "bobby", 20);
    assert.equal(posted.payout, 40);
    const [challenge] = await request("carol", "challenge", posted.id);
    const [loss] = await request("carol", "finish", challenge.id, posted.seed, 19);
    assert.equal(loss.payout, 19);
    const [reward] = await request("bobby", "inbox");
    assert.equal(reward.bonus, 30);
    assert.equal((await request("alice", "inbox")).length, 0);
});

test("zero is a real target, and either of two published scores can be challenged", async () => {
    const { request } = setup();
    const first = await play(request, "alice", 0);
    const second = await play(request, "alice", 30);
    const [a] = await request("bobby", "challenge", first.id);
    const [b] = await request("bobby", "challenge", second.id);
    assert.equal(a.theirs, 0);
    assert.equal(b.theirs, 30);
    assert.equal((await request("bobby","finish",a.id,a.seed,1))[0].payout,2);
    assert.equal((await request("bobby","finish",b.id,b.seed,30))[0].payout,30);
    assert.equal((await request("alice","inbox")).length,0);
});
