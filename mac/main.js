const { app, BrowserWindow, clipboard, desktopCapturer, dialog, globalShortcut,
  ipcMain, Menu, nativeImage, screen, systemPreferences, Tray } = require('electron');
const fs = require('node:fs/promises');
const path = require('node:path');
const { randomUUID } = require('node:crypto');

app.setName('TOMOpaste');
const defaults = { keys: ['F6', 'F7', 'Command+Shift+F6', 'Command+Shift+C', 'Command+Shift+V'],
  history: true, limit: 50 };
const shortcuts = ['region', 'window', 'full', 'color', 'paste'];
const historyPattern = /^\d{4}-\d\d-\d\dT[\d-]+Z-[a-f0-9-]+\.png$/;
const views = new Map();
const pins = new Set();
let settings = { ...defaults };
let registered = [];
let captureActive = false;
let home;
let tray;
let quitting = false;
let settingsPath;
let historyPath;
let icon;
let finishSmokeTest;

function createView(type, data = {}, options = {}, existing) {
  const win = existing || new BrowserWindow({
    title: 'TOMOpaste', backgroundColor: '#101113', show: false, width: 960, height: 600,
    icon, ...options,
    webPreferences: { preload: path.join(__dirname, 'preload.js'), contextIsolation: true,
      sandbox: true, nodeIntegration: false, zoomFactor: 1 }
  });
  if (!existing) {
    win.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));
    win.webContents.on('will-navigate', event => event.preventDefault());
    win.on('closed', () => { views.delete(win); pins.delete(win); });
    if (type !== 'test') win.once('ready-to-show', () => { if (!win.isDestroyed()) win.show(); });
  }
  views.set(win, { type, ...data });
  win.loadFile(path.join(__dirname, 'index.html')).catch(report);
  return win;
}

function report(error) {
  dialog.showErrorBox('TOMOpaste', error instanceof Error ? error.message : String(error));
}

function showHome(type = 'home') {
  if (home && !home.isDestroyed()) {
    createView(type, {}, {}, home);
    home.show();
    home.focus();
    return;
  }
  home = createView(type, {}, { minWidth: 600, minHeight: 465 });
  home.on('close', event => {
    if (!quitting) { event.preventDefault(); home.hide(); }
  });
}

function bind(keys) {
  globalShortcut.unregisterAll();
  return keys.map((key, index) => {
    try { return globalShortcut.register(key, () => run(shortcuts[index]).catch(report)); }
    catch { return false; }
  });
}

function validSettings(value) {
  return value && typeof value.history === 'boolean' &&
    Number.isInteger(value.limit) && value.limit >= 1 && value.limit <= 500 &&
    Array.isArray(value.keys) && value.keys.length === 5 &&
    value.keys.every(key => typeof key === 'string' && key.length <= 56 &&
      (/^F(?:[1-9]|1\d|2[0-4])$/i.test(key) ||
       /^(?:(?:Command|Control|Ctrl|Cmd|Alt|Option|Shift)\+)+(?:[A-Z0-9]|F(?:[1-9]|1\d|2[0-4]))$/i.test(key)));
}

async function historyFiles() {
  return (await fs.readdir(historyPath)).filter(name => historyPattern.test(name)).sort().reverse();
}

async function trimHistory() {
  for (const file of (await historyFiles()).slice(settings.limit)) {
    await fs.rm(path.join(historyPath, file), { force: true });
  }
}

function historyFile(name) {
  if (typeof name !== 'string' || !historyPattern.test(name)) throw new Error('无效的历史记录。');
  return path.join(historyPath, name);
}

async function store(image) {
  if (!settings.history) return null;
  const name = new Date().toISOString().replaceAll(':', '-').replace('.', '-') + '-' + randomUUID() + '.png';
  await fs.writeFile(historyFile(name), image.toPNG());
  await trimHistory();
  return name;
}

function decode(data) {
  if (typeof data !== 'string' || !data.startsWith('data:image/png;base64,') || data.length > 200_000_000)
    throw new Error('图像数据无效或过大。');
  const image = nativeImage.createFromDataURL(data);
  if (image.isEmpty()) throw new Error('未取得有效图像。');
  return image;
}

async function openEditor(image, name = null) {
  const historyName = name || await store(image);
  createView('edit', { image: image.toDataURL(), historyName }, { width: 1060, height: 730 });
}

const pinChromeHeight = 92;
const pinMinWidth = 440;
const pinMinHeight = 180;

function pinImage(image) {
  const { width, height } = image.getSize();
  const { workAreaSize } = screen.getDisplayNearestPoint(screen.getCursorScreenPoint());
  const scale = Math.min(1, (workAreaSize.width - 40) / width,
    (workAreaSize.height - pinChromeHeight) / height);
  const win = createView('pin', { image: image.toDataURL() }, {
    width: Math.max(pinMinWidth, Math.round(width * scale)),
    height: Math.max(pinMinHeight, Math.round(height * scale) + pinChromeHeight),
    minWidth: pinMinWidth, minHeight: pinMinHeight, alwaysOnTop: true, skipTaskbar: true
  });
  pins.add(win);
  win.setVisibleOnAllWorkspaces(true, { visibleOnFullScreen: true });
}

async function withCapture(action) {
  if (captureActive) return;
  if (process.platform === 'darwin' && ['denied', 'restricted'].includes(systemPreferences.getMediaAccessStatus('screen')))
    throw new Error('请在系统设置 → 隐私与安全性 → 屏幕与系统音频录制中授权 TOMOpaste，然后重新打开应用。');
  captureActive = true;
  const hidden = [home, ...pins].filter(win => win && !win.isDestroyed() && win.isVisible());
  for (const win of hidden) win.hide();
  let selection;
  try {
    await new Promise(resolve => setTimeout(resolve, 220));
    const displays = screen.getAllDisplays();
    const pointer = screen.getDisplayNearestPoint(screen.getCursorScreenPoint());
    const windowMode = action === 'window';
    const sources = await desktopCapturer.getSources({
      types: [windowMode ? 'window' : 'screen'],
      thumbnailSize: windowMode ? { width: 410, height: 260 } :
        { width: Math.max(...displays.map(d => Math.ceil(d.bounds.width * d.scaleFactor))),
          height: Math.max(...displays.map(d => Math.ceil(d.bounds.height * d.scaleFactor))) }
    });
    if (windowMode) {
      const available = sources.filter(s => !s.thumbnail.isEmpty() && !s.name.startsWith('TOMOpaste'));
      if (!available.length) throw new Error('没有可截图的窗口。请确认屏幕录制权限。');
      selection = createView('window', { items: available.map(s => ({
        id: s.id, title: s.name, image: s.thumbnail.toDataURL()
      })) }, { width: 840, height: 575 });
    } else {
      const frames = displays.flatMap(display => {
        const source = sources.find(s => s.display_id === String(display.id)) ||
          (displays.length === 1 ? sources[0] : null);
        return source && !source.thumbnail.isEmpty() ? [
          { id: display.id, bounds: display.bounds, image: source.thumbnail.toDataURL() }] : [];
      });
      const frame = frames.find(f => f.id === pointer.id);
      if (!frame || (action === 'full' && frames.length !== displays.length))
        throw new Error('无法读取显示器画面。请确认屏幕录制权限。');
      selection = createView(action, { frame, frames: action === 'full' ? frames : [] },
        action === 'full' ? { x: pointer.bounds.x + 40, y: pointer.bounds.y + 40, width: 360, height: 140 }
          : { ...pointer.bounds, frame: false, skipTaskbar: true, alwaysOnTop: true, resizable: false,
              enableLargerThanScreen: true, hasShadow: false });
      if (action !== 'full') {
        selection.setAlwaysOnTop(true, 'screen-saver');
        selection.setVisibleOnAllWorkspaces(true, { visibleOnFullScreen: true });
        selection.setBounds(pointer.bounds);
      }
    }
    await new Promise(resolve => selection.once('closed', resolve));
  } finally {
    captureActive = false;
    for (const win of hidden) if (!win.isDestroyed()) win.showInactive();
  }
}

async function run(action) {
  if (['region', 'window', 'full', 'color'].includes(action)) return withCapture(action);
  if (action === 'paste') {
    const image = clipboard.readImage();
    if (image.isEmpty()) throw new Error('剪贴板中没有图片。');
    pinImage(image);
  } else if (action === 'togglePins') {
    const show = ![...pins].some(win => win.isVisible());
    for (const win of pins) show ? win.showInactive() : win.hide();
  } else if (['home', 'history', 'settings'].includes(action)) showHome(action);
}

function sender(event) {
  const win = BrowserWindow.fromWebContents(event.sender);
  const view = views.get(win);
  if (!view || event.senderFrame !== event.sender.mainFrame) throw new Error('未知应用窗口。');
  return [win, view];
}

ipcMain.handle('view', async event => {
  const [, view] = sender(event);
  return { ...view, settings, registered, history: view.type === 'history' ? await historyFiles() : [] };
});

const allowed = {
  home: [...shortcuts, 'history', 'settings', 'togglePins'],
  settings: ['home', 'settingsSave'],
  history: ['home', 'historyImage', 'historyDelete', 'historyEdit', 'historyPin'],
  edit: ['copy', 'save', 'pin', 'close'],
  pin: ['copy', 'save', 'close', 'zoom'],
  window: ['windowSelected', 'close'],
  region: ['captureDone', 'close'],
  full: ['captureDone', 'close'],
  color: ['copyColor', 'showColor', 'close'],
  swatch: ['copyColor', 'close'],
  test: ['smokeTest']
};

ipcMain.handle('tomo', async (event, action, value) => {
  const [win, view] = sender(event);
  if (!allowed[view.type]?.includes(action)) throw new Error('此窗口不支持此操作。');
  switch (action) {
    case 'smokeTest':
      finishSmokeTest(value === true);
      return;
    case 'region': case 'window': case 'full': case 'color':
      withCapture(action).catch(report);
      return;
    case 'settingsSave': {
      if (!validSettings(value)) throw new Error('请输入 F6 或 Command+Shift+F6 这类快捷键。');
      const attempts = bind(value.keys);
      if (!attempts.every(Boolean)) {
        registered = bind(settings.keys);
        throw new Error('有快捷键不可用或重复，已恢复原设置。');
      }
      try {
        await fs.writeFile(settingsPath + '.new', JSON.stringify(value));
        await fs.rename(settingsPath + '.new', settingsPath);
      } catch (error) {
        registered = bind(settings.keys);
        throw error;
      }
      settings = value;
      registered = attempts;
      if (value.history) await trimHistory();
      return;
    }
    case 'historyImage': case 'historyEdit': case 'historyPin': {
      const image = nativeImage.createFromBuffer(await fs.readFile(historyFile(value)));
      if (action === 'historyImage') return image.toDataURL();
      if (action === 'historyPin') return pinImage(image);
      return openEditor(image, value);
    }
    case 'historyDelete': {
      const answer = await dialog.showMessageBox(win, {
        type: 'question', message: '永久删除这张本地历史截图？',
        buttons: ['取消', '删除'], cancelId: 0, defaultId: 0
      });
      if (answer.response === 1) await fs.rm(historyFile(value), { force: true });
      return historyFiles();
    }
    case 'windowSelected': {
      if (!view.items.some(item => item.id === value)) throw new Error('窗口无效。');
      win.hide();
      try {
        const sources = await desktopCapturer.getSources({ types: ['window'], thumbnailSize: { width: 6144, height: 6144 } });
        const source = sources.find(item => item.id === value);
        if (!source || source.thumbnail.isEmpty()) throw new Error('窗口已关闭或无法读取。');
        await openEditor(source.thumbnail);
        win.close();
      } catch (error) { win.show(); throw error; }
      return;
    }
    case 'captureDone':
      await openEditor(decode(value));
      win.close();
      return;
    case 'copyColor':
      if (typeof value !== 'string' || !/^(#[A-F0-9]{6}|RGB\(\d{1,3}, \d{1,3}, \d{1,3}\))$/.test(value))
        throw new Error('颜色格式无效。');
      clipboard.writeText(value);
      return;
    case 'showColor':
      if (!/^#[A-F0-9]{6}$/.test(value)) throw new Error('颜色格式无效。');
      clipboard.writeText(value);
      createView('swatch', { hex: value }, { width: 520, height: 300 });
      win.close();
      return;
    case 'copy': case 'save': case 'pin': {
      const image = decode(value);
      if (action === 'save') {
        const result = await dialog.showSaveDialog(win, { defaultPath: 'TOMOpaste.png',
          filters: [{ name: 'PNG', extensions: ['png'] }] });
        if (result.canceled) return;
        await fs.writeFile(result.filePath, image.toPNG());
      } else if (action === 'copy') clipboard.writeImage(image);
      else pinImage(image);
      if (view.historyName && settings.history && (await historyFiles()).includes(view.historyName))
        await fs.writeFile(historyFile(view.historyName), image.toPNG());
      return;
    }
    case 'zoom': {
      if (![1.25, 0.8, 'original', 'originalRotated'].includes(value)) return;
      const { width, height } = screen.getDisplayMatching(win.getBounds()).workAreaSize;
      const [w, h] = win.getSize();
      if (typeof value === 'string') {
        const original = nativeImage.createFromDataURL(view.image).getSize();
        const rotated = value === 'originalRotated';
        const imageWidth = rotated ? original.height : original.width;
        const imageHeight = rotated ? original.width : original.height;
        const fit = Math.min(1, width / imageWidth, (height - pinChromeHeight) / imageHeight);
        win.setSize(Math.max(pinMinWidth, Math.round(imageWidth * fit)),
          Math.max(pinMinHeight, Math.round(imageHeight * fit) + pinChromeHeight));
      } else {
        win.setSize(Math.max(pinMinWidth, Math.min(width, Math.round(w * value))),
          Math.max(pinMinHeight, Math.min(height, Math.round(h * value))));
      }
      return;
    }
    case 'close': win.close(); return;
    default: return run(action);
  }
});

app.on('window-all-closed', () => {});
app.on('activate', () => {
  if (app.isReady() && !captureActive && !BrowserWindow.getAllWindows().some(win => win.isVisible())) showHome();
});
app.on('before-quit', () => { quitting = true; });
app.on('will-quit', () => globalShortcut.unregisterAll());
if (!app.requestSingleInstanceLock()) app.quit();
else {
  app.on('second-instance', () => { if (app.isReady()) showHome(); });
  app.whenReady().then(async () => {
    const dir = process.argv.includes('--self-test') ? process.argv[process.argv.indexOf('--self-test') + 1]
      : path.join(app.getPath('appData'), 'TOMOpaste');
    settingsPath = path.join(dir, 'settings.json');
    historyPath = path.join(dir, 'History');
    await fs.mkdir(historyPath, { recursive: true });
    try {
      const saved = JSON.parse(await fs.readFile(settingsPath, 'utf8'));
      if (validSettings(saved)) settings = saved;
    } catch {}
    icon = nativeImage.createFromPath(path.join(__dirname, 'assets', 'tomo.png'));
    if (process.argv.includes('--self-test')) {
      const name = await store(icon);
      if (!(await historyFiles()).includes(name) || decode(icon.toDataURL()).isEmpty())
        throw new Error('PNG / history self-test failed');
      const passed = await new Promise(resolve => {
        const timeout = setTimeout(() => resolve(false), 20000);
        finishSmokeTest = value => { clearTimeout(timeout); resolve(value); };
        createView('test');
      });
      if (!passed) throw new Error('Renderer annotation self-test failed');
      await fs.writeFile(path.join(dir, 'result.json'), JSON.stringify({
        arch: process.arch, pngAndHistory: true, annotations: true
      }));
      app.quit();
      return;
    }
    app.dock?.setIcon(icon);
    registered = bind(settings.keys);
    tray = new Tray(icon.resize({ width: 18, height: 18 }));
    tray.setToolTip('TOMOpaste');
    tray.setContextMenu(Menu.buildFromTemplate([
      { label: '打开 TOMOpaste', click: () => showHome() },
      ...['区域截图', '窗口截图', '全屏截图', '屏幕取色', '贴出剪贴板'].map((label, index) =>
        ({ label, click: () => run(shortcuts[index]).catch(report) })),
      { type: 'separator' }, { role: 'quit', label: '退出' }
    ]));
    showHome();
  }).catch(error => { report(error); app.exit(1); });
}
