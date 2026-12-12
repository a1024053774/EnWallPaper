const desk = document.getElementById('desktop');
const controls = desk.querySelector('.console');
const mount = desk.querySelector('.hanging');
const art = document.getElementById('artworks');
const label = input => input.labels[0].textContent;
const selected = name => controls.querySelector('input[name="' + name + '"]:checked');

export function setupDesk(slides) {
  let customized = false;
  let fixed = false;
  slides.forEach(slide => {
    const input = document.createElement('input');
    input.type = 'radio';
    input.name = 'art';
    input.value = slide.dataset.art;
    input.id = 'art-' + input.value;
    input.className = 'sr';
    const choice = document.createElement('label');
    choice.htmlFor = input.id;
    choice.title = slide.querySelector('h2').textContent;
    choice.append(slide.querySelector('img').cloneNode());
    art.append(input, choice);
  });

  function display() {
    const slide = slides.find(s => s.dataset.art === selected('art').value);
    const wall = selected('wall'), light = selected('light');
    desk.dataset.wall = wall.value;
    desk.dataset.tone = ['midnight','forest','walnut','oxblood','slate','darkroom','rijks'].includes(wall.value) ? 'dark' : 'light';
    desk.dataset.light = mount.dataset.light = light.value;
    desk.style.setProperty('--mural', 'url(assets/gallery/scene-' + slide.dataset.art + '.webp)');
    desk.classList.toggle('curated', wall.value === slide.dataset.wall);
    const image = mount.querySelector('img');
    const artwork = slide.querySelector('img');
    if (image.src !== artwork.src) image.replaceWith(artwork.cloneNode());
    const caption = slide.querySelector('figcaption').cloneNode(true);
    caption.querySelector('span').textContent = label(wall) + '展墙 · ' + label(light);
    mount.querySelector('figcaption').replaceWith(caption);
    document.getElementById('selection').textContent = '《' + slide.querySelector('h2').textContent + '》 · ' + label(wall) + ' · ' + label(light);
  }

  function hang(slide) {
    document.getElementById('art-' + slide.dataset.art).checked = true;
    document.getElementById('wall-' + slide.dataset.wall).checked = true;
    document.getElementById('light-' + slide.dataset.light).checked = true;
    display();
  }
  function refresh() {
    customized = true;
    if (fixed) display();
    else hang(slides.find(s => s.dataset.art === selected('art').value));
  }
  controls.addEventListener('change', event => {
    if (event.target.name !== 'art') fixed = true;
    refresh();
  });
  document.getElementById('restore').onclick = () => {
    fixed = false;
    refresh();
  };
  function next(delta) {
    const choices = [...art.querySelectorAll('input')];
    const index = choices.indexOf(selected('art'));
    choices[(index + delta + choices.length) % choices.length].checked = true;
    refresh();
  }
  document.getElementById('shuffle').onclick = () => next(1 + Math.floor(Math.random() * (slides.length - 1)));
  const preview = document.getElementById('preview');
  function hide(hidden) {
    controls.hidden = hidden;
    preview.setAttribute('aria-pressed', String(hidden));
    preview.querySelector('span').textContent = hidden ? '显示控件' : '隐藏控件';
  }
  hide(false);
  preview.onclick = () => hide(!controls.hidden);
  document.addEventListener('keydown', event => {
    if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey) return;
    const box = desk.getBoundingClientRect();
    if (box.top > innerHeight / 2 || box.bottom <= innerHeight / 2) return;
    if (event.key === 'Escape') hide(false);
    if (event.target.closest('input, select, button, a, [contenteditable]')) return;
    if (event.key === 'ArrowRight' || event.key === 'ArrowLeft') {
      event.preventDefault();
      next(event.key === 'ArrowRight' ? 1 : -1);
    }
  });
  slides.forEach(slide => slide.querySelector('.try').onclick = () => {
    customized = fixed = false;
    hang(slide);
    hide(false);
  });
  // Scrolling down follows the exhibition until the visitor makes a choice.
  return slide => {
    if (!customized) hang(slide);
    else if (!fixed) refresh();
  };
}

const tick = () => {
  const now = new Date();
  const clock = document.getElementById('clock');
  clock.textContent = now.toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit', hour12: false });
  clock.dateTime = now.toISOString();
};
tick();
setInterval(tick, 15000);

// Lighting switcher.
const lightImage = document.getElementById('light-image'), lightNote = document.getElementById('light-note');
document.querySelectorAll('.light-list button').forEach((b) => b.addEventListener('click', () => {
  lightImage.src = `assets/lights/${b.dataset.light}.jpg`;
  lightImage.alt = `灰蓝墙上的《星夜》，${b.textContent}`;
  lightNote.textContent = b.dataset.note;
  document.querySelectorAll('.light-list button').forEach((o) => o.setAttribute('aria-pressed', String(o === b)));
}));
