// WRATH website: hell sky, scroll reveals, boss phases, soundtrack player.
(() => {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;

  // ---------------------------------------------------------------------------
  // Hell sky (low-res canvas, upscaled with pixelated rendering = PS1 look)
  // fire-lit clouds, black eclipse with burning corona, embers, lightning
  // ---------------------------------------------------------------------------
  const hero = document.querySelector('.hero');
  const cv = document.getElementById('sky');
  const cx = cv.getContext('2d');
  const PIX = 3;
  let W = 0, H = 0, clouds = null, embers = [], bolt = null, nextStrike = 2.5, flash = 0, t0 = performance.now();

  // tileable value noise (wraps in x with period `per`)
  function makeNoise(per) {
    const R = new Float32Array(per * 64).map(() => Math.random());
    const at = (x, y) => R[((y % 64) * per) + (((x % per) + per) % per)];
    const s = v => v * v * (3 - 2 * v);
    return (x, y) => {
      const xi = Math.floor(x), yi = Math.floor(y), xf = s(x - xi), yf = s(y - yi);
      const a = at(xi, yi), b = at(xi + 1, yi), c = at(xi, yi + 1), d = at(xi + 1, yi + 1);
      return a + (b - a) * xf + (c - a) * yf + (a - b - c + d) * xf * yf;
    };
  }

  function buildClouds() {
    const cw = W, ch = Math.ceil(H * 0.75);
    const off = document.createElement('canvas'); off.width = cw; off.height = ch;
    const ox = off.getContext('2d'), img = ox.createImageData(cw, ch), d = img.data;
    const octs = [16, 32, 64].map(p => ({ n: makeNoise(p), p }));
    for (let y = 0; y < ch; y++) {
      const fy = y / ch;
      for (let x = 0; x < cw; x++) {
        let v = 0, amp = 0.55;
        for (const o of octs) { v += o.n(x / cw * o.p, y / cw * o.p * 2.2) * amp; amp *= 0.5; }
        v = Math.max(0, (v - 0.42) * 2.4);               // cloud mask
        const lit = 0.25 + fy * 0.9;                     // lit from the fire below
        const i = (y * cw + x) * 4;
        d[i] = Math.min(255, 70 * lit + 150 * v * lit);
        d[i + 1] = Math.min(255, 14 * lit + 48 * v * v * lit);
        d[i + 2] = Math.min(255, 12 * lit + 14 * v);
        d[i + 3] = Math.min(255, 255 * Math.min(1, v) * (0.35 + fy * 0.65));
      }
    }
    ox.putImageData(img, 0, 0);
    return off;
  }

  function resize() {
    W = Math.ceil(cv.clientWidth / PIX); H = Math.ceil(cv.clientHeight / PIX);
    cv.width = W; cv.height = H;
    clouds = buildClouds();
    embers = Array.from({ length: Math.round(W * 0.35) }, () => spawnEmber(true));
  }

  function spawnEmber(anywhere) {
    return {
      x: Math.random() * W, y: anywhere ? Math.random() * H : H + 2,
      v: 4 + Math.random() * 14, sway: Math.random() * 6.28, life: Math.random(),
      hot: Math.random() < 0.25,
    };
  }

  function makeBolt() {
    const pts = [[W * (0.15 + Math.random() * 0.7), -2]];
    const endY = H * (0.45 + Math.random() * 0.3);
    while (pts[pts.length - 1][1] < endY) {
      const [x, y] = pts[pts.length - 1];
      pts.push([x + (Math.random() - 0.5) * 14, y + 4 + Math.random() * 8]);
    }
    const branch = pts.slice(Math.floor(pts.length * 0.35)).slice(0, 6).map(([x, y], k) => [x + k * 5 * (Math.random() < 0.5 ? -1 : 1) * 0.8, y + k * 3]);
    return { pts, branch, life: 1 };
  }

  function draw(now) {
    const t = (now - t0) / 1000, dt = Math.min(0.05, (now - (draw.last || now)) / 1000);
    draw.last = now;

    // base gradient: void above, fire glow at the horizon
    const g = cx.createLinearGradient(0, 0, 0, H);
    g.addColorStop(0, '#040203'); g.addColorStop(0.55, '#14060a'); g.addColorStop(0.85, '#3d0c07'); g.addColorStop(1, '#6a1806');
    cx.fillStyle = g; cx.fillRect(0, 0, W, H);

    // eclipse
    const wide = W > H;
    const ex = wide ? W * 0.76 : W * 0.5, ey = wide ? H * 0.27 : H * 0.115, r = Math.min(W, H) * (wide ? 0.11 : 0.1);
    cx.save(); cx.globalCompositeOperation = 'lighter';
    const fl = 1 + Math.sin(t * 2.3) * 0.03 + Math.sin(t * 7.1) * 0.015;
    const cg = cx.createRadialGradient(ex, ey, r * 0.9, ex, ey, r * 3.2 * fl);
    cg.addColorStop(0, 'rgba(255,170,80,0.95)'); cg.addColorStop(0.12, 'rgba(255,90,20,0.55)');
    cg.addColorStop(0.45, 'rgba(160,20,0,0.18)'); cg.addColorStop(1, 'rgba(0,0,0,0)');
    cx.fillStyle = cg; cx.fillRect(ex - r * 4, ey - r * 4, r * 8, r * 8);
    for (let k = 0; k < 28; k++) {                     // corona rays
      const a = k / 28 * Math.PI * 2 + t * 0.04 + Math.sin(k * 3.7) * 0.2;
      const len = r * (1.5 + 0.7 * Math.abs(Math.sin(k * 12.9 + t * 0.6)));
      const wdt = 0.035 + 0.02 * Math.sin(k * 5.1);
      cx.fillStyle = `rgba(255,${110 + (k % 3) * 30},40,${0.22 + 0.12 * Math.sin(t + k)})`;
      cx.beginPath();
      cx.moveTo(ex + Math.cos(a - wdt) * r, ey + Math.sin(a - wdt) * r);
      cx.lineTo(ex + Math.cos(a) * len, ey + Math.sin(a) * len);
      cx.lineTo(ex + Math.cos(a + wdt) * r, ey + Math.sin(a + wdt) * r);
      cx.fill();
    }
    cx.restore();
    cx.fillStyle = '#030102'; cx.beginPath(); cx.arc(ex, ey, r, 0, Math.PI * 2); cx.fill();
    cx.strokeStyle = 'rgba(255,200,140,0.9)'; cx.lineWidth = 1; cx.stroke();

    // clouds drift across (two copies for the wrap)
    const cy = H - clouds.height, sx = -((t * 2.2) % W);
    cx.globalAlpha = 0.95;
    cx.drawImage(clouds, sx, cy); cx.drawImage(clouds, sx + W, cy);
    cx.globalAlpha = 1;

    // lightning
    if (!reduced) {
      nextStrike -= dt;
      if (nextStrike <= 0) { bolt = makeBolt(); flash = 1; nextStrike = 4 + Math.random() * 6; hero.classList.add('flash'); setTimeout(() => hero.classList.remove('flash'), 120); }
    }
    if (flash > 0) {
      cx.fillStyle = `rgba(255,225,215,${flash * flash * 0.35})`; cx.fillRect(0, 0, W, H);
      flash = Math.max(0, flash - dt * 3.2);
    }
    if (bolt) {
      cx.save(); cx.globalCompositeOperation = 'lighter';
      const a = bolt.life > 0.6 || (bolt.life > 0.3 && bolt.life < 0.45) ? 1 : 0.35;
      for (const [line, wdt] of [[bolt.pts, 2], [bolt.branch, 1]]) {
        cx.strokeStyle = `rgba(255,235,255,${a * bolt.life})`; cx.lineWidth = wdt;
        cx.beginPath(); line.forEach(([x, y], i) => i ? cx.lineTo(x, y) : cx.moveTo(x, y)); cx.stroke();
      }
      cx.restore();
      bolt.life -= dt * 2.4; if (bolt.life <= 0) bolt = null;
    }

    // embers
    cx.save(); cx.globalCompositeOperation = 'lighter';
    for (const e of embers) {
      e.y -= e.v * dt; e.x += Math.sin(t * 1.3 + e.sway) * 6 * dt; e.life += dt * 0.4;
      if (e.y < -2) Object.assign(e, spawnEmber(false));
      const blink = 0.5 + 0.5 * Math.sin(e.life * 9 + e.sway);
      const fade = Math.min(1, e.y / H * 1.6);
      cx.fillStyle = e.hot ? `rgba(255,220,140,${fade * blink})` : `rgba(255,${80 + blink * 60 | 0},20,${fade * (0.4 + blink * 0.6)})`;
      cx.fillRect(e.x | 0, e.y | 0, 1, 1);
    }
    cx.restore();
  }

  let running = false;
  function loop(now) { if (!running) return; draw(now); requestAnimationFrame(loop); }
  resize();
  new ResizeObserver(() => {
    if (Math.ceil(cv.clientWidth / PIX) === W && Math.ceil(cv.clientHeight / PIX) === H) return;
    clearTimeout(resize.t); resize.t = setTimeout(() => { resize(); if (reduced) draw(performance.now()); }, 150);
  }).observe(cv);
  if (reduced) draw(performance.now());
  else new IntersectionObserver(([en]) => {
    if (en.isIntersecting && !running) { running = true; draw.last = 0; requestAnimationFrame(loop); }
    else if (!en.isIntersecting) running = false;
  }).observe(hero);

  // ---------------------------------------------------------------------------
  // Nav background after the hero, reveal on scroll
  // ---------------------------------------------------------------------------
  const nav = document.querySelector('.nav');
  const onScroll = () => nav.classList.toggle('solid', scrollY > innerHeight * 0.6);
  addEventListener('scroll', onScroll, { passive: true }); onScroll();

  const io = new IntersectionObserver(es => es.forEach(e => {
    if (e.isIntersecting) { e.target.classList.add('in'); io.unobserve(e.target); }
  }), { threshold: 0.15 });
  document.querySelectorAll('.reveal').forEach(el => io.observe(el));

  // ---------------------------------------------------------------------------
  // Boss phases
  // ---------------------------------------------------------------------------
  const boss = document.querySelector('.boss');
  boss.querySelectorAll('.phase-tabs button').forEach(btn => btn.addEventListener('click', () => {
    const p = btn.dataset.phase;
    boss.dataset.phase = p;
    boss.querySelectorAll('.phase-tabs button').forEach(b => b.setAttribute('aria-selected', b === btn));
    boss.querySelectorAll('.attacks').forEach(l => { l.hidden = l.dataset.for !== p; });
  }));

  // ---------------------------------------------------------------------------
  // Soundtrack: one track at a time
  // ---------------------------------------------------------------------------
  const audio = new Audio();
  audio.preload = 'none';
  let current = null;
  const fmt = s => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}`;

  document.querySelectorAll('.track').forEach(tr => {
    const bar = tr.querySelector('.bar'), time = tr.querySelector('time');
    tr.dataset.total = time.textContent;
    tr.querySelector('.play').addEventListener('click', () => {
      if (current === tr) { audio.paused ? audio.play() : audio.pause(); return; }
      if (current) stop(current);
      current = tr; audio.src = tr.dataset.src; audio.play();
    });
    bar.addEventListener('click', e => {
      if (current !== tr || !audio.duration) return;
      audio.currentTime = (e.offsetX / bar.clientWidth) * audio.duration;
    });
  });

  function stop(tr) {
    tr.classList.remove('playing');
    tr.querySelector('.bar span').style.width = '0';
    tr.querySelector('time').textContent = tr.dataset.total;
  }
  audio.addEventListener('play', () => current && current.classList.add('playing'));
  audio.addEventListener('pause', () => current && current.classList.remove('playing'));
  audio.addEventListener('ended', () => { if (current) stop(current); current = null; });
  audio.addEventListener('timeupdate', () => {
    if (!current || !audio.duration) return;
    current.querySelector('.bar span').style.width = (audio.currentTime / audio.duration * 100) + '%';
    current.querySelector('time').textContent = fmt(audio.currentTime);
  });
})();
