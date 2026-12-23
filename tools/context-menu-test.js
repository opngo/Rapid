#!/usr/bin/env node
// Run the actual context-menu event handler with controlled browser APIs.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const source = fs.readFileSync(path.join(__dirname, '../extensions/chromium/common.js'), 'utf8');
const start = source.indexOf('api.contextMenus.onClicked.addListener(');
const end = source.indexOf('\napi.runtime.onMessage.addListener', start);
assert(start >= 0 && end > start);
async function run(info, { observed = [], offline = false, failure = false } = {}) {
  let handler;
  const sent = [], notices = [];
  const context = vm.createContext({
    navigator: { userAgent: 'fixture-UA' }, console,
    api: { contextMenus: { onClicked: { addListener(fn) { handler = fn; } } } },
    async config() { return {}; }, async ensureConnection() { return offline ? null : {}; },
    async cookieHeaderFor(url) { return new URL(url).hostname === 'cdn.test' ? 'session=fixture' : ''; },
    async getMedia() { return observed; },
    async sendToApp(_, payload) { if (failure) throw Error('offline'); sent.push(payload); return true; },
    notify(text) { notices.push(text); },
  });
  vm.runInContext(source.slice(start, end), context);
  await handler({ menuItemId: 'rapid-download', pageUrl: 'https://page.test/view', ...info }, { id: 7, url: 'https://page.test/view' });
  return { sent, notices };
}
(async () => {
  const url = 'https://cdn.test/file.mp4?signature=AbC%2B12&range=0-999';
  for (const mediaType of ['image', 'video', 'audio']) {
    const { sent } = await run({ mediaType, srcUrl: url, linkUrl: 'https://page.test/not-the-file' });
    assert.equal(sent.length, 1); assert.equal(sent[0].url, url, 'exact source URL, not containing link');
  }
  for (const srcUrl of ['blob:https://page.test/id', 'data:video/mp4;base64,AA', undefined]) {
    const { sent, notices } = await run({ mediaType: 'video', srcUrl, linkUrl: 'https://page.test/watch' });
    assert.equal(sent.length, 0, 'never substitute a fake page link for browser-only media'); assert.equal(notices.length, 1);
  }
  const { sent } = await run({ linkUrl: url, frameUrl: 'https://frame.test/watch' }, { observed: [
    { tabId: 99, url, requestHeaders: { authorization: 'wrong-tab' } },
    { tabId: 7, url, size: 1234, mime: 'video/mp4', requestHeaders: { authorization: 'Bearer fixture' } },
  ] });
  assert.equal(sent[0].headers.authorization, 'Bearer fixture'); assert.equal(sent[0].referrer, 'https://frame.test/watch');
  assert.equal(sent[0].cookie, 'session=fixture'); assert.equal(sent[0].size, 1234);
  const differentUrl = await run({ linkUrl: url + 'x' }, { observed: [{ tabId: 7, url, requestHeaders: { authorization: 'must-not-reuse' } }] });
  assert.equal(differentUrl.sent[0].headers, null, 'headers match exact URL, never a normalized signature');
  assert.equal((await run({ linkUrl: url }, { offline: true })).sent.length, 0);
  assert.equal((await run({ linkUrl: url }, { failure: true })).sent.length, 0);
  console.log('PASS context menu: 3 linked media types, 3 unsupported sources, exact signed URL/tab header binding, frame referrer, cookies, offline/error feedback');
})().catch(error => { console.error(error); process.exitCode = 1; });
