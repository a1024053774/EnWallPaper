const reel = document.querySelector('.reel');
const film = reel.querySelector('video');
const transport = reel.querySelector('.transport');
const seek = transport.querySelector('input');
const timing = transport.querySelector('.timing');
const playback = transport.querySelector('.playback');
const sound = transport.querySelector('.sound');
const captions = transport.querySelector('.captions');
const fullscreen = transport.querySelector('.fullscreen');
const chapters = document.querySelector('.chapters');
const motion = matchMedia('(prefers-reduced-motion: reduce)');

let started = false;
function play() {
  started = true;
  film.play().catch(syncPlayback);
}
function syncPlayback() {
  const paused = film.paused;
  playback.querySelector('use').setAttribute('href', paused ? '#play' : '#pause');
  playback.querySelector('span').textContent = paused ? '播放' : '暂停';
}
playback.onclick = film.onclick = () => film.paused ? play() : film.pause();
film.addEventListener('play', () => { started = true; syncPlayback(); });
film.addEventListener('pause', syncPlayback);
sound.onclick = () => { film.muted = !film.muted; };
film.addEventListener('volumechange', () => { sound.textContent = film.muted ? '打开声音' : '静音'; });

const track = film.textTracks[0];
function syncCaptions() {
  captions.setAttribute('aria-pressed', track.mode === 'showing');
}
captions.onclick = () => { track.mode = track.mode === 'showing' ? 'disabled' : 'showing'; };
film.textTracks.addEventListener('change', syncCaptions);
syncCaptions();

if (document.fullscreenEnabled) {
  fullscreen.hidden = false;
  fullscreen.onclick = () => document.fullscreenElement ? document.exitFullscreen() : reel.requestFullscreen();
  document.addEventListener('fullscreenchange', () => {
    fullscreen.setAttribute('aria-label', document.fullscreenElement === reel ? '退出全屏' : '全屏');
  });
} else if (film.webkitEnterFullscreen) {
  fullscreen.hidden = false;
  fullscreen.onclick = () => film.webkitEnterFullscreen();
}

function clock(seconds) {
  return [Math.floor(seconds / 60), Math.floor(seconds % 60)].map(n => String(n).padStart(2, '0')).join(':');
}
function progress() {
  if (Number.isFinite(film.duration)) seek.max = film.duration;
  seek.value = film.currentTime;
  seek.style.setProperty('--played', (100 * film.currentTime / seek.max) + '%');
  timing.textContent = clock(film.currentTime) + ' / ' + clock(seek.max);
  seek.setAttribute('aria-valuetext', timing.textContent);
  const active = [...chapters.children].reverse().find(item => film.currentTime >= Number(item.dataset.time));
  for (const item of chapters.children) {
    if (item === active && film.currentTime < 35) item.setAttribute('aria-current', 'true');
    else item.removeAttribute('aria-current');
  }
}
seek.oninput = () => {
  if (film.readyState === 0) film.preload = 'auto';
  film.currentTime = Number(seek.value);
  progress();
};
film.addEventListener('timeupdate', progress);
film.addEventListener('loadedmetadata', progress);
progress();
for (const chapter of chapters.children) {
  chapter.onclick = () => {
    film.currentTime = Number(chapter.dataset.time);
    reel.scrollIntoView({ block: 'nearest' });
    play();
  };
}

new IntersectionObserver(([entry]) => {
  if (!entry.isIntersecting) film.pause();
  else if (entry.intersectionRatio >= .6 && !started && !motion.matches) play();
}, { threshold: [0, .6] }).observe(film);
motion.addEventListener('change', () => { if (motion.matches) film.pause(); });

film.controls = false;
transport.hidden = chapters.hidden = false;
