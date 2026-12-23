#!/usr/bin/env node
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
// Exercise the actual background branch without starting the unrelated pairing/event wiring.
const source = fs.readFileSync(path.join(__dirname, '../extensions/chromium/common.js'), 'utf8');
const start = source.indexOf("  if (message?.type === 'rapid-overlay-send')");
const end = source.indexOf("  if (message?.type === 'rapid-send')", start);
assert(start >= 0 && end > start);
async function run({ enabled = true, optIn = true, observed = true, skipped = false, url = 'https://cdn.test/movie.mp4', sender = { url: 'https://page.test/', tab: { id: 8, url: 'https://page.test/' } } } = {}) {
  const sent = [];
  const context = vm.createContext({
    api: { storage: { local: { async get() { return { videoOverlay: optIn, enabled }; } } } },
    async config() { return { rules: { skipHosts: skipped ? ['page.test'] : [] } }; },
    hostOf(value) { return new URL(value).hostname; }, hostSkipped(host, list) { return list.includes(host); },
    async getMedia() { return observed ? [{ tabId: 8, url: 'https://cdn.test/movie.mp4', kind: 'video' }] : [{ tabId: 9, url, kind: 'video' }]; },
    async sendMedia(value) { sent.push(value); return { ok: true }; },
  });
  const handler = vm.runInContext(`(function(message, _sender, reply) { ${source.slice(start, end)} })`, context);
  const result = await new Promise(resolve => handler({ type: 'rapid-overlay-send', url, tabId: 999, tabUrl: 'https://evil.test/' }, sender, resolve));
  return { result, sent };
}
(async () => {
  for (const options of [{ optIn: false }, { enabled: false }, { observed: false }, { skipped: true }, { url: 'blob:https://page.test/id' }, { sender: {} }]) {
    const { result, sent } = await run(options); assert.equal(result.ok, false); assert.equal(sent.length, 0);
  }
  const { result, sent } = await run(); assert.equal(result.ok, true); assert.equal(sent[0].tabId, 8); assert.equal(sent[0].tabUrl, 'https://page.test/');
  for (const engine of ['chromium', 'firefox']) {
    const manifest = JSON.parse(fs.readFileSync(path.join(__dirname, `../extensions/${engine}/manifest.json`), 'utf8'));
    assert(manifest.content_scripts.some(s => s.js.includes('video-overlay.js') && s.all_frames === false));
  }
  new vm.Script(fs.readFileSync(path.join(__dirname, '../extensions/chromium/video-overlay.js'), 'utf8'));
  console.log('PASS overlay: opt-in, capture disable, exclusions, observed URL and tab isolation, safe blob rejection, both manifests and script syntax');
})().catch(error => { console.error(error); process.exitCode = 1; });
