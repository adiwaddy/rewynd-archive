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
  minimize: () => ipcRenderer.invoke('window:minimize'),
  toggleMaximize: () => ipcRenderer.invoke('window:toggle-maximize'),
  close: () => ipcRenderer.invoke('window:close'),
  onProfile: (callback) => subscribe('profile:updated', callback),
  onGameClosed: (callback) => subscribe('game:closed', callback),
  onStateChanged: (callback) => subscribe('state:changed', callback),
});
