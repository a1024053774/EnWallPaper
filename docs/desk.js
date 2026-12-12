const desk = document.getElementById('desktop');
const controls = desk.querySelector('.console');
const mount = desk.querySelector('.hanging');
const art = document.getElementById('artworks');
const label = input => input.labels[0].textContent;
const selected = name => controls.querySelector('input[name="' + name + '"]:checked');

export function setupDesk(slides) {
  let customized = false;
  const current = () => slides.find(s => s.dataset.art === selected('art').value);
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
    const slide = current();
    const finish = selected('finish');
    const wall = selected('wall'), light = selected('light');
    desk.dataset.wall = wall.value;
    desk.dataset.tone = ['midnight','forest','walnut','oxblood','slate','darkroom','rijks'].includes(wall.value) ? 'dark' : 'light';
    desk.dataset.light = mount.dataset.light = light.value;
    desk.style.setProperty('--mural', 'url(assets/gallery/scene-' + slide.dataset.art + '.webp)');
    desk.dataset.finish = finish.value;
    desk.style.setProperty('--cover', slide.style.getPropertyValue('--cover'));
    const recommended = finish.value === 'bleed' && wall.value === slide.dataset.wall && light.value === slide.dataset.light;
    desk.classList.toggle('curated', recommended);
    const image = mount.querySelector('img');
    const artwork = slide.querySelector('img');
    if (image.src !== artwork.src) image.replaceWith(artwork.cloneNode());
    const caption = slide.querySelector('figcaption').cloneNode(true);
    caption.querySelector('span').textContent = slide.querySelector('h2').textContent;
    mount.querySelector('figcaption').replaceWith(caption);
    const source = { damask: '加德纳博物馆', travertine: '金贝尔美术馆' }[finish.value];
    document.getElementById('selection').textContent = [recommended ? '作品推荐' : source,
      label(wall), finish.value === 'original' ? null : label(finish), label(light)].filter(Boolean).join(' · ');
  }

  function hang(slide) {
    document.getElementById('finish-bleed').checked = true;
    document.getElementById('art-' + slide.dataset.art).checked = true;
    document.getElementById('wall-' + slide.dataset.wall).checked = true;
    document.getElementById('light-' + slide.dataset.light).checked = true;
    display();
  }
  function refresh() {
    customized = true;
    hang(current());
  }
  controls.addEventListener('change', event => {
    const name = event.target.name;
    if (name === 'art') return refresh();
    customized = true;
    if (name === 'wall') document.getElementById('finish-original').checked = true;
    if (name === 'finish') {
      const preset = { damask: 'picture', travertine: 'vault' }[event.target.value];
      document.getElementById('light-' + (preset || current().dataset.light)).checked = true;
    }
    display();
  });
  document.getElementById('restore').onclick = refresh;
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
  document.querySelectorAll('.slide .try').forEach(link => link.onclick = () => {
    const slide = link.closest('.slide');
    customized = true;
    hang(slide);
    hide(false);
  });
  // Scrolling down follows the exhibition until the visitor makes a choice.
  return slide => {
    if (!customized) hang(slide);
    else if (desk.classList.contains('curated')) hang(current());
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
