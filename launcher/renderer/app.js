(() => {
  const ERAS = window.REWYND_ERAS || [];
  const SITE_URL = 'https://adiwaddy.github.io/rewynd-archive/';
  const api = window.rewynd;
  const $ = (selector, root = document) => root.querySelector(selector);
  const $$ = (selector, root = document) => Array.from(root.querySelectorAll(selector));
  const esc = (value) =>
    String(value ?? '').replace(/[&<>"']/g, (char) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[char]));

  const PLAY_SVG = '<svg viewBox="0 0 24 24"><path d="M7 4.5v15l12-7.5z"/></svg>';
  const DOWNLOAD_BASE = 'https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/';
  const DOWNLOAD_FILES = {
    macArm: 'Rewynd-1.1.0-arm64.dmg',
    macIntel: 'Rewynd-1.1.0-x64.dmg',
    win: 'Rewynd-Setup-1.1.0.exe',
    winZip: 'Rewynd-Windows-1.1.0.zip',
    engineZip: 'Rewynd-Engine-1.1.0.zip',
  };
  const RANKS = [
    { name: 'Rookie', min: 0 },
    { name: 'Contender', min: 450 },
    { name: 'Veteran', min: 1400 },
    { name: 'Elite', min: 3200 },
    { name: 'Legend', min: 6500 },
  ];
  const TAB_TITLES = { home: 'Home', eras: 'Eras', locker: 'Locker', engine: 'Engine', downloads: 'Downloads', news: 'News', settings: 'Settings' };

  let state = {
    callsign: 'Drifter-01',
    era: 14,
    outfitEra: 14,
    sound: true,
    focusOnBlur: true,
    seenIntro: false,
    profile: null,
    outfitId: null,
    outfitName: '',
    outfitImage: '',
    outfitStyleImage: '',
    graphicsPreset: 'smooth',
  };
  let info = { version: '1.1.0', platform: 'darwin', arch: 'arm64', engineVersion: '1.1.0' };
  let engine = {
    platform: 'darwin', arch: 'arm64', supported: true, installed: false, ready: false, installing: false, verifying: false,
    running: false, version: null, versionStatus: 'missing', expectedVersion: '1.1.0', appPath: '', appExists: false,
    dataDir: '', freeGb: null, freeBytes: null, downloadBytes: 337427857, installedBytes: 2064664988, scriptAvailable: true,
    integrity: { state: 'not-installed', signed: false, fileCount: 0 }, verification: null,
  };
  let engineLog = [];
  let engineProgress = null;
  let library = { installed: false, cache: { logicalBytes: 0, allocatedBytes: 0 }, job: { active: false } };
  let libraryMessage = '';
  let libraryClearTimer = 0;
  let libraryClearArmed = false;
  let selectedEra = 14;
  let activeTab = 'home';
  let gameOpen = false;
  let toastTimer = 0;
  let coverTimer = 0;
  let cosmetics = { total: 0, items: [], source: 'empty' };
  let lockerVisible = 72;
  let lockerSearch = '';
  let lockerRarity = '';
  let lockerSort = 'featured';
  let activeCosmetic = null;
  let activeStyleImage = '';
  let cosmeticModalReturnFocus = null;
  let graphicsMessage = '';

  const eraMapUrl = (era) => era.mapUrl || `./assets/maps/era-${era.id}.jpg`;
  const eraSkinUrl = (era) => era.skinUrl || `./assets/skins/era-${era.id}.webp`;
  const eraById = (id) => ERAS.find((era) => era.id === id) || ERAS[ERAS.length - 1] || null;
  const currentEra = () => eraById(selectedEra) || eraById(state.era) || ERAS[0];
  const eraDisplayLabel = (era) => era.chapter === 0 ? 'Pre-Season · First Light' : `Chapter ${era.chapter} · Season ${era.season}`;
  const clampEra = (id) => {
    const n = Number(id);
    return Number.isInteger(n) && n >= 0 && n < ERAS.length ? n : 14;
  };

  function profileData() {
    const base = state.profile || {};
    return {
      callsign: base.callsign || state.callsign || 'Drifter-01',
      drops: Number(base.drops) || 0,
      wins: Number(base.wins) || 0,
      kills: Number(base.kills) || 0,
      points: Number(base.points) || 0,
    };
  }

  function rankFor(points) {
    let index = 0;
    for (let i = 0; i < RANKS.length; i += 1) {
      if (points >= RANKS[i].min) index = i;
    }
    const current = RANKS[index];
    const next = RANKS[index + 1] || null;
    const span = next ? next.min - current.min : 1;
    const progress = next ? Math.min(1, Math.max(0, (points - current.min) / span)) : 1;
    return { current, next, progress };
  }

  function toast(message) {
    const node = $('#toast');
    if (!node) return;
    node.textContent = message;
    node.classList.add('show');
    window.clearTimeout(toastTimer);
    toastTimer = window.setTimeout(() => node.classList.remove('show'), 2600);
  }

  function formatNumber(value) {
    return new Intl.NumberFormat('en-US').format(value);
  }

  function formatBytes(value) {
    const bytes = Math.max(0, Number(value) || 0);
    if (bytes < 1000) return `${formatNumber(bytes)} B`;
    const units = ['KB', 'MB', 'GB', 'TB'];
    let amount = bytes / 1000;
    let index = 0;
    while (amount >= 1000 && index < units.length - 1) { amount /= 1000; index += 1; }
    return `${amount >= 100 ? amount.toFixed(0) : amount >= 10 ? amount.toFixed(1) : amount.toFixed(2)} ${units[index]}`;
  }

  /* Outfit art is mirrored into compact local WebP sprite sheets. Old cached
     catalogs with direct image URLs still render through the <img> fallback. */
  function cosmeticImageMarkup(source, className = '', alt = '') {
    const base = cosmetics.sprites?.base || './cosmetics/atlas/';
    const sheets = cosmetics.sprites?.sheets || {};
    const match = /^sprite:([^#]+)#(\d+),(\d+)$/.exec(String(source || ''));
    if (match) {
      const sheet = sheets[match[1]];
      if (sheet) {
        const x = Number(match[2]);
        const y = Number(match[3]);
        const label = alt ? `role="img" aria-label="${esc(alt)}"` : 'aria-hidden="true"';
        return `<svg class="cosmetic-sprite ${esc(className)}" viewBox="0 0 ${sheet.tile} ${sheet.tile}" preserveAspectRatio="xMidYMid meet" ${label}><image href="${esc(base + sheet.file)}" x="${-x}" y="${-y}" width="${sheet.width}" height="${sheet.height}" /></svg>`;
      }
    }
    return `<img class="${esc(className)}" src="${esc(source || '')}" alt="${esc(alt)}" loading="lazy" decoding="async" />`;
  }

  /* ------------------------------------------------------------------ */
  /*  Navigation                                                         */
  /* ------------------------------------------------------------------ */

  function switchTab(tab, options = {}) {
    if (!TAB_TITLES[tab]) tab = 'home';
    activeTab = tab;
    $$('.nav-item').forEach((item) => item.classList.toggle('active', item.dataset.tab === tab));
    $$('.tab-panel').forEach((panel) => panel.classList.toggle('active', panel.id === `tab-${tab}`));
    const crumb = $('#crumb-current');
    if (crumb) crumb.textContent = TAB_TITLES[tab];
    const content = $('#content');
    if (content && !options.keepScroll) content.scrollTop = 0;
    if (location.hash !== `#${tab}`) {
      try { history.replaceState(null, '', `#${tab}`); } catch { /* ignore */ }
    }
  }

  function selectEra(id, options = {}) {
    selectedEra = clampEra(id);
    state.era = selectedEra;
    if (!options.silent) {
      api.setState({ era: selectedEra }).catch(() => undefined);
    }
    renderAll();
  }

  function showLaunchCover(era) {
    const cover = $('#launch-cover');
    if (!cover) return;
    const label = $('#launch-cover-era');
    if (label) label.textContent = `${era.label} · ${era.name}`;
    cover.classList.add('show');
    cover.setAttribute('aria-hidden', 'false');
  }

  function hideLaunchCover() {
    const cover = $('#launch-cover');
    if (!cover) return;
    cover.classList.remove('show');
    cover.setAttribute('aria-hidden', 'true');
    window.clearTimeout(coverTimer);
  }

  async function playEra(id) {
    const era = eraById(clampEra(id));
    if (!era || !api) return;
    if (gameOpen) {
      await api.play(era.id);
      return;
    }
    selectEra(era.id, { silent: true });
    api.setState({ era: era.id }).catch(() => undefined);
    showLaunchCover(era);
    try {
      const result = await api.play(era.id);
      if (!result || result.ok === false) {
        hideLaunchCover();
        if (result?.code === 'season-not-installed' && era.id === 14) {
          switchTab('downloads');
          libraryMessage = 'This season is not installed. Check storage, then choose Download & install.';
          renderLibrary();
        }
        toast(result?.error || 'Install the real Engine first.');
        return;
      }
      gameOpen = !result.focused;
      window.clearTimeout(coverTimer);
      coverTimer = window.setTimeout(hideLaunchCover, result.focused ? 500 : 1500);
    } catch {
      hideLaunchCover();
      toast('Could not open the real Engine.');
    }
  }

  /* ------------------------------------------------------------------ */
  /*  Renderers                                                          */
  /* ------------------------------------------------------------------ */

  function renderSidebar() {
    const era = currentEra();
    if (!era) return;
    const avatar = $('#user-avatar');
    const outfit = eraById(clampEra(state.outfitEra)) || era;
    if (avatar) {
      const label = state.outfitName || `${outfit.name} outfit`;
      avatar.innerHTML = cosmeticImageMarkup(state.outfitStyleImage || state.outfitImage || eraSkinUrl(outfit), 'avatar-art', label);
      avatar.classList.toggle('custom-cosmetic', Boolean(state.outfitImage));
      avatar.title = label;
      avatar.setAttribute('aria-label', label);
      avatar.querySelector('img')?.addEventListener('error', (event) => {
        event.currentTarget.src = eraSkinUrl(outfit);
      }, { once: true });
    }
    const callsign = $('#user-callsign');
    if (callsign) callsign.textContent = profileData().callsign;
    const userEra = $('#user-era');
    if (userEra) userEra.textContent = `${era.label} · ${era.name}`;
    const vault = $('#vault-detail');
    if (vault) vault.textContent = gameOpen ? 'Real Engine running' : 'Real Engine · local';
    const version = $('#version-chip');
    if (version) version.textContent = `v${info.version || '1.1.0'}`;
    renderEngineMini();
  }

  function engineStateLabel() {
    if (engine.installing) return engine.verifying ? 'Verifying install…' : 'Installing…';
    if (engine.verifying) return 'Verifying…';
    if (engine.running) return 'Running';
    if (engine.versionStatus === 'older') return 'Update needed';
    if (engine.versionStatus === 'newer') return 'Newer install';
    if (engine.installed && !engine.integrity?.signed) return 'Repair needed';
    if (engine.verification && !engine.verification.ok && engine.verification.state === 'repair-needed') return 'Repair needed';
    if (engine.installed) return engine.verification?.state === 'verified' ? 'Verified' : 'Installed';
    if (engine.platform !== 'darwin') return 'Mac only';
    return 'Not installed';
  }

  function renderEngineMini() {
    const card = $('#engine-mini');
    if (!card) return;
    const dot = $('#engine-mini-dot');
    const title = $('#engine-mini-title');
    const detail = $('#engine-mini-detail');
    const installed = Boolean(engine.installed);
    const working = Boolean(engine.installing || engine.verifying);
    card.classList.toggle('ready', installed && engine.integrity?.signed && !working);
    card.classList.toggle('busy', working);
    if (dot) dot.className = 'vault-dot';
    if (title) title.textContent = engine.verifying ? 'Verifying engine…' : engine.installing ? 'Installing engine…' : engine.running ? 'Engine running' : 'Rewynd Engine';
    if (detail) {
      detail.textContent = working
        ? 'Mac · signed files checked'
        : installed
          ? engine.versionStatus === 'older'
            ? `Mac · v${engine.version} · update needed`
            : !engine.integrity?.signed
              ? 'Mac · repair needed'
              : engine.verification?.state === 'verified'
                ? `Mac · v${engine.version || engine.expectedVersion} · verified`
                : `Mac · v${engine.version || engine.expectedVersion || '1.1.0'} · signed`
          : engine.platform === 'darwin'
            ? 'Mac · click to install'
            : 'Mac · desktop app';
    }
  }

  function renderHome() {
    const era = currentEra();
    if (!era) return;
    const hero = $('#home-hero');
    if (hero) hero.style.setProperty('--hero-accent', era.accent);
    const media = $('#home-hero-media');
    if (media) {
      media.style.backgroundImage = `url('./assets/hero-official.jpg')`;
    }
    $('#home-hero-label').textContent = `${era.label} · ${era.build}`;
    $('#home-hero-title').textContent = era.name;
    $('#home-hero-sub').textContent = era.subtitle || era.headline;
    $('#hero-play-label').textContent = `Play ${eraDisplayLabel(era)}`;
    const seasonPicker = $('#hero-season');
    if (seasonPicker) {
      const installed = new Set((engine.seasons || []).filter((season) => season.installed).map((season) => season.eraId));
      const choices = ERAS.filter((item) => installed.has(item.id) || item.id === 1 || item.id === 14 || item.id === selectedEra);
      seasonPicker.innerHTML = choices.map((item) => `<option value="${item.id}">${esc(eraDisplayLabel(item))}${installed.has(item.id) ? '' : item.id === 14 ? ' · available to install' : ' · not installed'}</option>`).join('');
      seasonPicker.value = String(selectedEra);
    }
    $('#home-hero-badge').textContent = `ERA ${String(era.id + 1).padStart(2, '0')} / ${ERAS.length}`;

    $('#home-era-title').textContent = era.name;
    $('#home-era-label').textContent = era.label;
    $('#home-era-map').src = eraMapUrl(era);
    $('#home-era-map').alt = `${era.label} island map`;
    $('#home-era-build').textContent = era.build;
    $('#home-era-headline').textContent = era.headline;
    $('#home-era-desc').textContent = era.description;
    $('#home-era-perk').textContent = `Perk · ${era.perk.name}`;
    $('#home-era-perk-desc').textContent = era.perk.desc;
    $('#home-era-facts').innerHTML = [
      ['Lobby', `${era.bots} players`],
      ['Storm', `×${Number(era.storm).toFixed(2)}`],
      ['Loot', era.loot >= 1.5 ? 'Generous' : era.loot >= 1.2 ? 'Balanced+' : 'Classic'],
      ['Island', era.mapName],
    ].map(([label, value]) => `<span>${esc(label)}<b>${esc(value)}</b></span>`).join('');

    const data = profileData();
    const rank = rankFor(data.points);
    $('#stat-drops').textContent = formatNumber(data.drops);
    $('#stat-wins').textContent = formatNumber(data.wins);
    $('#stat-kills').textContent = formatNumber(data.kills);
    $('#stat-points').textContent = formatNumber(data.points);
    $('#career-rank').textContent = rank.current.name;
    $('#career-bar-fill').style.width = `${Math.round(rank.progress * 100)}%`;
    $('#career-note').textContent = data.drops === 0
      ? 'Your first drop is one click away.'
      : rank.next
        ? `${formatNumber(rank.next.min - data.points)} points to ${rank.next.name}.`
        : 'Top rank reached. The island is yours.';

    const picks = [];
    [selectedEra, 0, 4, 7, 10, 14].forEach((id) => {
      if (picks.length < 4 && !picks.includes(id) && eraById(id)) picks.push(id);
    });
    $('#quick-grid').innerHTML = picks.map((id) => {
      const item = eraById(id);
      return `
        <button type="button" class="quick-item" data-quick="${item.id}" style="--quick-accent:${item.accent}" title="Drop into ${esc(item.name)}">
          <img src="${eraMapUrl(item)}" alt="" loading="lazy" />
          <span>
            <strong>${esc(item.label)}</strong>
            <em>${esc(item.name)}</em>
          </span>
        </button>`;
    }).join('');
  }

  function renderEras() {
    const era = currentEra();
    if (!era) return;
    $('#era-list').innerHTML = ERAS.map((item) => `
      <button type="button" role="option" aria-selected="${item.id === era.id}" class="era-row ${item.id === era.id ? 'active' : ''}" data-era-row="${item.id}" style="--era-accent:${item.accent}">
        <span class="era-row-code">${esc(item.code)}</span>
        <span class="era-row-copy">
          <strong>${esc(item.name)}</strong>
          <em>${esc(item.label)} · ${esc(item.build)}</em>
        </span>
        <span class="era-row-play" data-row-play="${item.id}" title="Drop into ${esc(item.name)}" aria-hidden="true">${PLAY_SVG}</span>
      </button>`).join('');

    $('#detail-map').src = eraMapUrl(era);
    $('#detail-map').alt = `${era.name} island map`;
    $('#detail-label').textContent = era.label;
    $('#detail-build').textContent = era.build;
    $('#detail-released').textContent = `${era.released} · ${era.label}`;
    $('#detail-name').textContent = era.name;
    $('#detail-sub').textContent = era.subtitle;
    $('#detail-desc').textContent = era.description;
    $('#detail-perk').textContent = `Perk · ${era.perk.name}`;
    $('#detail-perk-desc').textContent = era.perk.desc;
    $('#detail-facts').innerHTML = [
      ['Map', era.mapName],
      ['Lobby', `${era.bots} players`],
      ['Storm', `×${Number(era.storm).toFixed(2)}`],
      ['Loot', era.loot >= 1.5 ? 'Generous' : era.loot >= 1.2 ? 'Balanced+' : 'Classic'],
    ].map(([label, value]) => `<span>${esc(label)}<b>${esc(value)}</b></span>`).join('');
    $('#detail-play-label').textContent = `Drop into ${era.name}`;
    const detail = $('#era-detail');
    if (detail) detail.style.setProperty('--accent', era.accent);
    const activeRow = $(`.era-row[data-era-row="${era.id}"]`);
    if (activeRow && typeof activeRow.scrollIntoView === 'function') {
      activeRow.scrollIntoView({ block: 'nearest' });
    }
  }

  function filteredCosmetics() {
    const needle = lockerSearch.trim().toLocaleLowerCase();
    let rows = cosmetics.items.filter((item) => {
      if (lockerRarity && item.rarityId !== lockerRarity) return false;
      if (!needle) return true;
      return `${item.name} ${item.rarity} ${item.set} ${item.series}`.toLocaleLowerCase().includes(needle);
    });
    if (lockerSort === 'newest') {
      rows = [...rows].sort((a, b) => (b.added || '').localeCompare(a.added || '') || a.name.localeCompare(b.name));
    } else if (lockerSort === 'name') {
      rows = [...rows].sort((a, b) => a.name.localeCompare(b.name) || a.id.localeCompare(b.id));
    }
    if (state.outfitId) {
      rows = [...rows].sort((a, b) => Number(b.id === state.outfitId) - Number(a.id === state.outfitId));
    }
    return rows;
  }

  function renderLocker() {
    const grid = $('#locker-grid');
    if (!grid) return;
    const rarity = $('#locker-rarity');
    if (rarity && !rarity.dataset.ready) {
      const entries = new Map();
      cosmetics.items.forEach((item) => entries.set(item.rarityId, item.rarity));
      rarity.insertAdjacentHTML('beforeend', [...entries.entries()]
        .sort((a, b) => a[1].localeCompare(b[1]))
        .map(([id, label]) => `<option value="${esc(id)}">${esc(label)}</option>`).join(''));
      rarity.dataset.ready = '1';
    }
    const rows = filteredCosmetics();
    const visible = rows.slice(0, lockerVisible);
    grid.innerHTML = visible.map((item) => `
      <button type="button" class="locker-card ${item.id === state.outfitId ? 'selected' : ''}" data-cosmetic="${esc(item.id)}" aria-pressed="${item.id === state.outfitId}" aria-label="Preview ${esc(item.name)}">
        <span class="locker-card-glow" aria-hidden="true"></span>
        ${cosmeticImageMarkup(item.icon, 'locker-art', item.name)}
        <span class="locker-card-meta">
          <span>
            <strong>${esc(item.rarity)}</strong>
            <em>${esc(item.name)}</em>
            ${item.set ? `<small>${esc(item.set)}</small>` : ''}
          </span>
          <span class="locker-pick" aria-hidden="true">✓</span>
        </span>
      </button>`).join('');
    if (!visible.length) {
      grid.innerHTML = `<div class="locker-empty"><strong>No outfits found</strong><span>Try another name or clear the rarity filter.</span></div>`;
    }
    grid.querySelectorAll('img').forEach((image) => image.addEventListener('error', () => {
      image.src = './assets/skins/era-14.webp';
      image.classList.add('image-fallback');
    }, { once: true }));
    const count = $('#locker-count');
    if (count) count.textContent = `${formatNumber(rows.length)} of ${formatNumber(cosmetics.total || cosmetics.items.length)} outfits`;
    const catalogState = $('#locker-catalog-state');
    if (catalogState) {
      catalogState.textContent = cosmetics.source === 'live'
        ? 'Live catalog · just synced'
        : cosmetics.source === 'cache'
          ? 'Saved catalog · available offline'
          : cosmetics.source === 'bundled'
            ? 'Bundled catalog · private and offline'
            : cosmetics.items.length
              ? 'Offline catalog ready'
              : 'Catalog unavailable · era outfits still ready';
    }
    const more = $('#locker-more');
    if (more) {
      more.hidden = visible.length >= rows.length;
      more.textContent = rows.length > visible.length
        ? `Load ${Math.min(72, rows.length - visible.length)} more · ${formatNumber(rows.length - visible.length)} remaining`
        : '';
    }
  }

  function closeCosmeticModal() {
    const modal = $('#cosmetic-modal');
    if (!modal) return;
    modal.classList.remove('open');
    modal.setAttribute('aria-hidden', 'true');
    activeCosmetic = null;
    activeStyleImage = '';
    if (cosmeticModalReturnFocus?.isConnected) cosmeticModalReturnFocus.focus();
    cosmeticModalReturnFocus = null;
  }

  function renderCosmeticDetail() {
    if (!activeCosmetic) return;
    const item = activeCosmetic;
    const image = $('#cosmetic-detail-image');
    if (image) image.innerHTML = cosmeticImageMarkup(activeStyleImage || item.featured, 'cosmetic-detail-art', `${item.name} render`);
    $('#cosmetic-detail-name').textContent = item.name;
    $('#cosmetic-detail-rarity').textContent = item.rarity;
    $('#cosmetic-detail-set').textContent = item.set ? `Part of the ${item.set} set.` : 'Fully unlocked in your Rewynd locker.';
    const tags = [];
    if (item.chapter && item.season) tags.push(`Chapter ${item.chapter} · Season ${item.season}`);
    if (item.series) tags.push(item.series);
    if (item.added) tags.push(`Added ${item.added.slice(0, 10)}`);
    $('#cosmetic-detail-tags').innerHTML = tags.map((tag) => `<span>${esc(tag)}</span>`).join('');
    const styles = $('#cosmetic-styles');
    const select = $('#cosmetic-style-select');
    if (styles && select) {
      styles.hidden = !item.styles.length;
      select.innerHTML = `<option value="${esc(item.featured)}">Original style</option>${item.styles.map((style) => `<option value="${esc(style.image)}">${esc(style.name)}</option>`).join('')}`;
      select.value = activeStyleImage || item.featured;
    }
    const equip = $('#cosmetic-equip');
    if (equip) equip.textContent = state.outfitId === item.id ? 'Equipped ✓' : 'Equip outfit';
  }

  function openCosmeticModal(id, trigger) {
    const item = cosmetics.items.find((entry) => entry.id === id);
    const modal = $('#cosmetic-modal');
    if (!item || !modal) return;
    activeCosmetic = item;
    activeStyleImage = item.featured;
    cosmeticModalReturnFocus = trigger || document.activeElement;
    renderCosmeticDetail();
    modal.classList.add('open');
    modal.setAttribute('aria-hidden', 'false');
    $('#cosmetic-equip')?.focus();
  }

  function equipActiveCosmetic() {
    if (!activeCosmetic) return;
    state.outfitId = activeCosmetic.id;
    state.outfitName = activeCosmetic.name;
    state.outfitImage = activeCosmetic.featured;
    state.outfitStyleImage = activeStyleImage || activeCosmetic.featured;
    api.setState({
      outfitId: state.outfitId,
      outfitName: state.outfitName,
      outfitImage: state.outfitImage,
      outfitStyleImage: state.outfitStyleImage,
    }).catch(() => undefined);
    renderSidebar();
    renderLocker();
    toast(`${activeCosmetic.name} equipped.`);
    closeCosmeticModal();
  }

  function renderEngine() {
    const supported = engine.platform === 'darwin';
    const installed = Boolean(engine.installed);
    const installing = Boolean(engine.installing);
    const verifying = Boolean(engine.verifying);
    const working = installing || verifying;
    renderEngineMini();

    const label = $('#engine-status-label');
    if (label) {
      label.textContent = engineStateLabel();
      label.style.color = working ? 'var(--blue)' : installed && engine.integrity?.signed ? 'var(--lime)' : 'var(--cream)';
    }
    const versionEl = $('#engine-version-label');
    if (versionEl) versionEl.textContent = engine.version ? `v${engine.version} · ${engine.versionStatus}` : '—';
    const integrityEl = $('#engine-integrity-label');
    if (integrityEl) {
      const verification = engine.verification;
      integrityEl.textContent = verifying
        ? 'Checking…'
        : verification
          ? `${verification.state} · ${formatNumber(verification.checkedFiles || 0)} files`
          : engine.integrity?.signed
            ? `${formatNumber(engine.integrity.fileCount || 0)} files · list signed`
            : 'Repair needed';
    }
    const packageEl = $('#engine-package-label');
    if (packageEl) packageEl.textContent = `${formatBytes(engine.downloadBytes)} · ${formatBytes(engine.installedBytes)}`;
    const locEl = $('#engine-location-label');
    if (locEl) locEl.textContent = installed ? '~/Applications/Rewynd Engine.app' : '~/Applications';
    const diskEl = $('#engine-disk-label');
    if (diskEl) diskEl.textContent = typeof engine.freeBytes === 'number' ? `${formatBytes(engine.freeBytes)} free` : typeof engine.freeGb === 'number' ? `${engine.freeGb} GB free` : '—';
    const pill = $('#engine-art-pill');
    if (pill) pill.textContent = `REWYND ENGINE ${engine.expectedVersion || info.engineVersion || '1.1.0'}`;
    const platformPill = $('#engine-art-platform');
    if (platformPill) platformPill.textContent = `${engine.platform === 'darwin' ? 'MACOS' : String(engine.platform).toUpperCase()} · ${String(engine.arch || '').toUpperCase()}`;

    const installBtn = $('#engine-install');
    const installLabel = $('#engine-install-label');
    if (installBtn && installLabel) {
      installBtn.disabled = working || engine.versionStatus === 'newer';
      installLabel.textContent = installing
        ? 'Installing / repairing…'
        : installed
          ? engine.versionStatus === 'older' ? 'Update Rewynd Engine' : 'Repair / update engine'
          : 'Install Rewynd Engine';
    }
    const verifyBtn = $('#engine-verify');
    if (verifyBtn) {
      verifyBtn.disabled = !installed || working;
      verifyBtn.textContent = verifying ? 'Verifying signed files…' : 'Verify files';
    }
    const cancelBtn = $('#engine-cancel');
    if (cancelBtn) cancelBtn.hidden = !working;
    const progressPanel = $('#engine-progress');
    if (progressPanel) progressPanel.hidden = !working;
    const progressFill = $('#engine-progress-fill');
    const checked = Number(engineProgress?.checkedFiles) || 0;
    const total = Number(engineProgress?.totalFiles) || 0;
    const percent = verifying && total ? Math.min(100, checked / total * 100) : 8;
    if (progressFill) progressFill.style.width = `${percent}%`;
    const progressLabel = $('#engine-progress-label');
    if (progressLabel) {
      progressLabel.textContent = verifying && total
        ? `${formatNumber(checked)} of ${formatNumber(total)} signed files · ${Math.round(percent)}%`
        : installing ? 'Installer running. See the log below.' : 'Preparing signed file verification…';
    }
    const launchBtn = $('#engine-launch');
    if (launchBtn) {
      launchBtn.disabled = !installed || !engine.integrity?.signed || working || engine.versionStatus === 'older';
      launchBtn.textContent = engine.running ? 'Engine is running' : 'Open Rewynd Engine';
    }
    const revealBtn = $('#engine-reveal');
    if (revealBtn) revealBtn.style.display = installed || supported ? '' : 'none';

    const logState = $('#engine-log-state');
    const logDot = $('#engine-log-dot');
    if (logState) logState.textContent = verifying ? 'Verifying' : installing ? 'Installing' : engine.verification?.state === 'verified' ? 'Verified' : engineLog.length ? 'Ready' : 'Idle';
    if (logDot) logDot.classList.toggle('live', working);
    const logEl = $('#engine-log');
    if (logEl) {
      if (!engineLog.length) {
        logEl.textContent = installed
          ? `${engine.integrity?.message || 'Signed Engine files are present.'} Verify checks every file without downloading a season build.`
          : supported
            ? `Rewynd Engine is not installed yet. The package is ${formatBytes(engine.downloadBytes)} (${formatNumber(engine.downloadBytes)} bytes), with ${formatBytes(engine.installedBytes)} of files before game builds.`
            : 'Rewynd Engine installs from the Mac launcher. On Windows, download the engine package from Downloads.';
      } else {
        logEl.innerHTML = engineLog.map((entry) => `<span class="${esc(entry.tone || 'out')}">${esc(entry.line)}</span>`).join('\n');
        logEl.scrollTop = logEl.scrollHeight;
      }
    }

    const bannerAction = $('#banner-engine-action');
    const bannerLabel = $('#banner-engine-label');
    if (bannerAction && bannerLabel) {
      bannerAction.disabled = working;
      bannerLabel.textContent = verifying ? 'Verifying engine…' : installing ? 'Installing engine…' : installed ? 'Open Rewynd Engine' : 'Install Rewynd Engine';
    }
    const graphicsSelect = $('#engine-graphics-preset');
    if (graphicsSelect) {
      const preset = ['smooth', 'balanced', 'quality'].includes(state.graphicsPreset) ? state.graphicsPreset : 'smooth';
      graphicsSelect.value = preset;
    }
    const graphicsStatus = $('#engine-graphics-status');
    if (graphicsStatus) {
      const labels = { smooth: 'Smooth Mac', balanced: 'Balanced', quality: 'Quality' };
      graphicsStatus.textContent = graphicsMessage || `${labels[state.graphicsPreset] || 'Smooth Mac'} is selected.`;
    }

    const bannerOpen = $('#banner-engine-open');
    if (bannerOpen) bannerOpen.style.display = installed ? '' : 'none';
  }

  function renderLibrary() {
    const job = library.job || { active: false };
    const stateLabel = $('#library-state');
    if (stateLabel) {
      stateLabel.textContent = job.active
        ? ({ preparing: 'Preparing', downloading: 'Downloading', finalizing: 'Finalizing' }[job.stage] || 'Working')
        : library.installed ? 'Installed' : 'Not installed';
    }
    const install = $('#library-install');
    if (install) {
      install.disabled = Boolean(job.active);
      install.textContent = library.installed ? 'Verify & repair' : 'Download & install';
    }
    const plan = $('#library-plan');
    if (plan) plan.disabled = Boolean(job.active);
    const cancel = $('#library-cancel');
    if (cancel) cancel.hidden = !job.active;
    const reveal = $('#library-reveal');
    if (reveal) reveal.hidden = !library.installed;
    const progress = $('#library-progress');
    if (progress) progress.hidden = !job.active;
    const fill = $('#library-progress-fill');
    const completed = Number(job.completedBytes) || 0;
    const total = Number(job.totalBytes) || 0;
    const percentage = total > 0 ? Math.min(100, completed / total * 100) : job.active ? 3 : 0;
    if (fill) fill.style.width = `${percentage}%`;
    const progressLabel = $('#library-progress-label');
    if (progressLabel) {
      progressLabel.textContent = total > 0
        ? `${formatBytes(completed)} of ${formatBytes(total)} · ${Math.round(percentage)}%`
        : ({ preparing: 'Verifying the live manifest…', downloading: 'Preparing verified chunks…', finalizing: 'Registering the season…' }[job.stage] || 'Working…');
    }
    const message = $('#library-message');
    if (message) {
      message.textContent = libraryMessage || (job.active
        ? 'Verified chunks and existing data are reused automatically. Pause keeps resumable data.'
        : library.installed
          ? 'This season is registered in the real Engine. Verify checks existing files before downloading anything.'
          : 'Check the live plan first. Nothing large downloads until you choose Download & install.');
    }
    const cache = library.cache || {};
    const cacheStats = $('#library-cache-stats');
    if (cacheStats) {
      const objects = (cache.chunkObjects || 0) + (cache.fileObjects || 0);
      cacheStats.textContent = objects
        ? `${formatNumber(objects)} objects · ${formatBytes(cache.logicalBytes)} logical · ${formatBytes(cache.allocatedBytes)} on disk`
        : 'Shared cache is empty.';
    }
  }

  function renderDownloads() {
    const version = info.version || '1.1.0';
    $('#dl-version').textContent = version;
    $('#about-version').textContent = version;
    const platformLabel = info.platform === 'darwin'
      ? `macOS · ${info.arch}`
      : info.platform === 'win32'
        ? `Windows · ${info.arch}`
        : `${info.platform} · ${info.arch}`;
    $('#about-platform').textContent = platformLabel;
    const mode = $('#about-engine-mode');
    if (mode) mode.textContent = 'Real Engine · local';
  }

  function renderSettings() {
    const data = profileData();
    const input = $('#set-callsign');
    if (input && document.activeElement !== input) input.value = data.callsign;
    const select = $('#set-era');
    if (select && !select.dataset.ready) {
      select.innerHTML = ERAS.map((item) => `<option value="${item.id}">${esc(item.label)} · ${esc(item.name)}</option>`).join('');
      select.dataset.ready = '1';
    }
    if (select) select.value = String(selectedEra);
  }

  function renderAll() {
    renderSidebar();
    renderHome();
    renderEras();
    renderLocker();
    renderEngine();
    renderLibrary();
    renderDownloads();
    renderSettings();
  }

  function syncFromState(next) {
    if (!next || typeof next !== 'object') return;
    state = { ...state, ...next };
    selectedEra = clampEra(state.era);
    renderAll();
  }

  async function installEngineNow() {
    if (!api || !api.installEngine) return;
    try {
      const result = await api.installEngine();
      if (result && result.ok === false) {
        engineLog = [...engineLog, { line: result.error || 'Could not start the installer.', tone: 'err' }];
        renderEngine();
        toast(result.error || 'Could not start the installer.');
      }
    } catch (error) {
      toast('Could not start the Rewynd Engine installer.');
    }
  }

  async function verifyEngineNow() {
    if (!api || !api.verifyEngine) return;
    try {
      const result = await api.verifyEngine();
      if (result && result.ok === false && result.state !== 'cancelled') toast(result.message || 'Engine verification needs attention.');
    } catch {
      toast('Could not verify the Rewynd Engine.');
    }
  }

  async function cancelEngineWorkNow() {
    if (!api || !api.cancelEngineWork) return;
    try {
      const result = await api.cancelEngineWork();
      if (result?.ok) toast('Stopping Engine work. Verified partial downloads are kept.');
    } catch {
      toast('Could not stop the current Engine task.');
    }
  }

  async function launchEngineNow() {
    await playEra(selectedEra);
  }

  /* ------------------------------------------------------------------ */
  /*  Events                                                             */
  /* ------------------------------------------------------------------ */

  function bindEvents() {
    $$('.nav-item').forEach((item) => {
      item.addEventListener('click', () => switchTab(item.dataset.tab));
    });

    document.addEventListener('click', (event) => {
      const target = event.target instanceof Element ? event.target : null;
      if (!target) return;

      const goto = target.closest('[data-goto]');
      if (goto) {
        switchTab(goto.dataset.goto);
        return;
      }

      const battleworld = target.closest('[data-battleworld]');
      if (battleworld) {
        api.openExternal(new URL('?experience=battleworld', SITE_URL).href).catch(() => undefined);
        toast('Opening Battleworld · Chapter 2: Doomsday…');
        return;
      }

      const quick = target.closest('[data-quick]');
      if (quick) {
        playEra(Number(quick.dataset.quick));
        return;
      }

      const rowPlay = target.closest('[data-row-play]');
      if (rowPlay) {
        event.stopPropagation();
        playEra(Number(rowPlay.dataset.rowPlay));
        return;
      }

      const eraRow = target.closest('[data-era-row]');
      if (eraRow) {
        selectEra(Number(eraRow.dataset.eraRow));
        return;
      }

      const cosmetic = target.closest('[data-cosmetic]');
      if (cosmetic) {
        openCosmeticModal(cosmetic.dataset.cosmetic, cosmetic);
        return;
      }

      const locker = target.closest('[data-locker]');
      if (locker) {
        const id = clampEra(locker.dataset.locker);
        state.outfitEra = id;
        api.setState({ outfitEra: id }).catch(() => undefined);
        renderSidebar();
        renderLocker();
        const era = eraById(id);
        toast(`${era.name} outfit equipped.`);
        return;
      }

      const download = target.closest('[data-download]');
      if (download) {
        const key = download.dataset.download;
        const file = DOWNLOAD_FILES[key];
        if (file) {
          api.openExternal(DOWNLOAD_BASE + file).catch(() => undefined);
          toast('Opening your download…');
        }
      }
    });

    $('#hero-season').addEventListener('change', async (event) => {
      const eraId = Number(event.target.value);
      const picker = event.currentTarget;
      selectEra(eraId);
      const installed = (engine.seasons || []).some((season) => season.installed && season.eraId === eraId);
      if (!installed) {
        toast(`${eraDisplayLabel(currentEra())} selected. Install its game files to play.`);
        return;
      }
      picker.disabled = true;
      try {
        const result = await api.selectSeason(eraId);
        if (!result?.ok) {
          toast(result?.error || 'Could not select that season.');
          return;
        }
        toast(`${eraDisplayLabel(currentEra())} selected. Press Play when you’re ready.`);
      } catch {
        toast('Could not select that season.');
      } finally {
        picker.disabled = false;
      }
    });
    $('#hero-play').addEventListener('click', () => playEra(selectedEra));
    $('#hero-change-era').addEventListener('click', () => switchTab('eras'));
    $('#detail-play').addEventListener('click', () => playEra(selectedEra));
    $('#detail-outfit').addEventListener('click', () => {
      switchTab('locker');
      const id = selectedEra;
      state.outfitEra = id;
      api.setState({ outfitEra: id }).catch(() => undefined);
      renderLocker();
      renderSidebar();
    });
    $('#vault-play').addEventListener('click', () => playEra(selectedEra));
    $('#news-play').addEventListener('click', () => playEra(14));

    $('#locker-search-input').addEventListener('input', (event) => {
      lockerSearch = event.target.value;
      lockerVisible = 72;
      renderLocker();
    });
    $('#locker-rarity').addEventListener('change', (event) => {
      lockerRarity = event.target.value;
      lockerVisible = 72;
      renderLocker();
    });
    $('#locker-sort').addEventListener('change', (event) => {
      lockerSort = event.target.value;
      lockerVisible = 72;
      renderLocker();
    });
    $('#locker-more').addEventListener('click', () => {
      lockerVisible += 72;
      renderLocker();
    });
    $('#locker-refresh').addEventListener('click', async () => {
      const button = $('#locker-refresh');
      button.disabled = true;
      button.textContent = 'Syncing…';
      try {
        const next = await api.refreshCosmetics();
        if (next?.items) cosmetics = next;
        renderLocker();
        toast(next?.source === 'bundled' ? `${formatNumber(cosmetics.total)} outfits ready.` : `${formatNumber(cosmetics.total)} outfits synced.`);
      } catch {
        toast('Could not reach the live catalog. Your saved locker still works.');
      } finally {
        button.disabled = false;
        button.textContent = 'Sync';
      }
    });
    $$('[data-cosmetic-close]').forEach((button) => button.addEventListener('click', closeCosmeticModal));
    $('#cosmetic-style-select').addEventListener('change', (event) => {
      activeStyleImage = event.target.value;
      renderCosmeticDetail();
    });
    $('#cosmetic-equip').addEventListener('click', equipActiveCosmetic);

    $('#library-plan').addEventListener('click', async () => {
      const button = $('#library-plan');
      button.disabled = true;
      libraryMessage = 'Fetching the verified manifest and checking existing files…';
      renderLibrary();
      try {
        const result = await api.planLibrary();
        library.plan = result.plan;
        libraryMessage = `${formatBytes(result.plan.missingChunkBytes)} to download after cache reuse · ${formatBytes(result.plan.installBytes)} installed files to materialize.`;
        toast('Storage plan ready.');
      } catch (error) {
        libraryMessage = `Could not check the season channel: ${error.message || 'network error'}`;
        toast('Could not prepare the season.');
      } finally {
        button.disabled = false;
        renderLibrary();
      }
    });
    $('#library-install').addEventListener('click', async () => {
      try {
        const result = await api.installLibrary();
        if (result?.ok === false) throw new Error(result.error || 'Could not start the download.');
        libraryMessage = 'Starting the verified season download…';
        renderLibrary();
      } catch (error) {
        libraryMessage = error.message || 'Could not start the download.';
        toast('Could not start the season download.');
        renderLibrary();
      }
    });
    $('#library-cancel').addEventListener('click', async () => {
      try { await api.cancelLibrary(); } catch { /* status will show the result */ }
    });
    $('#library-reveal').addEventListener('click', () => api.revealLibrary().catch(() => undefined));
    $('#library-cache-cleanup').addEventListener('click', async () => {
      try {
        const result = await api.cleanupLibrary();
        libraryMessage = `Removed ${formatNumber(result.removedFiles)} stale temporary files. Completed season data was kept.`;
        library = { ...library, ...(await api.getLibraryStatus()) };
      } catch (error) {
        libraryMessage = error.message || 'Cleanup is unavailable during a download.';
      }
      renderLibrary();
    });
    $('#library-cache-clear').addEventListener('click', async () => {
      const button = $('#library-cache-clear');
      if (!libraryClearArmed) {
        libraryClearArmed = true;
        button.textContent = 'Click again to confirm cache removal';
        window.clearTimeout(libraryClearTimer);
        libraryClearTimer = window.setTimeout(() => {
          libraryClearArmed = false;
          button.textContent = 'Clear reusable data…';
        }, 6000);
        return;
      }
      window.clearTimeout(libraryClearTimer);
      libraryClearArmed = false;
      button.textContent = 'Clear reusable data…';
      try {
        await api.clearLibraryCache();
        library = { ...library, ...(await api.getLibraryStatus()) };
        library.plan = null;
        libraryMessage = 'Reusable data cleared. Installed seasons were kept; future repairs may need to download again.';
      } catch (error) {
        libraryMessage = error.message || 'Could not clear the cache during a download.';
      }
      renderLibrary();
    });

    $('#set-callsign-save').addEventListener('click', async () => {
      const input = $('#set-callsign');
      const callsign = (input.value || '').trim().slice(0, 18) || 'Drifter-01';
      input.value = callsign;
      state.callsign = callsign;
      if (state.profile) state.profile.callsign = callsign;
      await api.setState({ callsign, profile: state.profile || null });
      toast('Callsign saved.');
      renderAll();
    });
    $('#set-callsign').addEventListener('keydown', (event) => {
      if (event.key === 'Enter') $('#set-callsign-save').click();
    });
    $('#set-era').addEventListener('change', (event) => {
      selectEra(Number(event.target.value));
      toast(`${currentEra().name} set as default drop.`);
    });
    $('#banner-engine-action').addEventListener('click', () => {
      if (engine.installed && !engine.installing && !engine.verifying) launchEngineNow();
      else installEngineNow();
    });
    $('#banner-engine-open').addEventListener('click', () => launchEngineNow());
    $('#engine-install').addEventListener('click', () => installEngineNow());
    $('#engine-verify').addEventListener('click', () => verifyEngineNow());
    $('#engine-cancel').addEventListener('click', () => cancelEngineWorkNow());
    $('#engine-launch').addEventListener('click', () => launchEngineNow());
    $('#engine-reveal').addEventListener('click', () => api.revealEngine && api.revealEngine().catch(() => undefined));
    $('#engine-graphics-preset').addEventListener('change', (event) => {
      graphicsMessage = '';
      const status = $('#engine-graphics-status');
      if (status) status.textContent = `${event.target.options[event.target.selectedIndex].text} selected. Click Apply to save it.`;
    });
    $('#engine-graphics-save').addEventListener('click', async () => {
      const button = $('#engine-graphics-save');
      const preset = $('#engine-graphics-preset').value;
      button.disabled = true;
      try {
        const result = await api.setGraphicsPreset(preset);
        state.graphicsPreset = result.preset;
        graphicsMessage = 'Saved. This profile will be applied before the next launch.';
        toast('Graphics profile saved.');
      } catch {
        graphicsMessage = 'Could not write the game config. Try again after closing the Engine.';
        toast('Could not apply the graphics profile.');
      } finally {
        button.disabled = false;
        renderEngine();
      }
    });

    $('#btn-min').addEventListener('click', () => api.minimize());
    $('#btn-max').addEventListener('click', () => api.toggleMaximize());
    $('#btn-close').addEventListener('click', () => api.close());

    window.addEventListener('keydown', (event) => {
      const modal = $('#cosmetic-modal');
      if (event.key === 'Escape' && modal?.classList.contains('open')) {
        event.preventDefault();
        closeCosmeticModal();
        return;
      }
      if (event.key === '/' && activeTab === 'locker' && !modal?.classList.contains('open')) {
        event.preventDefault();
        $('#locker-search-input')?.focus();
        return;
      }
      const tag = event.target && event.target.tagName;
      if (tag === 'INPUT' || tag === 'SELECT' || tag === 'TEXTAREA') return;
      if (event.ctrlKey || event.metaKey || event.altKey) return;
      const index = Number(event.key);
      if (Number.isInteger(index) && index >= 1 && index <= 7) {
        switchTab(['home', 'eras', 'locker', 'engine', 'downloads', 'news', 'settings'][index - 1]);
      }
      if (event.key === 'Enter' && activeTab === 'eras') playEra(selectedEra);
      if (event.key === 'Enter' && activeTab === 'locker') switchTab('home');
    });

    api.onStateChanged((next) => syncFromState(next));
    api.onProfile((profile) => {
      if (!profile) return;
      state.profile = profile;
      renderAll();
    });
    if (api.onCosmeticsUpdated) {
      api.onCosmeticsUpdated((next) => {
        if (!next?.items) return;
        cosmetics = next;
        renderLocker();
      });
    }
    if (api.onLibraryStatus) {
      api.onLibraryStatus((job) => {
        if (!job) return;
        library.job = job;
        renderLibrary();
      });
    }
    if (api.onLibraryProgress) {
      api.onLibraryProgress((progress) => {
        if (!progress) return;
        library.job = { ...progress };
        renderLibrary();
      });
    }
    if (api.onLibraryDone) {
      api.onLibraryDone(async (result) => {
        if (!result) return;
        library.job = { active: false, lastResult: result };
        libraryMessage = result.ok
          ? 'Chapter 2 · Season 4 is ready. Choose it on Home and press Play.'
          : result.cancelled
            ? 'Download paused. Verified data is ready to resume next time.'
            : `Download stopped: ${result.error || 'unknown error'}`;
        const [nextLibrary, nextEngine] = await Promise.all([
          api.getLibraryStatus().catch(() => ({})),
          api.engineStatus().catch(() => null),
        ]);
        library = { ...library, ...nextLibrary };
        if (nextEngine) engine = { ...engine, ...nextEngine };
        library.job = { active: false, lastResult: result };
        renderLibrary();
        renderHome();
        toast(result.ok ? 'Season installed. Choose it on Home to play.' : result.cancelled ? 'Download paused.' : 'Season download stopped.');
      });
    }
    if (api.onEngineStatus) {
      api.onEngineStatus((status) => {
        if (!status) return;
        engine = { ...engine, ...status };
        if (!status.verifying) engineProgress = null;
        renderEngine();
        renderHome();
      });
    }
    if (api.onEngineLog) {
      api.onEngineLog((entry) => {
        if (!entry) return;
        engineLog = [...engineLog.slice(-160), entry];
        renderEngine();
      });
    }
    if (api.onEngineProgress) {
      api.onEngineProgress((progress) => {
        engineProgress = progress;
        renderEngine();
      });
    }
    if (api.onEngineDone) {
      api.onEngineDone((result) => {
        const action = result?.action || 'install';
        engineLog = [...engineLog.slice(-160), {
          line: result && result.ok
            ? action === 'verify' ? 'Every signed Engine file matches this release.' : action === 'repair' ? 'Repair finished and the installed files passed verification.' : 'Rewynd Engine finished installing.'
            : result?.cancelled ? 'Engine work stopped safely.' : action === 'verify' ? 'Verification found files that need attention.' : 'Install did not complete. Check the log above.',
          tone: result && result.ok ? 'ok' : result?.cancelled ? 'out' : 'err',
        }];
        renderEngine();
        if (result && result.ok) toast(action === 'verify' ? 'Engine files verified.' : 'Rewynd Engine is ready.');
        else if (result?.cancelled) toast('Engine work stopped. Partial downloads were kept.');
        else toast(action === 'verify' ? 'Engine verification needs attention.' : 'Engine install failed — see the log.');
      });
    }
  }

  /* ------------------------------------------------------------------ */
  /*  Boot                                                               */
  /* ------------------------------------------------------------------ */

  function normalizeRemoteEra(raw, manifestUrl, base) {
    if (!raw || typeof raw !== 'object') return null;
    const id = Number(raw.id);
    if (!Number.isInteger(id) || id < 0) return null;
    const text = (key, fallback) => (typeof raw[key] === 'string' && raw[key].trim() ? raw[key] : fallback);
    const num = (key, fallback) => (Number.isFinite(Number(raw[key])) ? Number(raw[key]) : fallback);
    const asset = (value, fallback) => {
      if (typeof value !== 'string' || !value.trim()) return fallback;
      try { return new URL(value, manifestUrl).href; } catch { return fallback; }
    };
    const perkRaw = raw.perk && typeof raw.perk === 'object' ? raw.perk : {};
    const kinds = Array.isArray(perkRaw.kinds) ? perkRaw.kinds.filter((k) => typeof k === 'string') : [];
    return {
      ...base,
      ...raw,
      id,
      code: text('code', String(id).padStart(2, '0')),
      chapter: num('chapter', base.chapter),
      season: num('season', id),
      label: text('label', `ERA ${id + 1}`),
      name: text('name', `Rewynd Era ${id + 1}`),
      subtitle: text('subtitle', 'A new chapter of Rewynd.'),
      description: text('description', 'A new era has arrived on the island.'),
      headline: text('headline', 'A new era has arrived.'),
      released: text('released', ''),
      mapName: text('mapName', 'Rewynd Island'),
      accent: text('accent', base.accent),
      accent2: text('accent2', base.accent2),
      build: text('build', 'Rewynd Engine'),
      loot: num('loot', base.loot),
      storm: num('storm', base.storm),
      bots: Math.max(4, Math.round(num('bots', base.bots))),
      perk: {
        name: typeof perkRaw.name === 'string' ? perkRaw.name : 'New Era',
        desc: typeof perkRaw.desc === 'string' ? perkRaw.desc : 'A fresh perk for a fresh era.',
        kinds: kinds.length ? kinds : base.perk.kinds,
      },
      mapUrl: asset(raw.map ?? raw.mapUrl, base.mapUrl),
      skinUrl: asset(raw.skin ?? raw.skinUrl, base.skinUrl),
    };
  }

  async function loadRemoteSeasons() {
    if (typeof fetch !== 'function' || !ERAS.length) return;
    const base = ERAS[ERAS.length - 1];
    const tryManifest = async (url, timeoutMs) => {
      const controller = new AbortController();
      const timer = window.setTimeout(() => controller.abort(), timeoutMs);
      try {
        const response = await fetch(url, { signal: controller.signal, cache: 'no-store' });
        if (!response.ok) return null;
        const data = await response.json();
        return { url: response.url || url, entries: Array.isArray(data.seasons) ? data.seasons : [] };
      } catch {
        return null;
      } finally {
        window.clearTimeout(timer);
      }
    };
    const remote = (await tryManifest(`${SITE_URL}seasons/manifest.json?t=${Date.now()}`, 1800))
      || (await tryManifest('./seasons/manifest.json', 800));
    if (!remote) return;
    for (const entry of remote.entries) {
      const era = normalizeRemoteEra(entry, remote.url, base);
      if (!era) continue;
      const index = ERAS.findIndex((item) => item.id === era.id);
      if (index >= 0) ERAS[index] = era;
      else ERAS.push(era);
    }
    ERAS.sort((a, b) => a.id - b.id);
  }

  async function boot() {
    if (!api) {
      document.body.innerHTML = '<div style="padding:40px;font-family:sans-serif;color:#f3f0e6">Launcher bridge unavailable.</div>';
      return;
    }
    try {
      const [appInfo, savedState, liveProfile, engineInfo, savedCosmetics, libraryInfo] = await Promise.all([
        api.info(),
        api.getState(),
        api.getProfile().catch(() => null),
        api.engineStatus ? api.engineStatus().catch(() => null) : Promise.resolve(null),
        api.getCosmetics ? api.getCosmetics().catch(() => null) : Promise.resolve(null),
        api.getLibraryStatus ? api.getLibraryStatus().catch(() => null) : Promise.resolve(null),
      ]);
      info = { ...info, ...(appInfo || {}) };
      document.body.classList.add(info.platform === 'darwin' ? 'is-mac' : info.platform === 'win32' ? 'is-win' : 'is-other');
      state = { ...state, ...(savedState || {}) };
      if (liveProfile) state.profile = liveProfile;
      if (engineInfo) engine = { ...engine, ...engineInfo };
      if (savedCosmetics?.items) cosmetics = savedCosmetics;
      if (libraryInfo) library = { ...library, ...libraryInfo };
      if (state.outfitEra === undefined || state.outfitEra === null) state.outfitEra = clampEra(state.era);
      const savedEra = clampEra(state.era);
      const installedEras = new Set((engine.seasons || [])
        .filter((season) => season.installed && Number.isInteger(season.eraId))
        .map((season) => season.eraId));
      const engineSelected = (engine.seasons || []).find((season) => season.selected && season.installed && Number.isInteger(season.eraId));
      selectedEra = engineSelected?.eraId ?? (installedEras.has(savedEra) ? savedEra : installedEras.values().next().value ?? savedEra);
      state.era = selectedEra;
      if (selectedEra !== savedEra) api.setState({ era: selectedEra }).catch(() => undefined);
      gameOpen = await api.isGameOpen().catch(() => false);
    } catch {
      /* render defaults */
    }

    await loadRemoteSeasons();
    renderAll();
    bindEvents();

    const initialTab = (location.hash || '#home').replace('#', '');
    switchTab(TAB_TITLES[initialTab] ? initialTab : 'home', { keepScroll: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot);
  } else {
    boot();
  }
})();
