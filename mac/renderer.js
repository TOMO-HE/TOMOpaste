'use strict';
const root = document.querySelector('#app');
const output = document.querySelector('#message');
const commands = ['region', 'window', 'full', 'color', 'paste'];
const labels = ['区域截图', '窗口截图', '全屏截图', '屏幕取色', '贴出剪贴板'];
let messageTimer;

function el(tag, text, css) {
  const node = document.createElement(tag);
  if (text) node.textContent = text;
  if (css) node.className = css;
  return node;
}

function notify(message) {
  output.hidden = false;
  output.textContent = message;
  clearTimeout(messageTimer);
  messageTimer = setTimeout(() => { output.hidden = true; }, 4200);
}

function btn(title, action, css) {
  const node = el('button', title, css);
  node.type = 'button';
  node.onclick = async () => {
    if (node.disabled) return;
    try { await action(); }
    catch (error) { notify(error.message.replace(/^.*?Error: /, '')); }
  };
  return node;
}

function send(action, value) { return window.tomo.call(action, value); }
function button(title, action, value, css) { return btn(title, () => send(action, value), css); }

function image(url) {
  const img = new Image();
  img.alt = '';
  img.src = url;
  return img;
}

async function loaded(url) {
  const img = image(url);
  await img.decode();
  return img;
}

function shell(title) {
  const layout = el('div', null, 'layout');
  const sidebar = el('aside');
  sidebar.append(image('assets/tomo.png'), el('strong', 'TOMOpaste'),
    el('small', 'TOMOpaste 2.0'));
  const main = el('section');
  main.append(el('h1', title));
  layout.append(sidebar, main);
  root.append(layout);
  return [main, sidebar];
}

function dashboard(view) {
  const [main, nav] = shell('截图工作台');
  nav.children[2].before(button('截图历史', 'history'), button('快捷键 / 设置', 'settings'),
    button('切换贴图显示', 'togglePins'));
  const actions = el('div', null, 'actions');
  labels.forEach((label, index) => actions.append(button(label, commands[index], null, index === 0 ? 'primary' : '')));
  const card = el('div', null, 'card');
  card.append(el('h2', '全局快捷键'));
  labels.forEach((label, index) => {
    const row = el('div', null, 'key-row');
    row.append(el('span', label), el('kbd', view.settings.keys[index] +
      (view.registered[index] ? '' : ' · 注册失败'), view.registered[index] ? '' : 'failed'));
    card.append(row);
  });
  main.append(actions, card, el('p', '关闭窗口后驻留菜单栏。区域截图和取色使用鼠标所在的显示器。', 'muted'));
}

function preferences({ settings }) {
  const [main, nav] = shell('快捷键 / 设置');
  nav.children[2].before(button('返回工作台', 'home'));
  const inputs = labels.map((label, index) => {
    const row = el('label', label, 'key-row');
    const input = el('input');
    input.value = settings.keys[index];
    row.append(input);
    main.append(row);
    return input;
  });
  const history = el('input');
  history.type = 'checkbox';
  history.checked = settings.history;
  const limit = el('input');
  Object.assign(limit, { type: 'number', min: '1', max: '500', value: settings.limit });
  const enabledRow = el('label', '保存本地截图历史', 'key-row');
  const limitRow = el('label', '最多保留的截图数', 'key-row');
  enabledRow.append(history); limitRow.append(limit);
  main.append(enabledRow, limitRow, btn('保存', async () => {
    await send('settingsSave', { keys: inputs.map(input => input.value.trim()),
      history: history.checked, limit: Number(limit.value) });
    await send('home');
  }, 'primary'), el('p', '格式示例：F6、Command+Shift+F6。关闭历史后，已有记录仍保留。', 'muted'));
}

function history(view) {
  const [main, nav] = shell('截图历史');
  nav.children[2].before(button('返回工作台', 'home'));
  const grid = el('div', null, 'history-grid');
  const list = el('div', null, 'history-list');
  const right = el('div');
  const preview = el('img', null, 'preview');
  preview.alt = '选中截图预览';
  const actions = el('div', null, 'actions');
  let current;
  let revision = 0;
  function fill(files) {
    current = null;
    revision++;
    preview.removeAttribute('src');
    list.replaceChildren();
    for (const file of files) {
      const date = file.slice(0, 19).replace('T', ' ');
      list.append(btn(date, async () => {
        current = file;
        const request = ++revision;
        const data = await send('historyImage', file);
        if (revision === request) preview.src = data;
      }));
    }
    if (!files.length) list.append(el('p', '暂无截图。', 'muted'));
  }
  actions.append(btn('打开标注', () => current && send('historyEdit', current)),
    btn('贴到屏幕', () => current && send('historyPin', current)),
    btn('删除此项', async () => { if (current) fill(await send('historyDelete', current)); }));
  right.append(preview, actions); grid.append(list, right); main.append(grid);
  fill(view.history);
}

function canvas(w, h) {
  const node = el('canvas');
  node.width = w; node.height = h;
  return node;
}

function point(node, event) {
  const box = node.getBoundingClientRect();
  return { x: Math.min(node.width - 1, Math.max(0, (event.clientX - box.left) * node.width / box.width)),
    y: Math.min(node.height - 1, Math.max(0, (event.clientY - box.top) * node.height / box.height)) };
}

function bounds(a, b) {
  return { x: Math.floor(Math.min(a.x,b.x)), y: Math.floor(Math.min(a.y,b.y)),
    w: Math.round(Math.abs(a.x-b.x)), h: Math.round(Math.abs(a.y-b.y)) };
}

function cancelOnEscape() {
  addEventListener('keydown', event => { if (event.key === 'Escape') send('close').catch(() => {}); });
}

async function selectRegion(view) {
  const picture = await loaded(view.frame.image);
  const node = canvas(picture.naturalWidth, picture.naturalHeight);
  const context = node.getContext('2d', { willReadFrequently: view.type === 'color' });
  const overlay = el('div', null, 'overlay');
  const hud = el('div', view.type === 'color' ? '单击取色 · Esc 取消' : '拖动选择区域 · Esc 取消', 'hud');
  const text = el('div');
  const loupe = canvas(9,9);
  overlay.append(node, hud); root.append(overlay);
  if (view.type === 'color') hud.append(text, loupe);
  let start;
  function draw(rect) {
    context.drawImage(picture, 0, 0);
    if (view.type === 'color') return;
    context.fillStyle = '#0009'; context.fillRect(0,0,node.width,node.height);
    if (!rect || !rect.w || !rect.h) return;
    const { x,y,w,h } = rect;
    context.drawImage(picture,x,y,w,h,x,y,w,h);
    context.strokeStyle = '#ff4850'; context.lineWidth = 3; context.strokeRect(x,y,w,h);
    hud.textContent = `${w} × ${h} · Esc 取消`;
  }
  draw();
  function hexAt(p) {
    return '#' + [...context.getImageData(p.x,p.y,1,1).data].slice(0,3)
      .map(n => n.toString(16).padStart(2,'0')).join('').toUpperCase();
  }
  node.onpointerdown = event => {
    if (event.button !== 0) return;
    start = point(node, event);
    node.setPointerCapture(event.pointerId);
  };
  node.onpointermove = event => {
    const p = point(node, event);
    if (view.type === 'color') {
      const hex = hexAt(p);
      text.textContent = `${hex}   ${rgb(hex)}`;
      loupe.getContext('2d').putImageData(context.getImageData(Math.floor(p.x)-4, Math.floor(p.y)-4,9,9),0,0);
    } else if (start) draw(bounds(start,p));
  };
  node.onpointerup = async event => {
    if (!start) return;
    const p = point(node,event), rect = bounds(start,p);
    start = null;
    try {
      if (view.type === 'color') { await send('showColor', hexAt(p)); return; }
      if (rect.w < 2 || rect.h < 2) { draw(); return; }
      const crop = canvas(rect.w,rect.h);
      crop.getContext('2d').drawImage(picture,rect.x,rect.y,rect.w,rect.h,0,0,rect.w,rect.h);
      await send('captureDone',crop.toDataURL());
    } catch (error) { notify(error.message); }
  };
  node.onpointercancel = () => { start = null; draw(); };
  overlay.oncontextmenu = event => { event.preventDefault(); send('close').catch(() => {}); };
  cancelOnEscape();
}

async function fullCapture({ frames }) {
  const pics = await Promise.all(frames.map(async frame => ({ ...frame, pic: await loaded(frame.image) })));
  const x = Math.min(...pics.map(f => f.bounds.x));
  const y = Math.min(...pics.map(f => f.bounds.y));
  const right = Math.max(...pics.map(f => f.bounds.x + f.bounds.width));
  const bottom = Math.max(...pics.map(f => f.bounds.y + f.bounds.height));
  const scale = Math.min(16384 / (right-x), 16384 / (bottom-y), Math.sqrt(67_000_000 / ((right-x)*(bottom-y))),
    Math.max(...pics.map(f => f.pic.naturalWidth/f.bounds.width)));
  const node = canvas(Math.round((right-x)*scale),Math.round((bottom-y)*scale));
  const ctx = node.getContext('2d');
  ctx.fillStyle = '#000'; ctx.fillRect(0,0,node.width,node.height);
  for (const { bounds: b, pic } of pics)
    ctx.drawImage(pic,Math.round((b.x-x)*scale),Math.round((b.y-y)*scale),Math.round(b.width*scale),Math.round(b.height*scale));
  await send('captureDone',node.toDataURL());
}

function chooseWindow({ items }) {
  const section = el('section');
  const grid = el('div', null, 'picker');
  section.append(el('h1', '选择窗口'), grid);
  for (const item of items) {
    const choice = button(item.title || '未命名窗口', 'windowSelected', item.id);
    choice.prepend(image(item.image)); grid.append(choice);
  }
  root.append(section);
  cancelOnEscape();
}

function rgb(hex) {
  const parts = hex.slice(1).match(/../g).map(n => parseInt(n, 16));
  return `RGB(${parts.join(', ')})`;
}

function swatch({ hex }) {
  const main = el('section');
  const color = el('span', null, 'swatch');
  color.style.backgroundColor = hex;
  const actions = el('div', null, 'actions');
  actions.append(button('复制 HEX', 'copyColor', hex), button('复制 RGB', 'copyColor', rgb(hex)));
  main.append(el('h1', '屏幕取色'), color, el('code', `${hex}  ${rgb(hex)}`),
    el('p', 'HEX 已复制到剪贴板。', 'muted'), actions);
  root.append(main);
  cancelOnEscape();
}

function paint(ctx, mark) {
  const { a, b, tool, color, width } = mark;
  const { x,y,w,h } = bounds(a,b);
  ctx.save(); ctx.strokeStyle = color; ctx.fillStyle = color;
  ctx.lineWidth = width; ctx.lineCap = 'round'; ctx.lineJoin = 'round';
  ctx.beginPath();
  if (tool === '矩形') ctx.strokeRect(x,y,w,h);
  else if (tool === '椭圆') {
    if (w && h) { ctx.ellipse(x+w/2,y+h/2,w/2,h/2,0,0,Math.PI*2); ctx.stroke(); }
  } else if (tool === '高亮') {
    ctx.globalAlpha = .33; ctx.fillRect(x,y,w,h);
  } else if (tool === '文字') {
    const size = Math.max(13,width*5);
    ctx.font = `600 ${size}px sans-serif`; ctx.textBaseline = 'top';
    mark.text.split('\n').forEach((line,i) => ctx.fillText(line,a.x,a.y+i*size*1.2));
  } else if (tool === '马赛克' && w && h) {
    const sample = canvas(Math.ceil(w/12),Math.ceil(h/12));
    sample.getContext('2d').drawImage(ctx.canvas,x,y,w,h,0,0,sample.width,sample.height);
    ctx.imageSmoothingEnabled = false;
    ctx.drawImage(sample,x,y,w,h);
  } else if (tool === '画笔') {
    ctx.moveTo(a.x,a.y); for (const p of mark.points) ctx.lineTo(p.x,p.y);
    ctx.stroke();
  } else if (tool === '箭头' && (a.x !== b.x || a.y !== b.y)) {
    ctx.moveTo(a.x,a.y); ctx.lineTo(b.x,b.y); ctx.stroke();
    const heading = Math.atan2(b.y-a.y,b.x-a.x), size = Math.max(9,width*4);
    ctx.beginPath(); ctx.moveTo(b.x,b.y);
    for (const offset of [-.48,.48]) ctx.lineTo(b.x-size*Math.cos(heading+offset),b.y-size*Math.sin(heading+offset));
    ctx.closePath(); ctx.fill();
  }
  ctx.restore();
}

async function smokeTest() {
  const node = canvas(100,90), context = node.getContext('2d', { willReadFrequently: true });
  const a = { x:12,y:12 }, b = { x:75,y:70 };
  const tools = ['画笔','箭头','矩形','椭圆','文字','马赛克','高亮'];
  for (const tool of tools) {
    context.clearRect(0,0,100,90);
    if (tool === '马赛克') {
      const gradient = context.createLinearGradient(0,0,100,0);
      gradient.addColorStop(0,'white'); gradient.addColorStop(1,'black');
      context.fillStyle = gradient; context.fillRect(0,0,100,90);
    }
    const before = context.getImageData(0,0,100,90).data;
    paint(context,{ a,b,tool,color:'#ff4850',width:3,text:'TOMO',points:[a,b] });
    const after = context.getImageData(0,0,100,90).data;
    if (!after.some((component,i) => component !== before[i])) { await send('smokeTest',false); return; }
  }
  await send('smokeTest',true);
}

async function editor(view) {
  const picture = await loaded(view.image);
  const frame = el('div',null,'work'), bar = el('div',null,'toolbar'), space = el('div',null,'canvas-space');
  const node = canvas(picture.naturalWidth,picture.naturalHeight), ctx = node.getContext('2d');
  const tools = ['画笔','箭头','矩形','椭圆','文字','马赛克','高亮'];
  const marks = [], redo = [];
  let active, selected = '箭头';
  const buttons = tools.map(name => btn(name, () => {
    selected = name; buttons.forEach((b,i) => b.setAttribute('aria-pressed',String(tools[i]===name)));
  }));
  buttons[1].setAttribute('aria-pressed','true');
  const color = el('input'); Object.assign(color,{ type:'color',value:'#ff4850',title:'标注颜色' });
  const width = el('input'); Object.assign(width,{ type:'number',min:'1',max:'20',value:'3',title:'笔画粗细' });
  function redraw() {
    ctx.clearRect(0,0,node.width,node.height); ctx.drawImage(picture,0,0);
    for(const mark of marks) paint(ctx,mark);
    if(active) paint(ctx,active);
  }
  function commit(mark) { marks.push(mark); redo.length = 0; active = null; redraw(); }
  function undo() { if (marks.length) redo.push(marks.pop()); redraw(); }
  function redoMark() { if (redo.length) marks.push(redo.pop()); redraw(); }
  async function exportImage(action) {
    await send(action,node.toDataURL());
    if (action === 'copy') notify('已复制图片。');
  }
  bar.append(...buttons,color,width,btn('撤销',undo),btn('重做',redoMark),
    btn('复制',()=>exportImage('copy')),btn('另存 PNG',()=>exportImage('save')),btn('贴到屏幕',()=>exportImage('pin'),'primary'));
  space.append(node); frame.append(bar,space,el('div','⌘Z 撤销 · ⇧⌘Z 重做 · ⌘C 复制 · ⌘S 保存','tip')); root.append(frame);
  node.onpointerdown = event => {
    if(event.button !== 0) return;
    const a = point(node,event);
    const mark = { a,b:a,tool:selected,color:color.value,width:Math.min(20,Math.max(1,Number(width.value)||3)),points:[a] };
    if (selected === '文字') {
      const dialog = el('dialog'), text = el('textarea'); text.placeholder = '输入文字';
      const actions = el('div',null,'actions');
      actions.append(btn('取消',()=>dialog.close()),btn('添加',()=>{ if (text.value.trim()) commit({ ...mark,text:text.value }); dialog.close(); },'primary'));
      dialog.append(text,actions); dialog.onclose = () => dialog.remove(); document.body.append(dialog); dialog.showModal(); text.focus();
      return;
    }
    active = mark; node.setPointerCapture(event.pointerId);
  };
  node.onpointermove = event => {
    if (!active) return;
    active.b = point(node,event);
    if(active.tool === '画笔') active.points.push(active.b);
    redraw();
  };
  node.onpointerup = event => {
    if (!active) return;
    active.b = point(node,event); active.points.push(active.b); commit(active);
  };
  node.onpointercancel = () => { active = null; redraw(); };
  addEventListener('keydown', event => {
    if (!(event.metaKey || event.ctrlKey) || /INPUT|TEXTAREA/.test(event.target.tagName)) return;
    const key = event.key.toLowerCase();
    if(key === 'z') { event.preventDefault(); event.shiftKey ? redoMark() : undo(); }
    if(key === 'y') { event.preventDefault(); redoMark(); }
    if(['c','s'].includes(key)) { event.preventDefault(); exportImage(key==='c'?'copy':'save').catch(e=>notify(e.message)); }
  });
  redraw();
}

async function pinned(view) {
  const photo = await loaded(view.image);
  const frame = el('div',null,'work'), bar = el('div',null,'toolbar'), area = el('div',null,'pinned');
  const pic = image(view.image);
  let angle = 0;
  function render() {
    const swap = angle % 2;
    const buffer = canvas(swap ? photo.height : photo.width,swap ? photo.width : photo.height);
    const ctx = buffer.getContext('2d');
    ctx.translate(buffer.width/2,buffer.height/2); ctx.rotate(angle*Math.PI/2);
    ctx.drawImage(photo,-photo.width/2,-photo.height/2);
    return buffer.toDataURL();
  }
  function rotate() { angle = (angle+1)%4; pic.src = render(); }
  bar.append(button('−','zoom',.8),button('+','zoom',1.25),btn('↻',rotate),
    btn('1:1',()=>send('zoom',angle % 2 ? 'originalRotated' : 'original')),
    btn('复制',()=>send('copy',render())),btn('保存',()=>send('save',render())),
    button('关闭','close'));
  area.append(pic); frame.append(bar,area); root.append(frame);
  frame.onwheel = event => { if(event.deltaY) send('zoom',event.deltaY<0?1.25:.8).catch(()=>{}); };
  addEventListener('keydown',event => { if(event.key.toLowerCase()==='r') rotate(); });
  cancelOnEscape();
}

window.tomo.ready().then(async view => {
  document.title = 'TOMOpaste' + ({ edit:' · 标注',pin:' · 贴图',window:' · 窗口截图',swatch:' · 取色' }[view.type] || '');
  const pages = { home:dashboard,settings:preferences,history,edit:editor,pin:pinned,
    region:selectRegion,full:fullCapture,color:selectRegion,window:chooseWindow,swatch,test:smokeTest };
  await pages[view.type](view);
}).catch(error => notify(error.message));
