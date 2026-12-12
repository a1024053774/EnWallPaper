const film = document.querySelector('#film video');
const chapters = document.querySelector('.chapters');
const motion = matchMedia('(prefers-reduced-motion: reduce)');

// Start once, silently, when the reader reaches the film. Native controls own
// subsequent playback, including a deliberate pause or replay.
let started = false;
film.addEventListener('play', () => { started = true; });
function play() {
  film.play().catch(() => {
    // Browser playback policy can require an explicit tap on the native player.
    started = true;
  });
}
new IntersectionObserver(([entry]) => {
  if (!entry.isIntersecting) film.pause();
  else if (entry.intersectionRatio >= .6 && !started && !motion.matches) play();
}, { threshold: [0, .6] }).observe(film);
motion.addEventListener('change', () => { if (motion.matches) film.pause(); });

chapters.hidden = false;
for (const chapter of chapters.children) {
  chapter.onclick = () => {
    film.currentTime = Number(chapter.dataset.time);
    film.scrollIntoView({ block: 'nearest' });
    play();
  };
}
film.addEventListener('timeupdate', () => {
  const active = [...chapters.children].reverse().find(item => film.currentTime >= Number(item.dataset.time));
  for (const item of chapters.children) {
    if (item === active && film.currentTime < 35) item.setAttribute('aria-current', 'true');
    else item.removeAttribute('aria-current');
  }
});
