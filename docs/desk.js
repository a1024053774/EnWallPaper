// The desktop on the first screen: wallpapers, clock, widgets and the menu-bar panel, plus the lighting switcher.
// Wall, lighting and museum for each picture are the app's own: each sample is rendered by `wallcheck --styles`
// with the wall's default light (Sources/WallCore/Gallery.swift, Themes.swift).

const ART = {
  monet:   { artist: '莫奈', title: '日出·印象', date: '1872', source: '名画全集' },
  cranach: { artist: '老卢卡斯·克拉纳赫', title: '帕里斯的评判', date: '约 1528', source: '大都会艺术博物馆' },
  starry:  { artist: '梵高', title: '星夜', date: '1889', source: '名画全集' },
  wave:    { artist: '葛饰北斋', title: '神奈川冲浪里', date: '约 1831', source: '名画全集' },
};

const SETS = {
  light: [
    { file: 'light-sage-monet',    art: 'monet',   wall: '灰绿',     ref: '参考普拉多',       light: '柔光洗墙' },
    { file: 'light-linen-cranach', art: 'cranach', wall: '亚麻金框', ref: '参考巴恩斯基金会', light: '画灯' },
    { file: 'light-stone-starry',  art: 'starry',  wall: '石灰华',   ref: '参考金贝尔美术馆', light: '拱顶天光' },
    { file: 'light-washi-wave',    art: 'wave',    wall: '和纸',     ref: '桧木细框',         light: '柔光洗墙' },
    { file: 'light-gallery-wave',  art: 'wave',    wall: '美术馆灰', ref: '参考荷兰国立博物馆', light: '柔光洗墙' },
    { file: 'light-dove-cranach',  art: 'cranach', wall: '鸽灰',     ref: '细金框',           light: '柔光洗墙' },
  ],
  dark: [
    { file: 'dark-forest-monet',    art: 'monet',   wall: '墨绿',       ref: '参考弗里克收藏馆', light: '画灯' },
    { file: 'dark-salon-cranach',   art: 'cranach', wall: '古典沙龙',   ref: '金色雕花框',       light: '画灯' },
    { file: 'dark-midnight-starry', art: 'starry',  wall: '夜蓝',       ref: '黄铜内衬浮框',     light: '射灯' },
    { file: 'dark-oxblood-cranach', art: 'cranach', wall: '酒红',       ref: '参考卢浮宫',       light: '射灯' },
    { file: 'dark-walnut-cranach',  art: 'cranach', wall: '胡桃木护墙', ref: '壁灯',             light: '烛光' },
    { file: 'dark-brinjal-starry',  art: 'starry',  wall: '茄紫',       ref: '深茄紫墙',         light: '暗房低照' },
  ],
};

const root = document.documentElement;
const systemDark = matchMedia('(prefers-color-scheme: dark)');
const $ = (id) => document.getElementById(id);

const tone = () => root.dataset.tone || (systemDark.matches ? 'dark' : 'light');
let index = 0;

// Two wallpaper layers: the new picture loads into the hidden one, then fades in over the old.
const layers = [...document.querySelectorAll('.wall')];
function showWall(src) {
  const front = layers.find((l) => l.classList.contains('is-on'));
  const back = layers.find((l) => l !== front);
  const img = back.querySelector('img');
  back.querySelectorAll('source').forEach((s) => s.remove());   // the first layer starts as a <picture> for no-JS
  const reveal = () => { back.classList.add('is-on'); front.classList.remove('is-on'); };
  img.onload = reveal;
  img.src = src;
  if (img.complete && img.naturalWidth) reveal();
}

function render(fade = true) {
  const set = SETS[tone()];
  index = (index + set.length) % set.length;
  const item = set[index], art = ART[item.art];
  if (fade) showWall(`assets/desk/${item.file}.jpg`);
  $('w-wall').textContent = item.wall;
  $('w-meta').textContent = `${item.ref} · ${item.light}`;
  $('p-thumb').src = `assets/desk/${item.file}-t.jpg`;
  $('p-artist').textContent = art.artist;
  $('p-title').textContent = art.title;
  $('p-meta').textContent = `${art.source} · ${art.date}`;
  // Up next: the following three, each a button that hangs it.
  const thumbs = $('w-thumbs');
  thumbs.replaceChildren(...[1, 2, 3].map((k) => {
    const n = (index + k) % set.length, it = set[n];
    const b = document.createElement('button');
    b.type = 'button';
    b.setAttribute('aria-label', `换成${ART[it.art].title}（${it.wall}）`);
    b.innerHTML = `<img src="assets/desk/${it.file}-t.jpg" alt="" width="360" height="234">`;
    b.addEventListener('click', () => { index = n; render(); });
    return b;
  }));
  // Warm the next picture so → feels instant.
  new Image().src = `assets/desk/${set[(index + 1) % set.length].file}.jpg`;
}

function step(d) {
  if (d === 'shuffle') {
    const n = SETS[tone()].length;
    index = (index + 1 + Math.floor(Math.random() * (n - 1))) % n;
  } else index += d;
  render();
}

// Clock in the menu bar and the widget, in the visitor's own time.
function tick() {
  const now = new Date();
  const hm = now.toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit', hour12: false });
  $('w-time').textContent = hm;
  $('w-date').textContent = now.toLocaleDateString('zh-CN', { month: 'long', day: 'numeric', weekday: 'long' });
  $('mb-clock').textContent = `${now.toLocaleDateString('zh-CN', { month: 'numeric', day: 'numeric', weekday: 'short' })} ${hm}`;
  $('mb-clock').dateTime = now.toISOString();
}
tick();
setInterval(tick, 15000);

// Menu-bar panel.
const panel = $('panel'), panelButton = $('panel-button');
function setPanel(open) {
  panel.hidden = !open;
  panelButton.setAttribute('aria-expanded', String(open));
}
panelButton.addEventListener('click', () => setPanel(panel.hidden));
document.addEventListener('click', (e) => {
  if (!panel.hidden && !panel.contains(e.target) && !panelButton.contains(e.target)) setPanel(false);
});
document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape' && !panel.hidden) { setPanel(false); panelButton.focus(); }
});
panel.querySelectorAll('[data-step]').forEach((b) => b.addEventListener('click', () => {
  const s = b.dataset.step;
  step(s === 'shuffle' ? s : Number(s));
}));

// ← → change the wallpaper while the desktop is on screen, as they do in the app.
let deskVisible = false;
new IntersectionObserver(([e]) => { deskVisible = e.intersectionRatio > 0.5; }, { threshold: 0.5 }).observe($('screen'));
document.addEventListener('keydown', (e) => {
  if (!deskVisible || e.metaKey || e.ctrlKey || e.altKey) return;
  if (e.target.closest('.gallery, input, textarea, [contenteditable]')) return;
  if (e.key === 'ArrowRight') { step(1); e.preventDefault(); }
  if (e.key === 'ArrowLeft') { step(-1); e.preventDefault(); }
});

// Wall tone: follow the system, or one tone, like the setting in the app. The whole page follows.
document.querySelectorAll('[data-tone]').forEach((b) => b.addEventListener('click', () => {
  const t = b.dataset.tone, before = tone();
  if (t === 'system') delete root.dataset.tone; else root.dataset.tone = t;
  document.querySelectorAll('[data-tone]').forEach((o) => o.setAttribute('aria-pressed', String(o === b)));
  if (tone() !== before) render();
}));
systemDark.addEventListener('change', () => { if (!root.dataset.tone) render(); });

// Open on The Starry Night, the picture the static page loads.
index = SETS[tone()].findIndex((it) => it.art === 'starry');
render(false);

// Lighting switcher.
const lightImage = $('light-image'), lightNote = $('light-note');
document.querySelectorAll('.light-list button').forEach((b) => b.addEventListener('click', () => {
  lightImage.src = `assets/lights/${b.dataset.light}.jpg`;
  lightImage.alt = `灰蓝墙上的《星夜》，${b.textContent}`;
  lightNote.textContent = b.dataset.note;
  document.querySelectorAll('.light-list button').forEach((o) => o.setAttribute('aria-pressed', String(o === b)));
}));
