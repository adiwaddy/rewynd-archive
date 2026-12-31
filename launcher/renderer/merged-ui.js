(() => {
  const api = window.rewynd;
  const $ = (id) => document.getElementById(id);
  const $$ = (selector) => Array.from(document.querySelectorAll(selector));
  const esc = (value) => String(value ?? '').replace(/[&<>"']/g, (char) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[char]));
  const bytes = (value) => {
    const n = Math.max(0, Number(value) || 0);
    if (!n) return '0 B';
    const units = ['B', 'KB', 'GB', 'TB'];
    let amount = n;
    let unit = 0;
    while (amount >= 1000 && unit < units.length - 1) { amount /= 1000; unit += 1; }
    return `${amount >= 100 ? amount.toFixed(0) : amount >= 10 ? amount.toFixed(1) : amount.toFixed(2)} ${units[unit]}`;
  };

  const DETAILS = {
    0: { name: 'First Light', version: '1.7', description: 'The original island and the beginning of Battle Royale.' },
    1: { name: 'Season 1', version: '1.8', description: 'The early island, classic loot and a real 50-bot lobby.' },
    2: { name: 'Season 2', version: '2.5', description: 'Medieval style, knights and the first full Battle Pass.' },
    3: { name: 'Season 3', version: '3.5', description: 'The meteor, new heroes and a sky about to change.' },
    4: { name: 'Season 4', version: '4.5', description: 'Impact, the rocket launch and the Infinity Gauntlet era.' },
    5: { name: 'Worlds Collide', version: '5.10', description: 'Rifts, a desert and vehicles that changed rotations.' },
    6: { name: 'Darkness Rises', version: '6.20', description: 'Shadow Stones, pets and a haunted island.' },
    7: { name: 'Season 7', version: '7.40', description: 'Snow, planes and the Infinity Blade.' },
    8: { name: 'Season 8', version: '8.50', description: 'Pirates, cannons and the volcano.' },
    9: { name: 'Season 9', version: '9.40', description: 'Neo Tilted, slipstreams and the Final Showdown.' },
    10: { name: 'Season X', version: '10.40', description: 'Out of Time, returning locations and The End.' },
    11: { name: 'Chapter 2 · Season 1', version: '11.00', description: 'A new island, boats, fishing and a fresh start.' },
    12: { name: 'Chapter 2 · Season 2', version: '12.61', description: 'Top Secret bosses, mythic weapons and The Device. The full season and its events come together.' },
    13: { name: 'Chapter 2 · Season 3', version: '13.40', description: 'Splashdown, a flooded island and cars.' },
    14: { name: 'Chapter 2 · Season 4', version: '14.60', description: 'Marvel heroes, mythic powers and the Devourer of Worlds. The full season and its events come together.' },
  };
  const DOWNLOADS = {
    12: { id: 'chapter2-season2', size: 31953387888, prepared: 91091848516 + 31953387888 },
    14: { id: 'chapter2-season4', size: 61900000000, prepared: 69900000000 },
  };
  let activeTab = 'home';
  let selectedEra = 14;
  let appState = {};
  let engine = { seasons: [], installed: false };
  let library = { job: { active: false } };
  let cosmetics = { items: [], total: 0 };
  let libraryRequest = 0;
  let hostEventRequest = 0;
  let hostEventState = { eraId: null, loading: false, data: null, error: '' };
  let pendingSeasonInstall = null;
  let toastTimer = 0;
  let launchTimer = 0;
  let engineProgress = null;
  let visibleOutfits = 60;
  let lockerQuery = '';
  let lockerFilter = 'all';
  let activeOutfit = null;
  let activeStyle = '';
  let activeStyleIndex = -1;
  let nativeStatus = null;
  let nativeStatusTicket = 0;
  let nativeEquipBusy = false;
  let favorites = new Set();
  try { favorites = new Set(JSON.parse(localStorage.getItem('rewynd.locker.favorites') || '[]').filter((id) => typeof id === 'string')); } catch { /* fresh locker */ }

  function toast(message) {
    $('toast').textContent = message;
    $('toast').classList.add('show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => $('toast').classList.remove('show'), 3200);
  }
  function seasonLabel(id) {
    const era = (window.REWYND_ERAS || []).find((entry) => entry.id === Number(id));
    if (id === 0) return 'Pre-Season';
    return era ? `Chapter ${era.chapter} · Season ${era.season}` : DETAILS[id]?.name || `Season ${id}`;
  }
  function installedEra(id) {
    return (engine.seasons || []).some((season) => season.eraId === Number(id) && season.installed);
  }
  function downloadableEra(id) { return Object.hasOwn(DOWNLOADS, Number(id)); }
  function availableEra(id) { return installedEra(id) || downloadableEra(id); }

  function switchTab(tab) {
    if (!['home', 'events', 'locker', 'settings'].includes(tab)) tab = 'home';
    activeTab = tab;
    $$('.nav-button').forEach((button) => button.classList.toggle('active', button.dataset.tab === tab));
    $$('.page').forEach((page) => page.classList.toggle('active', page.id === `tab-${tab}`));
    $('window-section').textContent = tab === 'home' ? 'PLAY' : tab.toUpperCase();
    $('page-scroll').scrollTop = 0;
  }

  function fillSeasonSelects() {
    const options = Object.keys(DETAILS).map(Number).map((id) => {
      const status = installedEra(id) ? 'Installed' : downloadableEra(id) ? 'Full download' : 'Not packaged';
      return `<option value="${id}">${esc(seasonLabel(id))} · ${DETAILS[id].version} — ${status}</option>`;
    }).join('');
    $('season-select').innerHTML = options;
    $('season-select').value = String(selectedEra);
    $('event-season-filter').innerHTML = options;
    $('event-season-filter').value = String(selectedEra);
  }

  function progressValues() {
    const job = library.job || {};
    const wholeTotal = Number(job.wholeTotalBytes) || 0;
    const wholeCompleted = Number(job.wholeCompletedBytes) || 0;
    const total = wholeTotal || Number(job.totalBytes) || 0;
    const completed = wholeTotal ? wholeCompleted : Number(job.completedBytes) || 0;
    return { job, total, completed, percent: total > 0 ? Math.min(100, completed / total * 100) : 0 };
  }

  function renderPackage() {
    const id = selectedEra;
    const installed = installedEra(id) || (downloadableEra(id) && library.installed && library.id === DOWNLOADS[id].id);
    const supported = downloadableEra(id);
    const jobActive = Boolean(library.job?.active);
    const action = $('season-action');
    const packageAction = $('package-action');
    let actionLabel = 'Play';
    let stateLabel = installed ? 'Installed · ready to play' : supported ? 'Full season available' : 'Not packaged yet';
    if (!engine.installed && availableEra(id)) { actionLabel = 'Set up Rewynd'; stateLabel = 'Game host setup required'; }
    else if (!installed && supported) actionLabel = 'Download season';
    else if (!installed) actionLabel = 'Not available yet';
    if (jobActive && supported) { actionLabel = 'Downloading…'; stateLabel = 'Full-season install in progress'; }
    $('season-action-label').textContent = actionLabel;
    action.disabled = (!installed && !supported) || jobActive || engine.installing || engine.verifying;
    $('install-state').textContent = stateLabel;

    $('package-title').textContent = installed ? 'Ready when you are.' : supported ? 'Game + events. One install.' : 'This season is not packaged yet.';
    $('package-description').textContent = installed
      ? 'The complete client and its real events are installed together. Pick Play when you are ready.'
      : supported
        ? 'The complete client, historical events and limited-time modes are included. No separate event downloads.'
        : 'We will not show a fake Play button. This season still needs its own verified full-game package.';
    const download = DOWNLOADS[id];
    $('package-size').textContent = download ? `${bytes(download.size)} download` : 'Not downloadable';
    packageAction.textContent = installed ? 'Play season' : supported ? 'Download season' : 'Not available';
    packageAction.disabled = (!installed && !supported) || jobActive || engine.installing || engine.verifying;
    $('package-note').textContent = jobActive
      ? 'The full season is being downloaded and prepared. Pause keeps verified progress.'
      : installed ? 'Ready to play locally.' : download ? `${bytes(download.size)} download · ${bytes(download.prepared)} preparation` : 'Availability is checked per exact game build.';

    const { job, total, completed, percent } = progressValues();
    $('package-progress').hidden = !jobActive;
    $('package-progress-fill').style.width = `${percent}%`;
    $('package-progress-label').textContent = job.stage === 'finalizing'
      ? 'Finishing the season and its events…'
      : total ? `${bytes(completed)} of ${bytes(total)} · ${Math.floor(percent)}%` : 'Checking season files…';
  }

  function hostEventRows() {
    const data = hostEventState.data;
    if (!data || hostEventState.eraId !== selectedEra) return [];
    const events = (data.events || []).filter((entry) => entry && entry.id).map((event) => ({ ...event, eventKind: event.kind, kind: 'event' }));
    const modes = (data.ltms?.list || []).filter((entry) => entry && entry.id).map((mode) => ({ kind: 'ltm', ...mode }));
    return [...events, ...modes];
  }

  function eventMarkup(event, home = false) {
    if (event.kind === 'ltm') {
      const enabled = event.enabled === true;
      return `<article class="event-card ${home ? 'featured' : ''}" data-capability="${esc(event.id)}">
        <span class="event-meta">LIMITED-TIME MODE</span><h3>${esc(event.name351 || event.name)}</h3><p>${esc(event.description || 'A real playlist for this exact game build.')}</p>
        <div class="event-footer"><span class="${enabled ? 'event-included' : 'event-unavailable'}">${enabled ? 'Enabled' : event.eventOnly ? 'Follows its event schedule' : 'Available in this build'}</span>
        ${event.canSet ? `<button data-host-ltm="${esc(event.id)}" data-enabled="${enabled}">${enabled ? 'Disable mode' : 'Enable mode'}</button>` : '<span class="event-unavailable">Build controlled</span>'}</div></article>`;
    }
    const modes = Array.isArray(event.modes) ? event.modes.filter((mode) => typeof mode === 'string') : [];
    const schedule = modes.length ? `<details class="event-schedule"><summary>Schedule & time controls</summary>
      <select data-event-schedule="${esc(event.id)}" aria-label="Schedule for ${esc(event.name)}">${modes.map((mode) => `<option value="${esc(mode)}" ${event.mode === mode ? 'selected' : ''}>${esc(mode === 'now' ? 'Start now' : mode === 'custom' ? 'Custom start time' : mode === 'dates' ? 'Original dates' : 'Off')}</option>`).join('')}</select>
      <input type="datetime-local" data-event-time="${esc(event.id)}" aria-label="Custom start time" />
      <button data-host-schedule="${esc(event.id)}">Apply schedule</button></details>` : '';
    return `<article class="event-card ${home ? 'featured' : ''}" data-capability="${esc(event.id)}">
      <span class="event-meta">${esc(event.eventKind || 'Live event')}</span><h3>${esc(event.name)}</h3><p>${esc(event.about || event.text || 'Historical event support for this exact game build.')}</p>${schedule}
      <div class="event-footer"><span class="${event.live ? 'event-included' : 'event-unavailable'}">${esc(event.live ? 'Live now' : event.mode === 'now' ? 'Scheduled to start' : event.mode || 'Ready')}</span>
      ${event.now === true ? `<button data-host-event="${esc(event.id)}">Start now</button>` : ''}</div></article>`;
  }

  function renderEvents() {
    const rows = hostEventRows();
    const loaded = hostEventState.eraId === selectedEra && hostEventState.data;
    $('featured-events-title').textContent = loaded ? `${DETAILS[selectedEra].name} · real event controls` : 'Real events for this season';
    let empty;
    if (hostEventState.eraId !== selectedEra || hostEventState.loading) empty = 'Loading this build’s real event capabilities…';
    else if (hostEventState.error) empty = hostEventState.error;
    else if (!installedEra(selectedEra)) empty = 'Install this season to load its real event controls.';
    else empty = 'This exact build has no separately configurable events. Its native modes remain in the full game.';
    const emptyMarkup = `<article class="event-card event-empty"><span class="event-meta">EXACT BUILD CAPABILITIES</span><h3>${loaded && !rows.length ? 'Native season content' : 'Real Engine controls'}</h3><p>${esc(empty)}</p></article>`;
    $('home-event-grid').innerHTML = rows.length ? rows.slice(0, 3).map((event) => eventMarkup(event, true)).join('') : emptyMarkup;
    $('all-event-grid').innerHTML = rows.length ? rows.map((event) => eventMarkup(event)).join('') : emptyMarkup;
    $('event-count').textContent = loaded ? `${rows.length} build-scoped capabilit${rows.length === 1 ? 'y' : 'ies'}` : 'Waiting for the game host';
    $('event-master').hidden = !loaded;
    if (loaded) $('event-master').textContent = hostEventState.data.eventsOn ? 'Events on' : 'Events off';
  }

  async function loadHostEvents(eraId = selectedEra) {
    const era = Number(eraId);
    const ticket = ++hostEventRequest;
    hostEventState = { eraId: era, loading: true, data: null, error: '' };
    renderEvents();
    if (!api.getHostEvents || !installedEra(era)) {
      hostEventState = { eraId: era, loading: false, data: null, error: installedEra(era) ? 'The local event bridge is unavailable.' : 'Install this season to load its real event controls.' };
      renderEvents();
      return;
    }
    const result = await api.getHostEvents(era).catch(() => null);
    if (ticket !== hostEventRequest) return;
    hostEventState = result?.ok
      ? { eraId: era, loading: false, data: result.data, error: '' }
      : { eraId: era, loading: false, data: null, error: result?.error || 'Start the real game host to load event controls.' };
    renderEvents();
  }

  function renderHome() {
    const detail = DETAILS[selectedEra] || DETAILS[14];
    $('season-kicker').textContent = `${seasonLabel(selectedEra)} · ${detail.version}`.toUpperCase();
    $('season-title').textContent = detail.name;
    $('season-description').textContent = detail.description;
    $('season-art').src = `./assets/maps/era-${selectedEra}.jpg`;
    $('season-art').alt = `${seasonLabel(selectedEra)} island`;
    $('profile-season').textContent = seasonLabel(selectedEra);
    $('launch-season').textContent = `${seasonLabel(selectedEra)} is opening.`;
    renderPackage();
    renderEvents();
  }

  function renderHost() {
    const working = engine.installing || engine.verifying;
    $('host-dot').className = `status-dot ${working ? 'busy' : engine.installed ? 'ready' : ''}`;
    $('host-label').textContent = working ? 'Game host working…' : engine.installed ? 'Game host ready' : 'Game host needs setup';
    $('host-detail').textContent = engine.installed ? 'Behind the scenes · one app' : 'One-time setup';
    $('settings-host-title').textContent = engine.installed ? `Rewynd host ${engine.version || ''}` : 'Set up the game host';
    $('settings-host-copy').textContent = engine.installed
      ? 'The real game host is installed. It handles accounts, builds, events and gameplay behind this combined interface.'
      : 'One-time setup downloads and verifies the local game host. Your selected season then continues in the same flow.';
    $('host-open').textContent = engine.installed ? 'Play selected season' : 'Set up game host';
    $('host-open').disabled = working;
    $('host-verify').disabled = !engine.installed || working;
    $('host-cancel').hidden = !working;
    $('host-progress').hidden = !working;
    const progress = engineProgress;
    const fileProgress = progress?.totalFiles > 0;
    const byteProgress = Number(progress?.totalBytes) > 0;
    const filePercent = fileProgress ? Math.min(100, (progress.checkedFiles || 0) / progress.totalFiles * 100) : null;
    const bytePercent = byteProgress ? Math.min(100, (Number(progress.completedBytes) || 0) / Number(progress.totalBytes) * 100) : null;
    $('host-progress-label').textContent = fileProgress
      ? `${progress.checkedFiles || 0} of ${progress.totalFiles} signed files`
      : progress?.stage === 'downloading'
        ? byteProgress
          ? `${bytes(progress.completedBytes)} of ${bytes(progress.totalBytes)} · ${Math.floor(bytePercent)}%`
          : `${bytes(progress.completedBytes)} downloaded · total pending`
        : progress?.stage === 'extracting'
          ? byteProgress ? `Extracting · ${bytes(progress.completedBytes)} of ${bytes(progress.totalBytes)}` : 'Extracting the verified game host…'
          : engine.installing ? 'Installing or repairing the game host…' : 'Checking host files…';
    $('host-progress-fill').style.width = `${filePercent ?? bytePercent ?? 8}%`;
    $('graphics-preset').value = appState.graphicsPreset || 'smooth';
    $('storage-copy').textContent = `${bytes(library.cache?.logicalBytes)} of reusable season data. Installed seasons stay in place.`;
  }

  function imageMarkup(source, className = '', alt = '') {
    const base = cosmetics.sprites?.base || './cosmetics/atlas/';
    const sheets = cosmetics.sprites?.sheets || {};
    const match = /^sprite:([^#]+)#(\d+),(\d+)$/.exec(String(source || ''));
    if (match && sheets[match[1]]) {
      const sheet = sheets[match[1]];
      return `<svg class="${esc(className)}" viewBox="0 0 ${sheet.tile} ${sheet.tile}" role="img" aria-label="${esc(alt)}"><image href="${esc(base + sheet.file)}" x="${-Number(match[2])}" y="${-Number(match[3])}" width="${sheet.width}" height="${sheet.height}" /></svg>`;
    }
    return `<img class="${esc(className)}" src="${esc(source || './assets/skins/era-14.webp')}" alt="${esc(alt)}" loading="lazy" />`;
  }

  function nativeOutfitConfirmed(item) {
    const selectedBuild = (engine.seasons || []).find((season) => season.selected && season.installed);
    return item.id === appState.outfitId
      && typeof appState.nativeOutfit?.templateId === 'string'
      && typeof appState.nativeOutfit?.build === 'string'
      && Number(selectedBuild?.changelist) === Number(appState.nativeOutfit.build);
  }

  function outfitRows() {
    const needle = lockerQuery.trim().toLowerCase();
    return cosmetics.items.filter((item) => {
      if (lockerFilter === 'favorites' && !favorites.has(item.id)) return false;
      if (lockerFilter === 'equipped' && !nativeOutfitConfirmed(item)) return false;
      if (needle && !`${item.name} ${item.set || ''} ${item.rarity || ''}`.toLowerCase().includes(needle)) return false;
      return true;
    });
  }

  function renderLocker() {
    const rows = outfitRows();
    const visible = rows.slice(0, visibleOutfits);
    $('locker-grid').innerHTML = visible.length ? visible.map((item) => `<button class="locker-card ${nativeOutfitConfirmed(item) ? 'selected' : ''}" data-outfit="${esc(item.id)}">
      ${favorites.has(item.id) ? '<span class="favorite-mark">★</span>' : ''}${imageMarkup(item.icon, 'locker-art', item.name)}
      <span class="locker-info"><strong>${esc(item.name)}</strong><small>${esc(item.rarity || 'Outfit')}</small></span></button>`).join('')
      : '<div class="locker-empty">No outfits match this view. Try another search or filter.</div>';
    $('locker-count').textContent = `${rows.length.toLocaleString()} outfits · ${favorites.size} favorites`;
    $('locker-more').hidden = visible.length >= rows.length;
    $('locker-more').textContent = `Load ${Math.min(60, rows.length - visible.length)} more`;
    const selected = cosmetics.items.find((item) => item.id === appState.outfitId);
    $('peek-outfit-name').textContent = selected?.name || 'Choose an outfit';
    const nativeDetail = selected && nativeOutfitConfirmed(selected)
      ? `Native game profile confirmed · CL-${appState.nativeOutfit.build}`
      : 'Preview only · native game equip is not confirmed.';
    $('peek-outfit-detail').textContent = selected ? nativeDetail : 'Outfit-first browsing with styles and favorites.';
    $('peek-outfit').innerHTML = `${imageMarkup(appState.outfitStyleImage || appState.outfitImage || selected?.featured || './assets/skins/era-14.webp', '', selected?.name || 'Outfit')}<span><strong>${esc(selected?.name || 'Choose an outfit')}</strong><small>${esc(selected ? nativeDetail : 'Outfit-first browsing with styles and favorites.')}</small></span>`;
    $('profile-art').innerHTML = imageMarkup(appState.outfitStyleImage || appState.outfitImage || selected?.featured || './assets/skins/era-14.webp', '', selected?.name || 'Outfit');
    $('profile-name').textContent = selected?.name || 'Your locker';
  }

  function renderOutfitModal() {
    if (!activeOutfit) return;
    const styles = activeOutfit.styles || [];
    $('cosmetic-art').innerHTML = imageMarkup(activeStyle || activeOutfit.featured, '', activeOutfit.name);
    $('cosmetic-name').textContent = activeOutfit.name;
    $('cosmetic-rarity').textContent = activeOutfit.rarity || 'Outfit';
    $('cosmetic-set').textContent = activeOutfit.set || 'Your Rewynd locker';
    $('cosmetic-style-label').hidden = !styles.length;
    $('cosmetic-style').innerHTML = `<option value="-1">Original style</option>${styles.map((style, index) => `<option value="${index}">${esc(style.name)}</option>`).join('')}`;
    $('cosmetic-style').value = String(activeStyleIndex);
    $('cosmetic-favorite').textContent = favorites.has(activeOutfit.id) ? '★ Favorite' : 'Add to favorites';
    const alreadyEquipped = nativeOutfitConfirmed(activeOutfit)
      && Number(appState.nativeOutfit?.styleIndex ?? -1) === activeStyleIndex;
    $('cosmetic-equip').textContent = nativeEquipBusy
      ? 'Equipping in game…'
      : nativeStatus?.playable
        ? (alreadyEquipped ? 'Native profile equipped ✓' : 'Equip in game →')
        : nativeStatus
          ? 'Preview only'
          : 'Checking game availability…';
    $('cosmetic-equip').disabled = nativeEquipBusy || !nativeStatus?.playable;
    $('cosmetic-native-note').textContent = nativeEquipBusy
      ? 'Waiting for MCP and the Athena profile read-back.'
      : nativeStatus?.playable
        ? nativeStatus.canGrant
          ? 'Exact 8.51 build and verified custom pak ready. The local pack is granted before the native equip.'
          : 'Exact build and native profile ownership confirmed. Equip verifies them again.'
        : nativeStatus?.error || 'Checking the exact build, pak and native profile ownership…';
  }

  async function loadNativeOutfitStatus() {
    const ticket = ++nativeStatusTicket;
    const outfitId = activeOutfit?.id;
    const styleIndex = activeStyleIndex;
    nativeStatus = null;
    renderOutfitModal();
    if (!outfitId || typeof api.getNativeOutfitStatus !== 'function') {
      nativeStatus = { ok: false, playable: false, error: 'This launcher needs an update before native game equip is available.' };
      renderOutfitModal();
      return;
    }
    const result = await api.getNativeOutfitStatus({ outfitId, styleIndex }).catch((error) => ({
      ok: false,
      playable: false,
      error: error?.message || 'The native game profile could not be checked.',
    }));
    if (ticket !== nativeStatusTicket || activeOutfit?.id !== outfitId || activeStyleIndex !== styleIndex) return;
    nativeStatus = result || { ok: false, playable: false, error: 'The native game profile could not be checked.' };
    renderOutfitModal();
  }

  function closeOutfit() {
    nativeStatusTicket += 1;
    $('cosmetic-modal').classList.remove('open');
    $('cosmetic-modal').setAttribute('aria-hidden', 'true');
    activeOutfit = null;
    activeStyle = '';
    activeStyleIndex = -1;
    nativeStatus = null;
  }

  async function refreshLibrary() {
    if (!api.getLibraryStatus || !downloadableEra(selectedEra)) { library = { job: { active: false } }; renderAll(); return; }
    const ticket = ++libraryRequest;
    try {
      const next = await api.getLibraryStatus(selectedEra);
      if (ticket !== libraryRequest) return;
      library = { ...library, ...next, job: next.job || { active: false } };
    } catch { /* retain last honest status */ }
    renderAll();
  }

  async function selectEra(id, refresh = true) {
    selectedEra = Number(id);
    appState.era = selectedEra;
    api.setState({ era: selectedEra }).catch(() => undefined);
    $('season-select').value = String(selectedEra);
    renderAll();
    if (refresh) await refreshLibrary();
    if (installedEra(selectedEra)) {
      const result = await api.selectSeason(selectedEra).catch(() => null);
      if (result && result.ok === false) toast(result.error || 'Could not select that season.');
    }
    await loadHostEvents(selectedEra);
  }

  function showLaunch() {
    $('launch-cover').classList.add('show');
    $('launch-cover').setAttribute('aria-hidden', 'false');
    clearTimeout(launchTimer);
    launchTimer = setTimeout(() => {
      $('launch-cover').classList.remove('show');
      $('launch-cover').setAttribute('aria-hidden', 'true');
    }, 7000);
  }

  async function seasonAction() {
    const latest = await api.engineStatus().catch(() => null);
    if (latest) engine = { ...engine, ...latest };
    if (!engine.installed) {
      const result = await api.installEngine().catch(() => null);
      if (result?.ok === false) { pendingSeasonInstall = null; toast(result.error || 'Could not set up the game host.'); }
      else if (result?.requiresManualSetup) {
        pendingSeasonInstall = null;
        switchTab('settings');
        toast('Engine download opened. Extract it into the opened game-host folder, then click Play again.');
      } else {
        pendingSeasonInstall = selectedEra;
        toast('Setting up the game host. Your season will continue automatically.');
      }
      return;
    }
    if (downloadableEra(selectedEra) && !installedEra(selectedEra)) {
      const result = await api.installLibrary(selectedEra).catch(() => null);
      if (!result || result.ok === false) toast(result?.error || 'Could not start the full-season download.');
      else toast('Full-season download started. Events are included.');
      renderAll();
      return;
    }
    if (!installedEra(selectedEra) && !library.installed) return;
    showLaunch();
    const result = await api.play(selectedEra).catch(() => null);
    if (!result || result.ok === false) {
      $('launch-cover').classList.remove('show');
      toast(result?.error || 'Could not start the real game.');
      return;
    }
    toast(result.focused ? 'Returning to your game…' : 'Your real season is starting…');
  }

  function bindEvents() {
    $$('.nav-button,[data-tab]').forEach((button) => button.addEventListener('click', () => switchTab(button.dataset.tab)));
    $('season-select').addEventListener('change', (event) => selectEra(event.target.value));
    $('event-season-filter').addEventListener('change', (event) => selectEra(event.target.value));
    $('season-action').addEventListener('click', seasonAction);
    $('package-action').addEventListener('click', seasonAction);
    $('host-open').addEventListener('click', seasonAction);
    $('package-cancel').addEventListener('click', async () => {
      const result = await api.cancelLibrary().catch(() => null);
      toast(result?.ok === false ? 'No season download is running.' : 'Pausing the season download…');
    });
    $('home-event-grid').addEventListener('click', eventHandler);
    $('all-event-grid').addEventListener('click', eventHandler);
    $('event-master').addEventListener('click', async () => {
      if (!hostEventState.data) return;
      const era = selectedEra;
      const result = await api.setHostEvent(era, { on: !hostEventState.data.eventsOn }).catch(() => null);
      toast(result?.ok ? 'Global event switch updated.' : result?.error || 'Could not update the event switch.');
      await loadHostEvents(era);
    });
    $('locker-search').addEventListener('input', (event) => { lockerQuery = event.target.value; visibleOutfits = 60; renderLocker(); });
    $('locker-filter').addEventListener('change', (event) => { lockerFilter = event.target.value; visibleOutfits = 60; renderLocker(); });
    $('locker-more').addEventListener('click', () => { visibleOutfits += 60; renderLocker(); });
    $('locker-grid').addEventListener('click', (event) => {
      const card = event.target.closest('[data-outfit]');
      if (!card) return;
      activeOutfit = cosmetics.items.find((item) => item.id === card.dataset.outfit);
      if (!activeOutfit) return;
      activeStyle = activeOutfit.featured;
      activeStyleIndex = -1;
      nativeStatus = null;
      renderOutfitModal();
      $('cosmetic-modal').classList.add('open');
      $('cosmetic-modal').setAttribute('aria-hidden', 'false');
      $('cosmetic-equip').focus();
      loadNativeOutfitStatus();
    });
    $('cosmetic-close').addEventListener('click', closeOutfit);
    $('cosmetic-backdrop').addEventListener('click', closeOutfit);
    $('cosmetic-style').addEventListener('change', (event) => {
      activeStyleIndex = Number(event.target.value);
      activeStyle = activeStyleIndex >= 0 ? activeOutfit.styles[activeStyleIndex]?.image || activeOutfit.featured : activeOutfit.featured;
      loadNativeOutfitStatus();
    });
    $('cosmetic-favorite').addEventListener('click', () => {
      if (!activeOutfit) return;
      if (favorites.has(activeOutfit.id)) favorites.delete(activeOutfit.id); else favorites.add(activeOutfit.id);
      localStorage.setItem('rewynd.locker.favorites', JSON.stringify([...favorites]));
      renderOutfitModal(); renderLocker();
    });
    $('cosmetic-equip').addEventListener('click', async () => {
      if (!activeOutfit || nativeEquipBusy || !nativeStatus?.playable) return;
      const outfit = activeOutfit;
      const styleIndex = activeStyleIndex;
      const styleImage = activeStyle || outfit.featured;
      nativeEquipBusy = true;
      renderOutfitModal();
      const result = await api.equipNativeOutfit({ outfitId: outfit.id, styleIndex }).catch((error) => ({
        ok: false,
        playable: false,
        error: error?.message || 'The native equip request failed.',
      }));
      nativeEquipBusy = false;
      if (!result?.ok || result.confirmed !== true) {
        nativeStatus = { ...result, playable: false };
        renderOutfitModal();
        toast(result?.error || 'The native profile did not confirm this outfit. Nothing was marked equipped.');
        return;
      }
      appState = {
        ...appState,
        outfitId: outfit.id,
        outfitName: outfit.name,
        outfitImage: outfit.featured,
        outfitStyleImage: styleImage,
        nativeOutfit: { templateId: result.templateId, build: result.build, styleIndex: result.styleIndex },
      };
      renderLocker();
      closeOutfit();
      toast(`${outfit.name} equipped in the native game profile.`);
    });
    $('host-verify').addEventListener('click', async () => {
      const result = await api.verifyEngine().catch(() => null);
      if (result?.ok === false) toast(result.message || 'Host verification needs attention.');
    });
    $('host-cancel').addEventListener('click', () => api.cancelEngineWork().catch(() => undefined));
    $('graphics-save').addEventListener('click', async () => {
      const result = await api.setGraphicsPreset($('graphics-preset').value).catch(() => null);
      appState.graphicsPreset = result?.preset || $('graphics-preset').value;
      $('graphics-note').textContent = result ? 'Saved. It applies before the next match.' : 'Could not save graphics. Close the game and try again.';
      toast(result ? 'Graphics profile saved.' : 'Could not save graphics.');
    });
    $('storage-cleanup').addEventListener('click', async () => {
      const result = await api.cleanupLibrary().catch(() => null);
      toast(result ? 'Temporary season files cleaned.' : 'Finish or pause the download before cleanup.');
      await refreshLibrary();
    });
    $('storage-clear').addEventListener('click', async (event) => {
      if (event.currentTarget.dataset.confirm !== 'yes') {
        event.currentTarget.dataset.confirm = 'yes'; event.currentTarget.textContent = 'Click again to clear reusable data';
        setTimeout(() => { event.currentTarget.dataset.confirm = ''; event.currentTarget.textContent = 'Clear reusable data…'; }, 6000);
        return;
      }
      const result = await api.clearLibraryCache().catch(() => null);
      toast(result ? 'Reusable data cleared. Installed seasons were kept.' : 'Finish or pause the download before clearing data.');
      await refreshLibrary();
    });
    $('storage-reveal').addEventListener('click', () => api.revealLibrary().catch(() => undefined));
    $('btn-min').addEventListener('click', () => api.minimize());
    $('btn-max').addEventListener('click', () => api.toggleMaximize());
    $('btn-close').addEventListener('click', () => api.close());
    window.addEventListener('keydown', (event) => {
      if (event.key === 'Escape' && $('cosmetic-modal').classList.contains('open')) closeOutfit();
      if (event.key === '/' && activeTab === 'locker') { event.preventDefault(); $('locker-search').focus(); }
    });

    api.onStateChanged((next) => { appState = { ...appState, ...next }; renderAll(); });
    api.onLibraryStatus((job) => { library.job = job; renderPackage(); renderHost(); });
    api.onLibraryProgress((progress) => { library.job = progress; renderPackage(); });
    api.onLibraryDone(async (result) => {
      library.job = { active: false, lastResult: result };
      await Promise.all([refreshLibrary(), refreshEngine()]);
      await loadHostEvents(selectedEra);
      toast(result.ok ? 'Season installed. Game and events are ready.' : result.cancelled ? 'Season paused. Progress is saved.' : `Season stopped: ${result.error || 'unknown error'}`);
    });
    api.onEngineStatus((status) => {
      const wasRunning = engine.running;
      engine = { ...engine, ...status };
      renderAll();
      if (engine.running && !wasRunning) loadHostEvents(selectedEra);
    });
    api.onEngineProgress((progress) => { engineProgress = progress; renderHost(); });
    api.onEngineLog(() => {});
    api.onEngineDone(async (result) => {
      await refreshEngine();
      toast(result.ok ? 'Game host ready. Continuing your season…' : result.cancelled ? 'Game host paused. Verified progress is saved.' : result.error || result.message || 'Game host setup needs attention.');
      if (result.ok && pendingSeasonInstall !== null) {
        selectedEra = pendingSeasonInstall;
        pendingSeasonInstall = null;
        await refreshLibrary();
        seasonAction();
      }
    });
    api.onCosmeticsUpdated((next) => { if (next?.items) { cosmetics = next; renderLocker(); } });
    api.onProfile(() => {});
  }

  async function eventHandler(event) {
    const button = event.target.closest('button');
    if (!button) return;
    const era = selectedEra;
    let change = null;
    let success = '';
    if (button.dataset.hostEvent) {
      change = { event: button.dataset.hostEvent, mode: 'now' };
      success = 'Event scheduled to start now.';
    } else if (button.dataset.hostLtm) {
      change = { ltm: { id: button.dataset.hostLtm, enabled: button.dataset.enabled !== 'true' } };
      success = 'Limited-time mode updated.';
    } else if (button.dataset.hostSchedule) {
      const card = button.closest('[data-capability]');
      const select = Array.from(card.querySelectorAll('[data-event-schedule]')).find((input) => input.dataset.eventSchedule === button.dataset.hostSchedule);
      const mode = select?.value;
      if (!mode) return;
      change = { event: button.dataset.hostSchedule, mode };
      if (mode === 'custom') {
        const time = Array.from(card.querySelectorAll('[data-event-time]')).find((input) => input.dataset.eventTime === button.dataset.hostSchedule)?.value;
        if (!time || !Number.isFinite(Date.parse(time))) { toast('Choose a valid start date and time first.'); return; }
        change.startAt = new Date(time).toISOString();
      }
      success = 'Event schedule saved.';
    } else return;
    button.disabled = true;
    const result = await api.setHostEvent(era, change).catch(() => null);
      if (!result?.ok) toast(result?.error || 'The real event service could not apply that change.');
      else toast(success);
    await loadHostEvents(era);
  }

  async function refreshEngine() {
    const next = await api.engineStatus().catch(() => null);
    if (next) engine = { ...engine, ...next };
    renderAll();
  }

  function renderAll() {
    fillSeasonSelects();
    renderHome();
    renderHost();
    renderLocker();
  }

  async function boot() {
    if (!api) { document.body.textContent = 'Rewynd bridge unavailable.'; return; }
    const [info, state, profile, status, savedCosmetics] = await Promise.all([
      api.info(), api.getState(), api.getProfile().catch(() => null), api.engineStatus(), api.getCosmetics().catch(() => null),
    ]);
    $('app-version').textContent = `v${info.version || '1.1.0'}`;
    $('about-version').textContent = `Rewynd ${info.version || '1.1.0'}`;
    $('about-platform').textContent = info.platform === 'darwin' ? `macOS · ${info.arch}` : `Windows · ${info.arch}`;
    appState = { ...appState, ...(state || {}) };
    if (profile) appState.profile = profile;
    engine = { ...engine, ...(status || {}) };
    cosmetics = savedCosmetics?.items ? savedCosmetics : cosmetics;
    const selected = (engine.seasons || []).find((season) => season.selected && season.installed);
    selectedEra = selected?.eraId ?? Number(appState.era ?? 14);
    if (!DETAILS[selectedEra]) selectedEra = 14;
    bindEvents();
    renderAll();
    switchTab((location.hash || '#home').slice(1));
    await Promise.all([refreshLibrary(), loadHostEvents(selectedEra)]);
  }

  document.addEventListener('DOMContentLoaded', boot);
})();
