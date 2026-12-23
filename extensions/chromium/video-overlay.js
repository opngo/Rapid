// Opt-in isolated-world UI. Never reads page cookies, injects HTML, or chooses a different tab's media.
(() => {
  'use strict';
  const api = globalThis.browser ?? globalThis.chrome;
  const overlays = new Map();
  let frame = 0;
  let active = false;
  let videos = [];
  let refreshVideos = true;
  let epoch = 0;
  const sizes = new ResizeObserver(() => schedule());
  const observer = new MutationObserver(records => {
    if (!records.some(record => [...record.addedNodes, ...record.removedNodes].some(node => node.nodeType === 1 && (node.matches?.('video') || node.querySelector?.('video'))))) return;
    refreshVideos = true; schedule();
  });
  function schedule() {
    if (!active || frame || document.hidden) return;
    frame = requestAnimationFrame(() => { frame = 0; sync(); });
  }
  function stop() {
    active = false; epoch++;
    observer.disconnect(); sizes.disconnect();
    if (frame) cancelAnimationFrame(frame);
    frame = 0; videos = []; refreshVideos = true;
    for (const { host } of overlays.values()) host.remove();
    overlays.clear();
  }
  function sync() {
    if (!active || document.hidden) return;
    if (refreshVideos) { videos = [...document.querySelectorAll('video')].slice(0, 8); refreshVideos = false; }
    for (const [video, entry] of overlays) {
      if (!video.isConnected || !videos.includes(video)) { sizes.unobserve(video); entry.host.remove(); overlays.delete(video); }
    }
    for (const video of videos) {
      let entry = overlays.get(video);
      if (!entry) {
        const host = document.createElement('div');
        const shadow = host.attachShadow({ mode: 'closed' });
        const button = document.createElement('button');
        button.type = 'button'; button.textContent = 'Download with Rapid';
        button.title = 'Send this observed video to Rapid. For blob playlists, use the extension popup.';
        button.style.cssText = 'font:13px system-ui;padding:5px 9px;color:CanvasText;background:Canvas;border:1px solid GrayText;border-radius:4px;cursor:pointer;';
        shadow.append(button); document.documentElement.append(host);
        entry = { host, button }; overlays.set(video, entry); sizes.observe(video);
        button.addEventListener('click', async (event) => {
          if (!event.isTrusted) return;
          event.preventDefault(); event.stopPropagation(); button.disabled = true;
          try {
            const result = await api.runtime.sendMessage({ type: 'rapid-overlay-send', url: video.currentSrc || video.src || '' });
            button.textContent = result?.ok ? 'Sent to Rapid' : 'Open Rapid extension';
            button.title = result?.error || 'Sent to Rapid';
          } catch { button.textContent = 'Rapid unavailable'; }
          finally { button.disabled = false; }
        });
      }
      const rect = video.getBoundingClientRect();
      const visible = !document.fullscreenElement && rect.width >= 240 && rect.height >= 120 && rect.bottom > 0 && rect.top < innerHeight && rect.right > 0 && rect.left < innerWidth;
      entry.host.style.cssText = `position:fixed;z-index:2147483646;display:${visible ? 'block' : 'none'};top:${Math.max(0, rect.top + 6)}px;left:${Math.max(0, Math.min(innerWidth - 185, rect.right - 185))}px;`;
    }
  }
  async function start() {
    stop(); const current = epoch;
    try {
      const prefs = await api.storage.local.get({ videoOverlay: false, enabled: true });
      if (current !== epoch || !prefs.videoOverlay || !prefs.enabled) return;
      active = true; refreshVideos = true;
      observer.observe(document.documentElement, { childList: true, subtree: true });
      schedule();
    } catch { stop(); }
  }
  // Event-driven layout: no repeating timer or full-page query while idle/hidden.
  addEventListener('scroll', schedule, { capture: true, passive: true });
  addEventListener('resize', schedule, { passive: true });
  document.addEventListener('fullscreenchange', schedule);
  document.addEventListener('loadedmetadata', schedule, true);
  document.addEventListener('visibilitychange', () => {
    if (document.hidden) { if (frame) cancelAnimationFrame(frame); frame = 0; }
    else { refreshVideos = true; schedule(); }
  });
  api.storage.onChanged.addListener((changes, area) => {
    if (area === 'local' && (changes.videoOverlay || changes.enabled)) start();
  });
  addEventListener('pagehide', stop);
  addEventListener('pageshow', start);
  start();
})();
