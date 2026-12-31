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
  let info = { version: '1.1.0', platform: 'darwin', arch: 'arm64', gamePort: 41731, engineVersion: '1.1.0' };
  let engine = {
    platform: 'darwin', arch: 'arm64', supported: true, installed: false, installing: false,
    running: false, version: null, expectedVersion: '1.1.0', appPath: '', appExists: false,
    dataDir: '', freeGb: null, scriptAvailable: true,
  };
  let engineLog = [];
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
        toast(result?.error || 'The vault is not ready yet.');
        return;
      }
      gameOpen = !result.focused;
      window.clearTimeout(coverTimer);
      coverTimer = window.setTimeout(hideLaunchCover, result.focused ? 500 : 1500);
    } catch {
      hideLaunchCover();
      toast('Could not open the arena window.');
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
    if (engine.installing) return 'Installing…';
    if (engine.running) return 'Running';
    if (engine.installed) return 'Installed';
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
    card.classList.toggle('ready', installed && !engine.installing);
    card.classList.toggle('busy', Boolean(engine.installing));
    if (dot) dot.className = 'vault-dot';
    if (title) title.textContent = engine.installing ? 'Installing engine…' : engine.running ? 'Engine running' : 'Rewynd Engine';
    if (detail) {
      detail.textContent = engine.installing
        ? 'Mac · setting up'
        : installed
          ? `Mac · v${engine.version || engine.expectedVersion || '1.1.0'} ready`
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
    $('#hero-play-label').textContent = `Drop into ${era.name}`;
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
    renderEngineMini();

    const label = $('#engine-status-label');
    if (label) {
      label.textContent = engineStateLabel();
      label.style.color = installing ? 'var(--blue)' : installed ? 'var(--lime)' : 'var(--cream)';
    }
    const versionEl = $('#engine-version-label');
    if (versionEl) versionEl.textContent = engine.version ? `v${engine.version}` : '—';
    const locEl = $('#engine-location-label');
    if (locEl) locEl.textContent = installed ? '~/Applications/Rewynd Engine.app' : '~/Applications';
    const diskEl = $('#engine-disk-label');
    if (diskEl) diskEl.textContent = typeof engine.freeGb === 'number' ? `${engine.freeGb} GB free` : '—';
    const pill = $('#engine-art-pill');
    if (pill) pill.textContent = `REWYND ENGINE ${engine.expectedVersion || info.engineVersion || '1.1.0'}`;
    const platformPill = $('#engine-art-platform');
    if (platformPill) platformPill.textContent = `${engine.platform === 'darwin' ? 'MACOS' : String(engine.platform).toUpperCase()} · ${String(engine.arch || '').toUpperCase()}`;

    const installBtn = $('#engine-install');
    const installLabel = $('#engine-install-label');
    if (installBtn && installLabel) {
      installBtn.disabled = installing;
      installLabel.textContent = installing
        ? 'Installing Rewynd Engine…'
        : installed
          ? 'Repair / update engine'
          : 'Install Rewynd Engine';
    }
    const launchBtn = $('#engine-launch');
    if (launchBtn) {
      launchBtn.disabled = !installed || installing;
      launchBtn.textContent = engine.running ? 'Engine is running' : 'Open Rewynd Engine';
    }
    const revealBtn = $('#engine-reveal');
    if (revealBtn) revealBtn.style.display = installed || supported ? '' : 'none';

    const logState = $('#engine-log-state');
    const logDot = $('#engine-log-dot');
    if (logState) logState.textContent = installing ? 'Installing' : engineLog.length ? 'Ready' : 'Idle';
    if (logDot) logDot.classList.toggle('live', installing);
    const logEl = $('#engine-log');
    if (logEl) {
      if (!engineLog.length) {
        logEl.textContent = installed
          ? `Rewynd Engine ${engine.version || ''} is installed. Press Open Rewynd Engine to play.`.trim()
          : supported
            ? 'Rewynd Engine is not installed yet. Press Install to set it up.'
            : 'Rewynd Engine installs from the Mac launcher. On Windows, download the engine package from Downloads.';
      } else {
        logEl.innerHTML = engineLog.map((entry) => `<span class="${esc(entry.tone || 'out')}">${esc(entry.line)}</span>`).join('\n');
        logEl.scrollTop = logEl.scrollHeight;
      }
    }

    const bannerAction = $('#banner-engine-action');
    const bannerLabel = $('#banner-engine-label');
    if (bannerAction && bannerLabel) {
      bannerAction.disabled = installing;
      bannerLabel.textContent = installing ? 'Installing engine…' : installed ? 'Open Rewynd Engine' : 'Install Rewynd Engine';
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
    $('#about-port').textContent = String(info.gamePort || 41731);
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
    const sound = $('#set-sound');
    if (sound) sound.setAttribute('aria-checked', String(Boolean(state.sound)));
    const focus = $('#set-focus');
    if (focus) focus.setAttribute('aria-checked', String(Boolean(state.focusOnBlur)));
  }

  function renderAll() {
    renderSidebar();
    renderHome();
    renderEras();
    renderLocker();
    renderEngine();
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

  async function launchEngineNow() {
    if (!api || !api.launchEngine) return;
    try {
      const result = await api.launchEngine();
      if (result && result.ok === false) {
        toast(result.error || 'Install Rewynd Engine first.');
        return;
      }
      toast('Opening Rewynd Engine…');
    } catch {
      toast('Could not open Rewynd Engine.');
    }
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
    $('#set-sound').addEventListener('click', async () => {
      state.sound = !state.sound;
      await api.setState({ sound: state.sound });
      renderSettings();
      toast(`Sound ${state.sound ? 'on' : 'off'}.`);
    });
    $('#set-focus').addEventListener('click', async () => {
      state.focusOnBlur = !state.focusOnBlur;
      await api.setState({ focusOnBlur: state.focusOnBlur });
      renderSettings();
      toast(`Focus Mode on tab switch ${state.focusOnBlur ? 'on' : 'off'}.`);
    });

    $('#banner-engine-action').addEventListener('click', () => {
      if (engine.installed && !engine.installing) launchEngineNow();
      else installEngineNow();
    });
    $('#banner-engine-open').addEventListener('click', () => launchEngineNow());
    $('#engine-install').addEventListener('click', () => installEngineNow());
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
    api.onGameClosed(() => {
      gameOpen = false;
      hideLaunchCover();
      renderSidebar();
      toast('Welcome back. Career card updated.');
    });
    if (api.onEngineStatus) {
      api.onEngineStatus((status) => {
        if (!status) return;
        engine = { ...engine, ...status };
        renderEngine();
      });
    }
    if (api.onEngineLog) {
      api.onEngineLog((entry) => {
        if (!entry) return;
        engineLog = [...engineLog.slice(-160), entry];
        renderEngine();
      });
    }
    if (api.onEngineDone) {
      api.onEngineDone((result) => {
        engineLog = [...engineLog.slice(-160), {
          line: result && result.ok ? 'Rewynd Engine finished installing.' : 'Install did not complete. Check the log above.',
          tone: result && result.ok ? 'ok' : 'err',
        }];
        renderEngine();
        if (result && result.ok) toast('Rewynd Engine is ready.');
        else toast('Engine install failed — see the log.');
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
      const [appInfo, savedState, liveProfile, engineInfo, savedCosmetics] = await Promise.all([
        api.info(),
        api.getState(),
        api.getProfile().catch(() => null),
        api.engineStatus ? api.engineStatus().catch(() => null) : Promise.resolve(null),
        api.getCosmetics ? api.getCosmetics().catch(() => null) : Promise.resolve(null),
      ]);
      info = { ...info, ...(appInfo || {}) };
      document.body.classList.add(info.platform === 'darwin' ? 'is-mac' : info.platform === 'win32' ? 'is-win' : 'is-other');
      state = { ...state, ...(savedState || {}) };
      if (liveProfile) state.profile = liveProfile;
      if (engineInfo) engine = { ...engine, ...engineInfo };
      if (savedCosmetics?.items) cosmetics = savedCosmetics;
      if (state.outfitEra === undefined || state.outfitEra === null) state.outfitEra = clampEra(state.era);
      selectedEra = clampEra(state.era);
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
