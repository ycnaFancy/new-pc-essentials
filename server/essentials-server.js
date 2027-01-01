'use strict';
// 新机开荒助手 独立后端（与 dsh-queue 完全分离）
// 端口 8788，仅监听 127.0.0.1，由 Caddy 的 /essentials/* 反代
const http = require('http');
const fs = require('fs');
const path = require('path');

const PORT = parseInt(process.env.PORT || '8788', 10);
const HOST = process.env.HOST || '127.0.0.1';
const REPO = (process.env.REPO || 'ycnaFancy/new-pc-essentials').trim();
const GITHUB_API = (process.env.GITHUB_API || 'https://api.github.com').replace(/\/+$/, '');
const GITHUB_TOKEN = process.env.GITHUB_TOKEN || '';
const DATA_FILE = process.env.DATA_FILE || path.join(__dirname, 'state.json');
const PROMPT_FILE = process.env.PROMPT_FILE || path.join(__dirname, 'essentials-prompt.txt');
const APP_RELEASE_TAG = 'essentials-app';
const STAR_CACHE_SECONDS = parseInt(process.env.STAR_CACHE_SECONDS || '30', 10);
const RELEASES_CACHE_SECONDS = parseInt(process.env.RELEASES_CACHE_SECONDS || '300', 10);

let state = { starUnlocks: {} };
function load() {
  try {
    const raw = fs.readFileSync(DATA_FILE, 'utf8');
    const j = JSON.parse(raw);
    if (j && typeof j === 'object') {
      state = j;
      if (!state.starUnlocks || typeof state.starUnlocks !== 'object' || Array.isArray(state.starUnlocks)) state.starUnlocks = {};
    }
  } catch (e) { /* first run */ }
}
function save() {
  try {
    const tmp = DATA_FILE + '.tmp';
    fs.writeFileSync(tmp, JSON.stringify(state, null, 2), 'utf8');
    fs.renameSync(tmp, DATA_FILE);
  } catch (e) { console.error('[essentials] save failed:', e.message); }
}

function send(res, code, obj) {
  const body = JSON.stringify(obj, null, 2);
  res.writeHead(code, {
    'Content-Type': 'application/json; charset=utf-8',
    'Cache-Control': 'no-store',
    'Access-Control-Allow-Origin': '*',
    'Access-Control-Allow-Headers': 'Content-Type, Authorization',
    'Access-Control-Allow-Methods': 'GET, POST, OPTIONS'
  });
  res.end(body);
}
function readBody(req) {
  return new Promise((resolve) => {
    let buf = '';
    req.on('data', (c) => { buf += c; if (buf.length > 65536) { req.destroy(); resolve({}); } });
    req.on('end', () => { try { resolve(buf ? JSON.parse(buf) : {}); } catch (e) { resolve({}); } });
    req.on('error', () => resolve({}));
  });
}

function ghHeaders() {
  const h = { 'User-Agent': 'new-pc-essentials-server', 'Accept': 'application/vnd.github+json' };
  if (GITHUB_TOKEN) h['Authorization'] = 'Bearer ' + GITHUB_TOKEN;
  return h;
}

// ---- 软件清单（GitHub Releases 代理 + 缓存）----
let relCache = { at: 0, data: null };
let relInflight = null;
async function fetchReleases() {
  if (relCache.data && Date.now() - relCache.at < RELEASES_CACHE_SECONDS * 1000) return relCache.data;
  if (relInflight) return relInflight;
  relInflight = (async () => {
    try {
      const out = [];
      for (let page = 1; page <= 3; page++) {
        const r = await fetch(GITHUB_API + '/repos/' + REPO + '/releases?per_page=100&page=' + page, { headers: ghHeaders() });
        if (!r.ok) throw new Error('github_http_' + r.status);
        const list = await r.json();
        if (!Array.isArray(list)) throw new Error('github_bad_response');
        out.push.apply(out, list.filter(function (x) { return x && x.tag_name !== APP_RELEASE_TAG; }));
        if (list.length < 100) break;
      }
      relCache = { at: Date.now(), data: out };
      return out;
    } catch (e) {
      if (relCache.data) return relCache.data; // 过期缓存兜底
      throw e;
    } finally {
      relInflight = null;
    }
  })();
  return relInflight;
}

// ---- Star 校验 ----
const starCache = new Map(); // loginLower -> { at, found, starred, rateLimited, reset, error }
function starCacheGet(key) {
  const c = starCache.get(key);
  if (!c) return null;
  if (Date.now() - c.at > STAR_CACHE_SECONDS * 1000) { starCache.delete(key); return null; }
  return c;
}
async function githubUserStarred(login) {
  const key = login.toLowerCase();
  const cached = starCacheGet(key);
  if (cached) return cached;
  const repoLower = REPO.toLowerCase();
  let starred = false;
  let found = true;
  try {
    for (let page = 1; page <= 10; page++) {
      const r = await fetch(GITHUB_API + '/users/' + encodeURIComponent(login) + '/starred?per_page=100&page=' + page, { headers: ghHeaders() });
      if (r.status === 404) { found = false; break; }
      if (r.status === 403 || r.status === 429) {
        const rem = r.headers.get('x-ratelimit-remaining');
        if (rem === '0' || r.status === 429) {
          const reset = parseInt(r.headers.get('x-ratelimit-reset') || '0', 10);
          const out = { at: Date.now(), found: true, starred: false, rateLimited: true, reset };
          starCache.set(key, out);
          return out;
        }
        throw new Error('github_http_' + r.status);
      }
      if (!r.ok) throw new Error('github_http_' + r.status);
      const list = await r.json();
      if (!Array.isArray(list)) throw new Error('github_bad_response');
      for (const it of list) {
        const full = it && it.full_name ? String(it.full_name).toLowerCase() : '';
        if (full === repoLower) { starred = true; break; }
      }
      if (starred) break;
      if (list.length < 100) break;
    }
  } catch (e) {
    return { at: Date.now(), found: true, starred: false, error: e && e.message ? e.message : String(e) };
  }
  const out = { at: Date.now(), found, starred };
  starCache.set(key, out);
  return out;
}

const server = http.createServer(async (req, res) => {
  try {
    const u = new URL(req.url, 'http://localhost');
    const p = u.pathname;
    if (req.method === 'OPTIONS') { send(res, 200, { ok: true }); return; }

    if (p === '/health' && req.method === 'GET') {
      send(res, 200, { ok: true, service: 'essentials', uptimeSeconds: Math.floor(process.uptime()), repo: REPO });
      return;
    }

    if (p === '/api/releases' && req.method === 'GET') {
      try {
        const list = await fetchReleases();
        send(res, 200, { ok: true, releases: list });
      } catch (e) {
        send(res, 502, { ok: false, error: 'github_error', message: '获取软件清单失败，请稍后重试' });
      }
      return;
    }

    if (p === '/api/star/check' && req.method === 'POST') {
      const b = await readBody(req);
      const clientId = String(b.clientId || '').slice(0, 80);
      let username = String(b.username || '').trim().replace(/^@+/, '');
      if (!username) { send(res, 400, { ok: false, error: 'invalid_username', message: '请填写 GitHub 用户名' }); return; }
      if (!/^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$/.test(username)) {
        send(res, 400, { ok: false, error: 'invalid_username', message: 'GitHub 用户名格式不正确' });
        return;
      }
      const r = await githubUserStarred(username);
      if (r.rateLimited) {
        send(res, 429, { ok: false, error: 'github_rate_limited', reset: r.reset || 0, message: 'GitHub 查询繁忙，请稍后再试' });
        return;
      }
      if (r.error) { send(res, 502, { ok: false, error: 'github_error', message: 'GitHub 查询失败，请稍后重试' }); return; }
      if (!r.found) {
        send(res, 200, { ok: false, error: 'not_found', message: 'GitHub 用户「' + username + '」不存在，请检查用户名' });
        return;
      }
      if (!r.starred) {
        send(res, 200, { ok: false, error: 'not_starred', login: username, repo: REPO, message: '账号 ' + username + ' 还没有给 ' + REPO + ' 点 Star' });
        return;
      }
      const key = username.toLowerCase();
      const prev = state.starUnlocks[key];
      if (prev) {
        if ((!prev.clientId) && clientId) prev.clientId = clientId;
        if (prev.login) username = prev.login;
        save();
        send(res, 200, { ok: true, login: username, repo: REPO, again: true });
        return;
      }
      state.starUnlocks[key] = { login: username, clientId: clientId, at: Date.now() };
      save();
      console.log('[essentials] star unlock', username, 'client', clientId ? clientId.slice(0, 8) + '…' : '(none)');
      send(res, 200, { ok: true, login: username, repo: REPO, first: true });
      return;
    }

    if (p === '/api/prompt' && req.method === 'POST') {
      const b = await readBody(req);
      let username = String(b.username || '').trim().replace(/^@+/, '');
      if (!username || !/^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$/.test(username)) {
        send(res, 400, { ok: false, error: 'invalid_username', message: 'GitHub 用户名格式不正确' });
        return;
      }
      const prev = state.starUnlocks[username.toLowerCase()];
      if (!prev) {
        send(res, 403, { ok: false, error: 'locked', message: '请先完成 Star 解锁校验' });
        return;
      }
      const r = await githubUserStarred(username);
      if (r.rateLimited) {
        send(res, 429, { ok: false, error: 'github_rate_limited', reset: r.reset || 0, message: 'GitHub 查询繁忙，请稍后再试' });
        return;
      }
      if (r.error) { send(res, 502, { ok: false, error: 'github_error', message: 'GitHub 查询失败，请稍后重试' }); return; }
      if (!r.starred) {
        send(res, 403, { ok: false, error: 'not_starred', message: '账号 ' + username + ' 还没有给 ' + REPO + ' 点 Star' });
        return;
      }
      let prompt = '';
      try { prompt = fs.readFileSync(PROMPT_FILE, 'utf8'); } catch (e) { prompt = ''; }
      if (!prompt.trim()) { send(res, 500, { ok: false, error: 'prompt_missing', message: '提示词暂未配置' }); return; }
      send(res, 200, { ok: true, login: prev.login || username, repo: REPO, prompt: prompt });
      return;
    }

    send(res, 404, { ok: false, error: 'not_found' });
  } catch (e) {
    console.error('[essentials] handler error:', e && e.stack ? e.stack : e);
    try { send(res, 500, { ok: false, error: 'internal_error' }); } catch (_) { /* ignore */ }
  }
});

load();
server.listen(PORT, HOST, () => {
  console.log('[essentials] listening on http://' + HOST + ':' + PORT + ' repo=' + REPO);
});
