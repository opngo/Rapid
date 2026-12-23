#!/usr/bin/env node
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const listeners = {}, docListeners = {}, frames = new Map();
let nextFrame = 0, queries = 0, prefs = { enabled: true, videoOverlay: true }, changes;
let observed = false;
const document = {
  hidden: false,
  documentElement: {},
  querySelectorAll() { queries++; return []; },
  addEventListener(name, fn) { docListeners[name] = fn; },
};
const context = vm.createContext({
  document,
  chrome: { storage: { local: { async get() { return prefs; } }, onChanged: { addListener(fn) { changes = fn; } } } },
  MutationObserver: class { observe() { observed = true; } disconnect() { observed = false; } },
  ResizeObserver: class { observe() {} unobserve() {} disconnect() {} },
  requestAnimationFrame(fn) { const id = ++nextFrame; frames.set(id, fn); return id; },
  cancelAnimationFrame(id) { frames.delete(id); },
  addEventListener(name, fn) { listeners[name] = fn; },
});
const settle = () => new Promise(resolve => setImmediate(resolve));
function flush() { for (const [id, fn] of [...frames]) { frames.delete(id); fn(); } }
(async () => {
  const source = fs.readFileSync(path.join(__dirname, '../extensions/chromium/video-overlay.js'), 'utf8');
  assert(!source.includes('setInterval'), 'no interval polling');
  vm.runInContext(source, context); await settle(); flush(); assert.equal(queries, 1); assert(observed);
  listeners.scroll(); listeners.scroll(); listeners.resize(); assert.equal(frames.size, 1, 'layout events coalesce'); flush(); assert.equal(queries, 1, 'layout does not rescan document');
  document.hidden = true; docListeners.visibilitychange(); listeners.scroll(); assert.equal(frames.size, 0, 'hidden page schedules no work');
  document.hidden = false; docListeners.visibilitychange(); flush(); assert.equal(queries, 2, 'visible page refreshes candidates');
  listeners.pagehide(); assert.equal(observed, false); assert.equal(frames.size, 0);
  listeners.pageshow(); await settle(); flush(); assert(observed, 'bfcache pageshow restarts');
  prefs = { enabled: false, videoOverlay: true }; changes({ enabled: { newValue: false } }, 'local'); await settle(); assert(!observed, 'disable disconnects');
  prefs = { enabled: true, videoOverlay: true }; changes({ enabled: { newValue: true } }, 'local'); await settle(); assert(observed, 'enable works without reload');
  console.log('PASS overlay lifecycle: no polling, coalesced layout, cached candidates, hidden-page suspension, bfcache and live preference changes');
})().catch(error => { console.error(error); process.exitCode = 1; });
