import { plates } from './plates.js?v=portraits1';

const records = [
  ["1989tv", "沙丘、栈桥、条纹衫。海鸥沿着封套上的天空飞远，浪花漫到画框外。"],
  ["ttpd", "从《Fortnight》的两张单曲封套，翻到斜窗下的黑白肖像。"],
  ["showgirl", "孔雀绿的羽毛与金色镜灯，照亮化妆间里的一刻。"],
  ["debut", "白裙沾上溪水，蓝色波纹从裙边一直漾到墙角。"],
  ["fearless", "秋千上的白裙荡过花园，星屑落进暮色。"],
  ["fearlesstv", "逆光里的发丝化成金色绸缎。翻到最后三页，回看 2008 年的写真。"],
  ["speak", "把裙摆上飞溅的紫色颜料，一笔带到画框外。"],
  ["speaktv", "从丁香色薄纱翻到花树下，让一地花瓣接住裙摆。"],
  ["red", "帽檐遮住午后的阳光，斜影掠过暗红色的墙面。"],
  ["redtv", "把敞篷车开进秋天。沿着画框下的公路，驶入远处的枫林。"],
  ["1989", "纽约天际线铺成一面墙，留住拍立得白边里的城市。"],
  ["reputation", "让黑白铅字铺满墙面，给肖像留出一栏。"],
  ["lover", "眼角的亮片在粉蓝色晚霞里，拼出一颗心。"],
  ["folklore", "沿着林间小路向前。雾气漫过草地，树梢隐在天光里。"],
  ["evermore", "格纹大衣的暖褐色，落在林间小径和湖边木栈道上。"],
  ["midnights", "电话旁的台灯还亮着，窗外的新月指向午夜。"],
];

export function present(room) {
  if (!room.hasChildNodes()) {
    room.innerHTML = `
      <div class="record-copy">
        <div class="record-kicker">TAYLOR SWIFT　 /　专辑影廊</div>
        <div aria-live="polite">
          <h2 class="record-title" lang="en"></h2>
          <i class="record-version" lang="en"></i>
          <p class="record-story"></p>
        </div>
        <div class="record-picker">
          <button type="button" aria-label="上一张专辑">←</button>
          <select class="album-picker" aria-label="选择专辑"></select>
          <button type="button" aria-label="下一张专辑">→</button>
        </div>
        <a class="record-action" href="extensions.html#install">查看扩展与下载　↗</a>
      </div>
      <figure class="record-art">
        <div class="sleeve">
          <span aria-hidden="true"></span>
          <button hidden type="button" class="retry-photo">未载入 · 重试</button>
        </div>
        <figcaption>
          <button type="button" aria-label="上一张照片">‹</button>
          <span role="status" aria-atomic="true"></span>
          <button type="button" aria-label="下一张照片">›</button>
          <a target="_blank" rel="noreferrer">来源 ↗</a>
        </figcaption>
      </figure>`;
    const pick = room.querySelector('select');
    for (const [id] of records) pick.add(new Option(plates[id][0][0], id));
    const sleeve = room.querySelector('.sleeve');
    const retry = sleeve.querySelector('.retry-photo');
    const status = room.querySelector('figcaption span');
    const link = room.querySelector('figcaption a');
    let index = 0;
    function turn(step) {
      const album = plates[pick.value];
      index = step ? (index + step + album.length) % album.length : 0;
      const [caption, image, source, credit] = album[index];
      const label = index ? '内页 ' + index + ' / ' + (album.length - 1) : '封面 · 翻看 ' + (album.length - 1) + ' 张';
      status.textContent = label;
      link.href = source;
      link.title = credit;
      link.setAttribute('aria-label', caption + ' · ' + credit + ' · 打开来源');
      sleeve.firstElementChild.textContent = caption;
      retry.hidden = true;
      sleeve.querySelector('img')?.remove();
      const img = new Image();
      img.alt = pick.selectedOptions[0].text + ' · ' + caption;
      img.referrerPolicy = 'no-referrer';
      img.hidden = true;
      img.onload = () => { img.hidden = false; };
      img.onerror = () => {
        if (img.parentElement === sleeve) retry.hidden = false;
      };
      retry.onclick = () => {
        next.focus({ preventScroll: true });
        retry.hidden = true;
        img.src = image;
      };
      img.src = image;
      sleeve.append(img);
    }
    const [prev, next] = room.querySelectorAll('figcaption button');
    prev.onclick = () => turn(-1);
    next.onclick = () => turn(1);
    function show() {
      const [id, story] = records[pick.selectedIndex];
      const title = pick.selectedOptions[0].text;
      const [name, version] = title.split(' (');
      room.dataset.record = id;
      room.style.setProperty('--record-day', 'url(assets/records/ts-' + id + '.jpg?v=portraits1)');
      room.style.setProperty('--record-night', 'url(assets/records/ts-' + id + (id === '1989tv' ? '-night' : '') + '.jpg?v=portraits1)');
      room.querySelector('h2').textContent = name;
      room.querySelector('i').textContent = version ? version.slice(0, -1) : 'Taylor Swift';
      room.querySelector('p').textContent = story;
      turn(0);
    }
    pick.onchange = show;
    room.querySelectorAll('.record-picker button').forEach((button, i) => {
      button.onclick = () => {
        pick.selectedIndex = (pick.selectedIndex + (i ? 1 : -1) + records.length) % records.length;
        show();
      };
    });
    if (document.body.classList.contains('extensions')) {
      const link = room.querySelector('.record-action');
      link.href = '#install';
      link.textContent = '安装说明　↓';
    }
    show();
  } else {
    const pick = room.querySelector('select');
    pick.selectedIndex = 0;
    pick.onchange();
  }
}
