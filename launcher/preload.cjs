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
  closeGame: () => ipcRenderer.invoke('game:close'),
  openExternal: (url) => ipcRenderer.invoke('game:open-external', url),
  engineStatus: () => ipcRenderer.invoke('engine:status'),
  installEngine: () => ipcRenderer.invoke('engine:install'),
  launchEngine: () => ipcRenderer.invoke('engine:launch'),
  revealEngine: () => ipcRenderer.invoke('engine:reveal'),
  getGraphicsPresets: () => ipcRenderer.invoke('engine:graphics:get'),
  setGraphicsPreset: (preset) => ipcRenderer.invoke('engine:graphics:set', preset),
  getCosmetics: () => ipcRenderer.invoke('cosmetics:get'),
  refreshCosmetics: () => ipcRenderer.invoke('cosmetics:refresh'),
  onCosmeticsUpdated: (callback) => subscribe('cosmetics:updated', callback),
  onEngineStatus: (callback) => subscribe('engine:status', callback),
  onEngineLog: (callback) => subscribe('engine:log', callback),
  onEngineDone: (callback) => subscribe('engine:done', callback),
  minimize: () => ipcRenderer.invoke('window:minimize'),
  toggleMaximize: () => ipcRenderer.invoke('window:toggle-maximize'),
  close: () => ipcRenderer.invoke('window:close'),
  onProfile: (callback) => subscribe('profile:updated', callback),
  onGameClosed: (callback) => subscribe('game:closed', callback),
  onStateChanged: (callback) => subscribe('state:changed', callback),
});
