const { contextBridge, ipcRenderer } = require('electron');
contextBridge.exposeInMainWorld('tomo', {
  call: (action, value) => ipcRenderer.invoke('tomo', action, value),
  ready: () => ipcRenderer.invoke('view')
});
