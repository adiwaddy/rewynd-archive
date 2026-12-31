const { contextBridge, ipcRenderer } = require('electron');

function subscribe(channel, callback) {
  const listener = (_event, payload) => callback(payload);
  ipcRenderer.on(channel, listener);
  return () => ipcRenderer.removeListener(channel, listener);
}

contextBridge.exposeInMainWorld('rewynd', {
  info: () => ipcRenderer.invoke('app:info'),
  getState: () => ipcRenderer.invoke('state:get'),
  setState: (patch) => ipcRenderer.invoke('state:set', patch),
  play: (eraId) => ipcRenderer.invoke('game:play', eraId),
  getProfile: () => ipcRenderer.invoke('game:profile'),
  isGameOpen: () => ipcRenderer.invoke('game:is-open'),
  openExternal: (url) => ipcRenderer.invoke('game:open-external', url),
  engineStatus: () => ipcRenderer.invoke('engine:status'),
  installEngine: () => ipcRenderer.invoke('engine:install'),
  verifyEngine: () => ipcRenderer.invoke('engine:verify'),
  cancelEngineWork: () => ipcRenderer.invoke('engine:cancel'),
  launchEngine: () => ipcRenderer.invoke('engine:launch'),
  selectSeason: (eraId) => ipcRenderer.invoke('engine:season:select', eraId),
  getHostEvents: (eraId) => ipcRenderer.invoke('engine:events:get', eraId),
  setHostEvent: (eraId, change) => ipcRenderer.invoke('engine:events:set', eraId, change),
  revealEngine: () => ipcRenderer.invoke('engine:reveal'),
  getGraphicsPresets: () => ipcRenderer.invoke('engine:graphics:get'),
  setGraphicsPreset: (preset) => ipcRenderer.invoke('engine:graphics:set', preset),
  getLibraryStatus: (eraId) => ipcRenderer.invoke('library:status', eraId),
  planLibrary: (eraId) => ipcRenderer.invoke('library:plan', eraId),
  installLibrary: (eraId) => ipcRenderer.invoke('library:install', eraId),
  cancelLibrary: () => ipcRenderer.invoke('library:cancel'),
  cleanupLibrary: () => ipcRenderer.invoke('library:cleanup'),
  clearLibraryCache: () => ipcRenderer.invoke('library:clear-cache'),
  revealLibrary: () => ipcRenderer.invoke('library:reveal'),
  onLibraryStatus: (callback) => subscribe('library:status', callback),
  onLibraryProgress: (callback) => subscribe('library:progress', callback),
  onLibraryDone: (callback) => subscribe('library:done', callback),
  getCosmetics: () => ipcRenderer.invoke('cosmetics:get'),
  refreshCosmetics: () => ipcRenderer.invoke('cosmetics:refresh'),
  getNativeOutfitStatus: (request) => ipcRenderer.invoke('locker:native-status', request),
  equipNativeOutfit: (request) => ipcRenderer.invoke('locker:native-equip', request),
  onCosmeticsUpdated: (callback) => subscribe('cosmetics:updated', callback),
  onEngineStatus: (callback) => subscribe('engine:status', callback),
  onEngineLog: (callback) => subscribe('engine:log', callback),
  onEngineProgress: (callback) => subscribe('engine:progress', callback),
  onEngineDone: (callback) => subscribe('engine:done', callback),
  minimize: () => ipcRenderer.invoke('window:minimize'),
  toggleMaximize: () => ipcRenderer.invoke('window:toggle-maximize'),
  close: () => ipcRenderer.invoke('window:close'),
  onProfile: (callback) => subscribe('profile:updated', callback),
  onStateChanged: (callback) => subscribe('state:changed', callback),
});
