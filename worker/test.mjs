// Chạy: node test.mjs deck.pptx macro.pptx
import fs from "node:fs";
import assert from "node:assert";
import w from "./src/index.js";
const db = new Map();
const obj = (k) => { const v = db.get(k); return v && { key: k, size: v.d.length, customMetadata: v.m, body: v.d, json: async () => JSON.parse(v.d) }; };
const env = { REGISTER_KEY: "k", BUCKET: {
  put: async (k, d, o) => db.set(k, { d: typeof d === "string" ? d : Buffer.from(d), m: o?.customMetadata }),
  get: async (k) => obj(k), head: async (k) => obj(k),
  list: async ({ prefix }) => ({ objects: [...db.keys()].filter((k) => k.startsWith(prefix)).map(obj), truncated: false }) } };
const call = (path, method = "GET", body, code) => w.fetch(new Request("https://x" + path, { method, body, headers: code ? { Authorization: "Bearer " + code } : {} }), env);
const reg = async () => (await (await call("/register", "POST", JSON.stringify({ key: "k", name: "Giáo xứ" }))).json()).code;
const [good, macro] = process.argv.slice(2).map((f) => fs.readFileSync(f));
assert.equal((await call("/songs")).status, 401);
assert.equal((await call("/register", "POST", '{"key":"sai","name":"a"}')).status, 403);
const a = await reg(), b = await reg();
const r = await call("/songs?title=Bài", "POST", good, a);
assert.equal(r.status, 201);
const { id } = await r.json();
assert.equal((await call("/songs/" + id + "?title=x", "PUT", good, b)).status, 403);
assert.equal((await call("/songs/" + id + "?title=x", "PUT", good, a)).status, 200);
assert.equal((await call("/songs?title=m", "POST", macro, a)).status, 415);
assert.equal((await call("/songs?title=m", "POST", "abc", a)).status, 415);
assert.equal((await (await call("/songs", "GET", null, b)).json()).songs.length, 1);
assert.equal((await call("/songs/" + id, "GET", null, b)).status, 200);
console.log("ĐẠT tất cả");
