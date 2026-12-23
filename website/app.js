(() => {
  'use strict';
  const reduce = matchMedia('(prefers-reduced-motion: reduce)');
  let paused = reduce.matches;
  if (!reduce.matches) document.body.classList.add('js-motion');
  // Build readable, screen-reader-labelled pixel-letter entrances without hiding
  // content when scripting is absent. Existing line breaks and emphasis survive.
  document.querySelectorAll('h1,h2,h3').forEach(heading=>{
    heading.setAttribute('aria-label',heading.textContent.trim());
    const walker=document.createTreeWalker(heading,NodeFilter.SHOW_TEXT);const nodes=[];
    while(walker.nextNode())nodes.push(walker.currentNode);
    let order=0;
    nodes.forEach(node=>{
      const fragment=document.createDocumentFragment();
      for(const token of node.textContent.split(/(\s+)/)){
        if(!token)continue;
        if(/^\s+$/.test(token)){fragment.append(document.createTextNode(token));continue;}
        const word=document.createElement('span');word.className='title-word';word.setAttribute('aria-hidden','true');
        for(const char of token){
          const letter=document.createElement('span');letter.className='pixel-letter';
          letter.style.setProperty('--letter-delay',`${Math.min(order++,36)*18}ms`);letter.textContent=char;word.append(letter);
        }
        fragment.append(word);
      }
      node.replaceWith(fragment);
    });
  });
  // Per-letter cursor lens; one scheduled pass, only intersecting headings measured.
  const finePointer = matchMedia('(hover: hover) and (pointer: fine)');
  const titles = [...document.querySelectorAll('h1,h2,h3')];
  const visibleTitles = new Set();
  let lensFrame = 0, lensCursor = null;
  function resetLens() {
    lensCursor = null;
    if (lensFrame) cancelAnimationFrame(lensFrame);
    lensFrame = 0;
    titles.forEach(title => title.querySelectorAll('.pixel-letter').forEach(letter => letter.style.removeProperty('--lens-blur')));
  }
  function lensMode() {
    document.body.classList.toggle('cursor-lens', finePointer.matches && !reduce.matches);
    resetLens();
  }
  function renderLens() {
    lensFrame = 0;
    if (!lensCursor || document.hidden || !finePointer.matches || reduce.matches) return;
    visibleTitles.forEach(title => {
      const bounds = title.getBoundingClientRect();
      const near = lensCursor.x > bounds.left - 150 && lensCursor.x < bounds.right + 150 && lensCursor.y > bounds.top - 150 && lensCursor.y < bounds.bottom + 150;
      title.querySelectorAll('.pixel-letter').forEach(letter => {
        if (!near) { letter.style.removeProperty('--lens-blur'); return; }
        const box = letter.getBoundingClientRect();
        const distance = Math.hypot(lensCursor.x - (box.left + box.width / 2), lensCursor.y - (box.top + box.height / 2));
        letter.style.setProperty('--lens-blur', `${(Math.max(0, Math.min(1, (distance - 65) / 85)) * 2.8).toFixed(2)}px`);
      });
    });
  }
  function queueLens() { if (!lensFrame && lensCursor && !document.hidden) lensFrame = requestAnimationFrame(renderLens); }
  if ('IntersectionObserver' in window) {
    const titleObserver = new IntersectionObserver(entries => entries.forEach(entry => {
      if (entry.isIntersecting) { visibleTitles.add(entry.target); queueLens(); }
      else { visibleTitles.delete(entry.target); entry.target.querySelectorAll('.pixel-letter').forEach(letter => letter.style.removeProperty('--lens-blur')); }
    }), { rootMargin: '150px' });
    titles.forEach(title => titleObserver.observe(title));
  } else titles.forEach(title => visibleTitles.add(title));
  document.addEventListener('pointermove', event => {
    if (event.pointerType === 'touch' || !finePointer.matches || reduce.matches) return;
    lensCursor = { x: event.clientX, y: event.clientY }; queueLens();
  }, { passive: true });
  document.documentElement.addEventListener('pointerleave', resetLens);
  addEventListener('blur', resetLens);
  addEventListener('scroll', queueLens, { passive: true });
  addEventListener('resize', queueLens, { passive: true });
  document.addEventListener('visibilitychange', () => { if (document.hidden) resetLens(); });
  finePointer.addEventListener('change', lensMode); reduce.addEventListener('change', lensMode); lensMode();
  const reveals = [...document.querySelectorAll('.reveal')];
  if ('IntersectionObserver' in window) {
    const observer = new IntersectionObserver(entries => {
      for (const entry of entries) if (entry.isIntersecting) { entry.target.classList.add('visible');observer.unobserve(entry.target); }
    }, { threshold:.12,rootMargin:'0px 0px -25px 0px' });
    reveals.forEach((element,index) => {
      if(element.classList.contains('feature'))element.style.setProperty('--delay-reveal',`${index%2*.09}s`);
      observer.observe(element);
    });
  } else reveals.forEach(el=>el.classList.add('visible'));
  function updateMotion(){
    document.body.classList.toggle('motion-paused',paused);
    window.RapidWater?.setPaused(paused);
  }
  reduce.addEventListener('change',()=>{
    paused=reduce.matches;document.body.classList.toggle('js-motion',!reduce.matches);
    reveals.forEach(el=>el.classList.add('visible'));updateMotion();
  });
  updateMotion();
  // Navigation reflects real section visibility, not simulated product state.
  const chapters = [...document.querySelectorAll('[data-chapter]')];
  const chapterLinks = [...document.querySelectorAll('.feature-index a')];
  let scrollFrame = 0;
  function updateChapters() {
    scrollFrame = 0;
    if (document.hidden) return;
    let active = chapters[0];
    chapters.forEach(section => { if (section.getBoundingClientRect().top < innerHeight * .45) active = section; });
    chapterLinks.forEach(link => {
      if (link.hash === '#' + active?.id) link.setAttribute('aria-current', 'location');
      else link.removeAttribute('aria-current');
    });
    if (!reduce.matches) {
      const ribbon = document.querySelector('.word-ribbon');
      if (ribbon) {
        const rect = ribbon.getBoundingClientRect();
        if (rect.bottom > 0 && rect.top < innerHeight) ribbon.style.setProperty('--drift', `${Math.max(-60, Math.min(60, (rect.top / innerHeight - .5) * 100))}px`);
      }
    }
  }
  function queueChapters() { if (!scrollFrame && !document.hidden) scrollFrame = requestAnimationFrame(updateChapters); }
  addEventListener('scroll', queueChapters, { passive: true });
  addEventListener('resize', queueChapters, { passive: true });
  document.addEventListener('visibilitychange', () => {
    if (document.hidden) { if (scrollFrame) cancelAnimationFrame(scrollFrame); scrollFrame = 0; }
    else queueChapters();
  });
  queueChapters();
  // Filter actual capability descriptions, never simulated transfer state.
  const labButtons = [...document.querySelectorAll('[data-lab-filter]')];
  const labFeatures = [...document.querySelectorAll('.lab-feature[data-status]')];
  const labResult = document.querySelector('.lab-result');
  if (labButtons.length && labResult) {
    document.body.classList.add('js-lab');
    labButtons.forEach(button => button.addEventListener('click', () => {
      const filter = button.dataset.labFilter;
      labButtons.forEach(other => other.setAttribute('aria-pressed', String(other === button)));
      labFeatures.forEach(feature => {
        feature.hidden = filter !== 'all' && feature.dataset.status !== filter;
        if (!feature.hidden) feature.classList.add('visible');
      });
      const visible = labFeatures.filter(feature => !feature.hidden);
      const experiments = visible.filter(feature => feature.dataset.status === 'experimental').length;
      const planned = visible.length - experiments;
      labResult.textContent = `${experiments} source experiments · ${planned} roadmap directions`;
      queueChapters();
    }));
  }
  const copy=document.getElementById('copy-command'),feedback=document.getElementById('copy-feedback');
  copy.addEventListener('click',async()=>{
    const command='pwsh -File .\\Build-Installer.ps1';
    try {
      if(!navigator.clipboard?.writeText)throw new Error('Clipboard unavailable');
      await navigator.clipboard.writeText(command);feedback.textContent='Copied. Run in your Rapid source folder on Windows.';
    }catch{
      feedback.textContent=command;
      const range=document.createRange();range.selectNodeContents(feedback);
      const selection=getSelection();selection.removeAllRanges();selection.addRange(range);
    }
  });
})();
