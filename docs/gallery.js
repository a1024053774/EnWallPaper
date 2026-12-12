import { present } from './records.js?v=portraits1';
import { setupDesk } from './desk.js';

const scheme = document.querySelector('meta[name=color-scheme]');
const theme = document.querySelector('.theme select');
const system = matchMedia('(prefers-color-scheme: dark)');
function describeSystem() {
  theme.options[0].textContent = system.matches ? '跟随系统（深色）' : '跟随系统（浅色）';
}
describeSystem();
system.addEventListener('change', describeSystem);
theme.value = scheme.content;
theme.parentElement.hidden = false;
theme.onchange = () => {
  scheme.content = theme.value;
  changeEdition();
  try {
    if (theme.value === 'light dark') localStorage.removeItem('EnWallPaper.theme');
    else localStorage.setItem('EnWallPaper.theme', theme.value);
  } catch { /* Keep the choice for this page even if storage is blocked. */ }
};
window.addEventListener('storage', event => {
  if (event.key === 'EnWallPaper.theme' || event.key === null) {
    theme.value = scheme.content = event.newValue || 'light dark';
    changeEdition();
  }
});

const gallery = document.querySelector('.gallery');
const track = gallery.querySelector('.track');
const slides = [...track.children];
const markers = gallery.querySelector('.miniatures');
const status = gallery.querySelector('[role=status]');
const works = [...slides, ...document.querySelector('#studies').content.children];
const previewSlide = setupDesk(works);
let pending, previous, current;

// Each cover is a complete WallCore render, including the cast shadow,
// frame, light fixture and mural. The small framed images feed the controls.
function changeEdition() {
  const dark = theme.value === 'dark' || (theme.value === 'light dark' && system.matches);
  gallery.dataset.edition = dark ? 'dark' : 'light';
  for (const slide of works) {
    const [wall, light] = (dark ? slide.dataset.night : slide.dataset.day).split(' ');
    slide.dataset.wall = wall;
    slide.dataset.light = light;
    const name = document.getElementById('wall-' + wall).labels[0].title;
    const lamp = document.getElementById('light-' + light).labels[0].textContent;
    slide.querySelector('figcaption span').textContent = name + ' · ' + lamp;
    slide.style.setProperty('--scene', 'url(assets/gallery/scene-' + slide.dataset.art + '.webp)');
    slide.style.setProperty('--cover', 'url(assets/gallery/' + slide.dataset.art + '-' + gallery.dataset.edition + '.webp)');
  }
  if (current) previewSlide(current);
}
changeEdition();
system.addEventListener('change', changeEdition);

const buttons = slides.map((slide) => {
  const button = document.createElement('button');
  button.type = 'button';
  const thumb = slide.querySelector('img').cloneNode();
  thumb.alt = '';
  button.append(thumb);
  button.setAttribute('aria-label', '查看' + slide.querySelector('h2').textContent);
  button.addEventListener('click', () => go(slide));
  markers.append(button);
  return button;
});

function highlight(slide) {
  if (slide === current) return;
  current = slide;
  previewSlide(slide);
  for (const item of slides) item.inert = item !== slide;
  buttons.forEach((button, i) => {
    if (slide === slides[i]) button.setAttribute('aria-current', 'true');
    else button.removeAttribute('aria-current');
  });
}

function nearest() {
  return slides.reduce((best, slide) =>
    Math.abs(slide.offsetLeft - track.scrollLeft) < Math.abs(best.offsetLeft - track.scrollLeft) ? slide : best);
}

function settle() {
  const slide = nearest();
  if (pending && pending !== slide) return;
  pending = null;
  highlight(slide);
  if (previous && previous !== slide) status.textContent = slide.getAttribute('aria-label');
  previous = slide;
}

function go(slide) {
  pending = slide;
  highlight(slide);
  const distance = Math.abs(track.scrollLeft - slide.offsetLeft);
  // Skip intervening works on a wrap or a direct jump.
  track.scrollTo({ left: slide.offsetLeft, behavior: distance > track.clientWidth + 1 ? 'instant' : 'auto' });
  if (distance < 1) settle();
}

function step(direction) {
  const index = slides.indexOf(pending || nearest());
  go(slides[(index + direction + slides.length) % slides.length]);
}

gallery.querySelectorAll('[data-move]').forEach(button => {
  button.addEventListener('click', () => step(Number(button.dataset.move)));
});
for (const type of ['pointerdown', 'wheel', 'touchstart']) {
  track.addEventListener(type, () => { pending = null; }, { passive: true });
}
let frame, timeout;
track.addEventListener('scroll', () => {
  if (!pending && !frame) frame = requestAnimationFrame(() => {
    frame = null;
    if (!pending) highlight(nearest());
  });
  if (!('onscrollend' in track)) {
    clearTimeout(timeout);
    timeout = setTimeout(settle, 150);
  }
});
if ('onscrollend' in track) track.addEventListener('scrollend', settle);

document.addEventListener('keydown', event => {
  if (!room.hidden) {
    if (event.key === 'Escape' && gallery.getBoundingClientRect().bottom > 0) closeGift();
    return;
  }
  if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
  if (event.target !== document.body && event.target !== track) return;
  if (gallery.getBoundingClientRect().bottom < innerHeight / 2) return;
  if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft') return;
  pause();
  event.preventDefault();
  step(event.key === 'ArrowRight' ? 1 : -1);
});
settle();
gallery.querySelector('.controls').hidden = false;

// Give each description time to be read. Stop advancing after interaction, and
// never start a timer off screen, in a background tab or with reduced motion.
const playback = gallery.querySelector('.playback');
const reduce = matchMedia('(prefers-reduced-motion: reduce)');
let playing = !reduce.matches;
let visible = false;
let timer;
function schedule() {
  clearTimeout(timer);
  playback.hidden = reduce.matches;
  playback.setAttribute('aria-label', playing ? '暂停轮播' : '播放轮播');
  playback.querySelector('use').setAttribute('href', playing ? '#pause' : '#play');
  status.setAttribute('aria-live', playing ? 'off' : 'polite');
  if (playing && visible && !document.hidden) {
    timer = setTimeout(() => {
      step(1);
      schedule();
    }, 8500);
  }
}
function pause(event) {
  if (event?.target instanceof Node && playback.contains(event.target)) return;
  playing = false;
  schedule();
}
playback.addEventListener('click', () => {
  playing = !playing;
  schedule();
});
gallery.addEventListener('focusin', pause);
gallery.addEventListener('pointerdown', pause);
track.addEventListener('wheel', pause, { passive: true });
reduce.addEventListener('change', pause);
document.addEventListener('visibilitychange', schedule);
new IntersectionObserver(([entry]) => {
  visible = entry.intersectionRatio > .6;
  schedule();
}, { threshold: .6 }).observe(gallery);
schedule();

// Only the paper, ribbons and coastline move. The sleeve appears after the reveal.
const gift = document.querySelector('#gift');
const room = document.querySelector('#record-room');
const controls = gallery.querySelector('.controls');
gift.hidden = false;
let wrapping;
function closeGift() {
  wrapping?.remove();
  room.getAnimations().forEach(animation => animation.cancel());
  room.classList.remove('wrapped');
  room.hidden = true;
  track.inert = controls.inert = false;
  gift.setAttribute('aria-expanded', 'false');
  gift.textContent = '霉粉专属礼物 🎁';
  gift.focus({ preventScroll: true });
}

gift.onclick = () => {
  if (!room.hidden) return closeGift();
  pause();
  present(room);
  room.hidden = false;
  room.scrollTop = 0;
  track.inert = controls.inert = true;
  gift.setAttribute('aria-expanded', 'true');
  gift.textContent = '收起礼物　×';
  if (reduce.matches) return;

  const paper = document.createElement('div');
  wrapping = paper;
  paper.className = 'unboxing';
  paper.setAttribute('aria-hidden', 'true');
  paper.innerHTML = '<div class="parcel"><i></i></div>';
  gallery.append(paper);
  room.classList.add('wrapped');
  const reveal = room.animate([
    { clipPath: 'circle(0% at 50% 50%)' },
    { clipPath: 'circle(72% at 50% 50%)' }
  ], { delay: 350, duration: 580, easing: 'cubic-bezier(.5,0,.12,1)', fill: 'backwards' });
  reveal.onfinish = () => room.classList.remove('wrapped');
  const inks = ['#e8bb6d', '#faf6dc', '#70a9c4', '#c56551', '#266280'];
  for (let i = 0; i < 54; i++) {
    const bit = document.createElement('i');
    bit.className = 'confetti';
    bit.style.background = inks[i % inks.length];
    paper.append(bit);
    const angle = i * 2.4;
    const dx = Math.cos(angle) * (18 + Math.random() * 34);
    const dy = Math.sin(angle) * 31 - 12;
    bit.animate([0, .25, .5, .75, 1].map(t => ({
      transform: 'translate(' + dx*t + 'vw,' + (dy*t*2 + 47*t*t) + 'svh) rotate(' + i*t*27 + 'deg)',
      opacity: t <= .5 ? 1 : 2*(1-t)
    })), { delay: 332 + i*1.3, duration: 900, fill: 'backwards' });
  }
  paper.onanimationend = event => {
    if (event.animationName === 'unwrap') paper.remove();
  };
};
