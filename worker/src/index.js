// Thư viện chung SMass. Worker giữ quyền vào R2 qua binding, app không chứa khóa R2.
const json = (data, status = 200) => Response.json(data, { status });

const hex = (buf) => [...new Uint8Array(buf)].map((b) => b.toString(16).padStart(2, "0")).join("");
const sha = async (data) => hex(await crypto.subtle.digest("SHA-256", typeof data === "string" ? new TextEncoder().encode(data) : data));

// Mã giáo xứ chỉ lưu dạng băm, lộ kho cũng không lấy lại được mã
async function parishOf(req, env) {
  const code = (req.headers.get("Authorization") || "").replace(/^Bearer /, "");
  if (!code) return null;
  const o = await env.BUCKET.get("parish/" + (await sha(code)));
  return o ? await o.json() : null;
}

async function register(req, env) {
  const body = await req.json().catch(() => ({}));
  if (!env.REGISTER_KEY || body.key !== env.REGISTER_KEY) return json({ error: "Sai mật khẩu đăng ký" }, 403);
  const name = String(body.name || "").trim().slice(0, 100);
  if (!name) return json({ error: "Thiếu tên giáo xứ" }, 400);
  const code = hex(crypto.getRandomValues(new Uint8Array(24)));
  const id = crypto.randomUUID();
  await env.BUCKET.put("parish/" + (await sha(code)), JSON.stringify({ id, name }));
  return json({ code, id, name }, 201);
}

const MAX = 10 * 1024 * 1024;
// Mức miễn phí R2 khoảng 10 GB: cảnh báo từ 8 GB, ngừng nhận từ 9,5 GB
const WARN = 8e9, STOP = 9.5e9;

// Đọc mục lục zip: chỉ nhận .pptx thật, không macro. Trả về lý do từ chối hoặc null.
async function checkPptx(buf) {
  const v = new DataView(buf), dec = new TextDecoder();
  let end = buf.byteLength - 22;
  while (end >= 0 && v.getUint32(end, true) !== 0x06054b50) end--;
  if (end < 0) return "Không phải file .pptx";
  let p = v.getUint32(end + 16, true), types = null, deck = false;
  for (let i = v.getUint16(end + 10, true); i > 0; i--) {
    if (v.getUint32(p, true) !== 0x02014b50) return "File bị hỏng";
    const n = v.getUint16(p + 28, true);
    const name = dec.decode(new Uint8Array(buf, p + 46, n)).toLowerCase();
    if (name.includes("vbaproject") || name.startsWith("ppt/activex/") || name.startsWith("ppt/embeddings/")) return "File có macro hoặc đối tượng nhúng";
    if (name === "ppt/presentation.xml") deck = true;
    if (name === "[content_types].xml") types = { method: v.getUint16(p + 10, true), size: v.getUint32(p + 20, true), at: v.getUint32(p + 42, true) };
    p += 46 + n + v.getUint16(p + 30, true) + v.getUint16(p + 32, true);
  }
  if (!deck || !types || types.size > 200000) return "Không phải file .pptx";
  const start = types.at + 30 + v.getUint16(types.at + 26, true) + v.getUint16(types.at + 28, true);
  let data = new Blob([new Uint8Array(buf, start, types.size)]);
  if (types.method === 8) data = await new Response(data.stream().pipeThrough(new DecompressionStream("deflate-raw"))).blob();
  return /macroenabled|vbaproject/i.test(await data.text()) ? "File có macro" : null;
}

// POST /songs = bài mới; PUT /songs/<id> = sửa, chỉ giáo xứ đã đăng
async function upload(req, env, parish, url, id) {
  const title = (url.searchParams.get("title") || "").trim().slice(0, 200);
  if (!title) return json({ error: "Thiếu tên bài" }, 400);
  if (id) {
    const old = await env.BUCKET.head("songs/" + id);
    if (!old) return json({ error: "Không có bài này" }, 404);
    if (old.customMetadata.owner !== parish.id) return json({ error: "Chỉ giáo xứ đã đăng mới sửa được" }, 403);
  }
  if (Number(req.headers.get("Content-Length")) > MAX) return json({ error: "File quá 10 MB" }, 413);
  const buf = await req.arrayBuffer();
  if (buf.byteLength > MAX) return json({ error: "File quá 10 MB" }, 413);
  const bad = await checkPptx(buf).catch(() => "File bị hỏng");
  if (bad) return json({ error: bad }, 415);
  const used = (await keys(env, "songs/")).reduce((sum, o) => sum + o.size, 0) + buf.byteLength;
  if (used > STOP) return json({ error: "Thư viện chung đã gần đầy, tạm ngừng nhận bài" }, 507);
  const key = id || crypto.randomUUID();
  const meta = { title, owner: parish.id, parish: parish.name, hash: await sha(buf), updated: new Date().toISOString() };
  await env.BUCKET.put("songs/" + key, buf, { customMetadata: meta });
  return json({ id: key, ...meta, warning: used > WARN ? `Thư viện chung đã dùng ${(used / 1e9).toFixed(1)}/10 GB` : null }, id ? 200 : 201);
}

const PAGE = `<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width"><title>Quản trị SMass</title>
<input id=k type=password placeholder="Mật khẩu quản trị"><button id=go>Xem</button><ul id=l></ul>
<script>
const api=(p,m)=>fetch('/admin/api'+p,{method:m||'GET',headers:{Authorization:'Bearer '+k.value}});
async function load(){const r=await api('');if(!r.ok)return alert('Sai mật khẩu');l.textContent='';
for(const s of (await r.json()).songs){const li=document.createElement('li');li.textContent=s.title+' · '+s.parish+' · '+s.reports.join('; ')+' ';
for(const [t,m] of [[s.hidden?'Hiện lại':'Ẩn',s.hidden?'PATCH':'PUT'],['Xóa','DELETE']]){const b=document.createElement('button');b.textContent=t;
b.onclick=async()=>{if(m!='DELETE'||confirm('Xóa hẳn?')){await api('/'+s.id,m);load()}};li.append(b)}l.append(li)}}
go.onclick=load;
</script>`;

const keys = async (env, prefix) => {
  const out = [];
  let cursor;
  do {
    const r = await env.BUCKET.list({ prefix, cursor, include: ["customMetadata"] });
    out.push(...r.objects);
    cursor = r.truncated ? r.cursor : undefined;
  } while (cursor);
  return out;
};

async function admin(req, env, url) {
  if (!env.ADMIN_KEY || req.headers.get("Authorization") !== "Bearer " + env.ADMIN_KEY) return json({ error: "Sai mật khẩu" }, 403);
  const id = url.pathname.split("/")[3];
  if (req.method === "PUT") await env.BUCKET.put("hidden/" + id, "1");
  if (req.method === "PATCH") await env.BUCKET.delete("hidden/" + id);
  if (req.method === "DELETE") await env.BUCKET.delete("songs/" + id);
  if (req.method !== "GET") return json({ ok: true });
  const hidden = new Set((await keys(env, "hidden/")).map((o) => o.key.slice(7)));
  const reports = await keys(env, "report/");
  const songs = (await keys(env, "songs/")).map((o) => {
    const sid = o.key.slice(6);
    return { id: sid, ...o.customMetadata, hidden: hidden.has(sid), reports: reports.filter((r) => r.key.startsWith("report/" + sid + "/")).map((r) => r.customMetadata.reason) };
  });
  songs.sort((a, b) => b.reports.length - a.reports.length);
  return json({ songs });
}

async function list(env, url) {
  const hidden = new Set((await keys(env, "hidden/")).map((o) => o.key.slice(7)));
  const r = await env.BUCKET.list({ prefix: "songs/", cursor: url.searchParams.get("cursor") || undefined, include: ["customMetadata"] });
  return json({ songs: r.objects.filter((o) => !hidden.has(o.key.slice(6))).map((o) => ({ id: o.key.slice(6), size: o.size, ...o.customMetadata })), cursor: r.truncated ? r.cursor : null });
}

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (req.method === "GET" && url.pathname === "/") return json({ ok: true, name: "SMass" });
    if (req.method === "GET" && url.pathname === "/admin") return new Response(PAGE, { headers: { "Content-Type": "text/html; charset=utf-8" } });
    if (/^\/admin\/api(\/[0-9a-f-]{36})?$/.test(url.pathname)) return admin(req, env, url);
    if (req.method === "POST" && url.pathname === "/register") return register(req, env);
    const parish = await parishOf(req, env);
    if (!parish) return json({ error: "Thiếu hoặc sai mã giáo xứ" }, 401);
    if (req.method === "GET" && url.pathname === "/me") return json(parish);
    const rep = url.pathname.match(/^\/songs\/([0-9a-f-]{36})\/report$/);
    if (rep && req.method === "POST") {
      if (!(await env.BUCKET.head("songs/" + rep[1]))) return json({ error: "Không có bài này" }, 404);
      const reason = ((await req.json().catch(() => ({}))).reason || "Báo lỗi").slice(0, 300);
      await env.BUCKET.put(`report/${rep[1]}/${parish.id}`, "1", { customMetadata: { reason: `${parish.name}: ${reason}` } });
      return json({ ok: true });
    }
    const m = url.pathname.match(/^\/songs(?:\/([0-9a-f-]{36}))?$/);
    if (m) {
      const id = m[1];
      if (req.method === "POST" && !id) return upload(req, env, parish, url);
      if (req.method === "PUT" && id) return upload(req, env, parish, url, id);
      if (req.method === "GET" && !id) return list(env, url);
      if (req.method === "GET") {
        const o = await env.BUCKET.get("songs/" + id);
        if (o) return new Response(o.body, { headers: { "Content-Type": "application/octet-stream" } });
      }
    }
    return json({ error: "Không có đường dẫn này" }, 404);
  },
};
