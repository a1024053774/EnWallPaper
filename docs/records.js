// The preview loads only the selected sleeve. Photos are never mirrored on Pages.
const records = [
  ["1989tv", "1989 (Taylor’s Version)", "海鸥飞出唱片封套，薄薄的浪花一层层漫过桌面。入夜，海岸只留一盏暖光。", "https://coverartarchive.org/release/8f6035ee-75b3-481e-b13d-0e1ef306122a/36783816104-500.jpg", "https://musicbrainz.org/release/8f6035ee-75b3-481e-b13d-0e1ef306122a/cover-art"],
  ["ttpd", "The Tortured Poets Department", "斜窗照在折起的信纸上，《Fortnight》的巴黎舞台藏在下一页。", "https://coverartarchive.org/release/615ddd12-afb7-4c9c-8e2c-88efc96734ca/38321401768-500.jpg", "https://musicbrainz.org/release/615ddd12-afb7-4c9c-8e2c-88efc96734ca/cover-art"],
  ["showgirl", "The Life of a Showgirl", "孔雀绿的幕布拉开，金色灯泡亮起，今晚的演出就要开始。", "https://coverartarchive.org/release/c6f36737-e382-4754-960d-fcc746e973a1/43009973169-500.jpg", "https://musicbrainz.org/release/c6f36737-e382-4754-960d-fcc746e973a1/cover-art"],
  ["debut", "Taylor Swift", "让草地和远山留在画框外，回到第一张唱片的夏天。", "https://coverartarchive.org/release/b041a1fb-165f-4a78-a5f4-19dbfc4c480f/30448340275-500.jpg", "https://musicbrainz.org/release/b041a1fb-165f-4a78-a5f4-19dbfc4c480f/cover-art"],
  ["fearless", "Fearless", "把舞台上的金色碎光，撒在黄昏的墙上。", "https://coverartarchive.org/release/6b36d317-b26f-496a-98d6-bb5dec9b173a/40731862566-500.jpg", "https://musicbrainz.org/release/6b36d317-b26f-496a-98d6-bb5dec9b173a/cover-art"],
  ["fearlesstv", "Fearless (Taylor’s Version)", "旧旋律从暖色光晕里醒来，像一张晒过太阳的照片。", "https://coverartarchive.org/release/a58feec1-ad49-44e9-99d8-698e8c1973cd/30448620452-500.jpg", "https://musicbrainz.org/release/a58feec1-ad49-44e9-99d8-698e8c1973cd/cover-art"],
  ["speak", "Speak Now", "紫色帷幕垂到地面，追光停在裙摆上。", "https://coverartarchive.org/release/b5e2fc4f-ae51-3a32-9a5a-31224a91807d/8900360437-500.jpg", "https://musicbrainz.org/release/b5e2fc4f-ae51-3a32-9a5a-31224a91807d/cover-art"],
  ["speaktv", "Speak Now (Taylor’s Version)", "让紫罗兰色的丝绒和穹顶天光，为重录版搭一座小剧场。", "https://coverartarchive.org/release/a4b12757-fcae-493d-8769-cd46b5992c2e/35582451846-500.jpg", "https://musicbrainz.org/release/a4b12757-fcae-493d-8769-cd46b5992c2e/cover-art"],
  ["red", "Red", "一束画灯照亮暗红色的幕布，像拉开一场秋日演出。", "https://coverartarchive.org/release/22cdc2ff-de42-4286-af9c-0917720ea92d/30972212603-500.jpg", "https://musicbrainz.org/release/22cdc2ff-de42-4286-af9c-0917720ea92d/cover-art"],
  ["redtv", "Red (Taylor’s Version)", "窗外是层层秋林，窗内留下红围巾的格纹。", "https://coverartarchive.org/release/9929d215-1001-4b53-aae8-83b92e370de8/30689160459-500.jpg", "https://musicbrainz.org/release/9929d215-1001-4b53-aae8-83b92e370de8/cover-art"],
  ["1989", "1989", "把纽约天际线铺成一面墙，留住第一张拍立得里的城市。", "https://coverartarchive.org/release/d5cb50d8-8897-4029-b9b3-32806df7e06d/9282848916-500.jpg", "https://musicbrainz.org/release/d5cb50d8-8897-4029-b9b3-32806df7e06d/cover-art"],
  ["reputation", "reputation", "让黑白铅字铺满墙面，给聚光灯下的肖像留出一栏。", "https://coverartarchive.org/release/91e96c04-9ced-4566-b273-b60b9c40ad3e/17610493930-500.jpg", "https://musicbrainz.org/release/91e96c04-9ced-4566-b273-b60b9c40ad3e/cover-art"],
  ["lover", "Lover", "一抹粉蓝色晚霞，从唱片边缘漫到墙上。", "https://coverartarchive.org/release/35be24d2-5090-442c-aad0-581f6f0a2544/37159614433-500.jpg", "https://musicbrainz.org/release/35be24d2-5090-442c-aad0-581f6f0a2544/cover-art"],
  ["folklore", "folklore", "在黑白森林里开一扇天窗，让雾气沿树梢落下来。", "https://coverartarchive.org/release/0ca6db69-0719-4a00-99be-f87ef1cff6cb/26803653721-500.jpg", "https://musicbrainz.org/release/0ca6db69-0719-4a00-99be-f87ef1cff6cb/cover-art"],
  ["evermore", "evermore", "秋林转成琥珀色，格纹织进远处的树影。", "https://coverartarchive.org/release/4e376d35-2492-43eb-80ba-88f36ca59c2d/31907656502-500.jpg", "https://musicbrainz.org/release/4e376d35-2492-43eb-80ba-88f36ca59c2d/cover-art"],
  ["midnights", "Midnights", "在午夜的蓝紫色天际线上，留一盏迟迟不熄的窗灯。", "https://coverartarchive.org/release/225e37e3-2e65-4b12-b3e1-0f7f55b4c7a2/33805198179-500.jpg", "https://musicbrainz.org/release/225e37e3-2e65-4b12-b3e1-0f7f55b4c7a2/cover-art"],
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
        <div class="sleeve"><span aria-hidden="true"></span></div>
        <figcaption><a target="_blank" rel="noreferrer">唱片封面 · Cover Art Archive ↗</a></figcaption>
      </figure>`;
    const pick = room.querySelector('select');
    for (const [id, title] of records) pick.add(new Option(title, id));
    function show() {
      const [id, title, story, image, source] = records[pick.selectedIndex];
      const [name, version] = title.split(' (');
      room.dataset.record = id;
      room.style.setProperty('--record-day', 'url(assets/records/ts-' + id + '.jpg)');
      room.style.setProperty('--record-night', 'url(assets/records/ts-' + id + (id === '1989tv' ? '-night' : '') + '.jpg)');
      room.querySelector('h2').textContent = name;
      room.querySelector('i').textContent = version ? version.slice(0, -1) : 'Taylor Swift';
      room.querySelector('p').textContent = story;
      const sleeve = room.querySelector('.sleeve');
      sleeve.firstElementChild.textContent = name;
      sleeve.querySelector('img')?.remove();
      const img = new Image();
      img.alt = title + ' 专辑封面';
      img.referrerPolicy = 'no-referrer';
      img.hidden = true;
      img.onload = () => { img.hidden = false; };
      img.src = image;
      sleeve.append(img);
      room.querySelector('figcaption a').href = source;
    }
    pick.onchange = show;
    room.querySelectorAll('button').forEach((button, i) => {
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
    if (pick.selectedIndex !== 0) { pick.selectedIndex = 0; pick.onchange(); }
  }
}
