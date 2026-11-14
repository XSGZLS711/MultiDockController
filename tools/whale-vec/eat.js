'use strict';
// 吃米团（v7 重做）。整段的想法：像小仓鼠一样双手捧着米团，一小口一小口地咬，鼓着腮帮子嚼。
//   转身（整个人连脚一起转向左边）→ 双手在胸前张开准备接，磁盘在两手之间亮起来、转几圈，一闪变成米团落进手里，
//   两只手一合捧住 → 抱到胸口开心地扭一扭 → 闭眼点头「我开动了」→
//   第一口：举到嘴边张小口咬下去，掉几粒米，抱回胸口鼓着腮帮子嚼，咽下去眼睛一亮「好吃！」浑身一抖 →
//   第二口：嚼的时候左右晃、身后翘起一只脚 →
//   最后一口：剩下那块整个塞进嘴里，两只手捂着鼓鼓的脸颊幸福地晃，冒爱心 → 咽下去，双手合十鞠个躬「谢谢款待」→ 放下手转回来。
// 手（v9）：照着真人双手拿饭团的样子——两只手从两侧包住米团下半截（海苔那一段），四根手指并拢搭在米团朝外的这一面、指尖朝着对面那只手，
// 拇指在米团背面看不见，米饭尖从两手上面露出来。用原版 1 号手型（手背朝外、能看见指缝的平手），捂脸颊和合十也是它，中间不用换手型。
// 等磁盘变米团的时候两只手张开（0 号手型）拢在磁盘两边，米团一出来就合上去包住。
// 米团画在远侧那只手的小臂前面（'prehand'），两只手都压在米团上面。
// 坐标都是翻面之前的（她脸朝右，x 正方向是她的前方），相对胯。

function makeEat() {
  const S = 1.15;                         // 米团大小
  const TOP = [25, 15, 4];                // 咬过 k 口以后米团剩下的最高点（米团坐标，未乘 S）
  const FLIP = 2, RISE = [4, 14], POP = 22, CATCH = 25, JOY = [28, 46], BOW = [47, 60];
  const BITE = [70, 124, 172], OISHII = [98, 112], CHEEK = [174, 184], GULP = 210;
  const GASSHO = [218, 228], BOW2 = [229, 243], RELAX = [245, 257], N = 262;
  const CHEST = { x: 36, y: -82, th: 0.03 }, READY_AT = { x: 38, y: -78, th: 0 };
  const XF = { x: HIP.x, y: 0, sx: -1, sy: 1 };
  const turned = i => i >= FLIP && i < N - 4;
  const bump = (i, a, b, c, d) => hump(i, a, b, c, d);
  const ramp01 = (i, a, b) => clamp((i - a) / (b - a), 0, 1);

  // ---- 嚼：10 帧一下（嘴一张一合、腮帮子一鼓一松、头一点） ----
  const CHEW = [[BITE[0] + 3, OISHII[0] - 4], [BITE[1] + 3, BITE[2] - 14], [BITE[2] + 3, GULP]];
  const chewW = i => { let w = 0; for (const [a, b] of CHEW) w = Math.max(w, bump(i, a, a + 2, b - 2, b)); return w; };
  const chewPh = i => { for (const [a, b] of CHEW) if (i >= a && i < b) return (i - a) * TAU / 10; return 0; };
  // 腮帮子：咬下去那一下鼓起来，嚼的时候一鼓一松，咽下去瘪回去
  const puffOf = i => {
    let p = 0;
    CHEW.forEach(([a, b], k) => { p = Math.max(p, track([[a - 4, 0], [a - 1, k === 2 ? 1.15 : 1, 'o'], [b - 3, k === 2 ? 0.9 : 0.75], [b + 2, 0, 'io']])(i)); });
    return p * (1 - 0.16 * chewW(i) * (0.5 - 0.5 * Math.cos(chewPh(i))));
  };

  // ---- 身体和头每一帧的动作 ----
  const body = i => {
    const br = breath(i, 90, 0.8);
    let x = 0, y = br.y, sq = br.sq, lean = 0, hx = 0, hy = 0, tilt = 0, legs = [{}, {}];
    // 转身：先微微一蹲，轻轻一跳翻过去；结尾再翻回来
    for (const t of [FLIP, N - 4]) { y += [1.2, 2.2, -3, -1.4, 0.4][i - t + 2] || 0; sq *= [0.97, 0.95, 1.05, 1.02, 1][i - t + 2] || 1; }
    // 看着磁盘：头微微低下去、往前凑
    const look = bump(i, 6, 12, POP, POP + 4); hx += 1.5 * look; tilt += 4 * look;
    // 接住：手往下一沉，肩膀跟着缩一下，又弹起来
    const cat = bump(i, CATCH, CATCH + 2, CATCH + 2, CATCH + 6); y += 1.6 * cat; sq *= 1 - 0.015 * cat;
    // 抱到胸口开心地扭一扭：左右晃两下，肩膀耸起来
    const jw = bump(i, JOY[0], JOY[0] + 4, JOY[1] - 5, JOY[1]), ju = (i - JOY[0]) * TAU / 9;
    x += 2.6 * jw * Math.sin(ju); lean -= 1.4 * jw * Math.sin(ju); tilt += 5 * jw * Math.sin(ju - 0.6); y -= 1.6 * jw * Math.abs(Math.cos(ju)); hy -= 1.2 * jw;
    // 「我开动了」：闭眼点头，上身跟着往前一点
    const bw = bump(i, BOW[0], BOW[0] + 5, BOW[1] - 6, BOW[1]); lean += 3 * bw; tilt += 9 * bw; hy += 2 * bw;
    // 每一口：头往前凑过去咬，咬住以后往回一扯，再回来
    BITE.forEach(b => {
      const ln = bump(i, b - 9, b - 2, b, b + 7); hx += 3.4 * ln; hy += 2.4 * ln; tilt += 6 * ln; lean += 1.2 * ln;
      const yank = bump(i, b, b + 1, b + 2, b + 5); hx -= 1.6 * yank; tilt -= 3 * yank;
    });
    // 嚼：一下一下轻轻点头
    const cw = chewW(i), cp = chewPh(i); hy += 1.3 * cw * (0.5 - 0.5 * Math.cos(cp)); tilt += 1.4 * cw * Math.sin(cp);
    // 咽下去：头轻轻一抬
    for (const g of [OISHII[0] - 4, BITE[2] - 14, GULP]) { const gp = bump(i, g, g + 3, g + 4, g + 8); hy -= 2.2 * gp; tilt -= 5 * gp; }
    // 「好吃！」：眼睛一亮，浑身一抖（快速左右抖几下，越抖越小）
    const sh = bump(i, OISHII[0], OISHII[0] + 1, OISHII[0] + 6, OISHII[0] + 12) * Math.sin((i - OISHII[0]) * Math.PI / 1.5);
    x += 1.3 * sh; tilt += 2 * sh; y -= 1.4 * bump(i, OISHII[0], OISHII[0] + 3, OISHII[1] - 6, OISHII[1]);
    // 第二口嚼的时候：左右晃，身后翘起一只脚
    const sw2 = bump(i, BITE[1] + 4, BITE[1] + 10, BITE[2] - 20, BITE[2] - 13), u2 = (i - BITE[1] - 4) * TAU / 26;
    x += 3 * sw2 * Math.sin(u2); lean -= 1.8 * sw2 * Math.sin(u2); tilt += 3 * sw2 * Math.sin(u2 - 0.5);
    const kk = bump(i, BITE[1] + 8, BITE[1] + 14, BITE[2] - 19, BITE[2] - 13), wig = kk * Math.sin((i - BITE[1] - 8) * TAU / 13);
    legs[0] = { x: -15 * kk + 2 * wig, y: -25 * kk - 2 * wig, foot: 32 * kk + 6 * wig };
    // 最后一口：捂着脸颊幸福地左右晃
    const sw3 = bump(i, CHEEK[0] + 4, CHEEK[1] + 4, GULP - 6, GULP + 2), u3 = (i - CHEEK[0] - 4) * TAU / 32;
    x += 2.4 * sw3 * Math.sin(u3); lean -= 1.6 * sw3 * Math.sin(u3); tilt += 7 * sw3 * Math.sin(u3 - 0.4); hy -= 0.8 * sw3 * Math.abs(Math.sin(u3));
    legs[1] = { toe: 10 * sw3 * Math.max(0, Math.sin(u3)) }; legs[0] = Object.assign(legs[0], sw3 > 0 ? { toe: 10 * sw3 * Math.max(0, -Math.sin(u3)) } : {});
    // 「谢谢款待」：合十鞠一躬
    const b2 = bump(i, BOW2[0], BOW2[0] + 6, BOW2[1] - 5, BOW2[1]); lean += 5 * b2; tilt += 9 * b2; hy += 2.5 * b2; y += 1.5 * b2;
    return { x, y, sq, lean, hd: { x: hx, y: hy, tilt }, legs, arms: br.arms };
  };
  // 胸前的一点（相对胯）跟着上身转动和伸缩
  const torso = (p, b) => { const t = b.lean * Math.PI / 180, c = Math.cos(t), s = Math.sin(t), q = { x: p.x / Math.sqrt(b.sq), y: p.y * b.sq }; return { x: q.x * c - q.y * s, y: q.x * s + q.y * c, th: (p.th || 0) + t }; };
  const bare = i => pose({ front: turned(i), xf: turned(i) ? XF : null, body: body(i) });
  const mouthAt = i => headPt(bare(i), MOUTH.x, MOUTH.y);
  // 第 k 口：米团剩下的最高点送到嘴唇下面一点
  const biteAt = (i, k) => { const m = mouthAt(i), d = TOP[k] * S, th = -0.22; return { x: m.x - 2 - d * Math.sin(th), y: m.y + 4 + d * Math.cos(th), th }; };

  // ---- 米团（手）的位置：几个关键位置，用弹簧去追（举起来、放回去都有一点惯性） ----
  const K = [[0, () => READY_AT], [CATCH, () => ({ x: READY_AT.x, y: READY_AT.y + 5, th: 0 })], [CATCH + 2, () => CHEST]];
  BITE.forEach((b, k) => { K.push([b - 11, i => biteAt(i, k)]); if (k < 2) K.push([b + 1, i => { const p = biteAt(i, k); return { x: p.x - 1, y: p.y + 5, th: p.th + 0.06 }; }], [b + 3, () => CHEST]); });
  K.push([OISHII[0], () => ({ x: 38, y: -88, th: 0 })], [OISHII[1] - 2, () => CHEST]);
  K.sort((a, b) => a[0] - b[0]);
  const BALL = []; {
    let cur = null, v = { x: 0, y: 0, th: 0 }, ki = 0;
    for (let i = 0; i < N; i++) {
      while (ki + 1 < K.length && K[ki + 1][0] <= i) ki++;
      const b = body(i), T = K[ki][1](i);
      // 胸前的位置跟着上身动；嘴边的位置已经是算好的
      const isBite = BITE.some((bb, k) => i >= bb - 11 && i < bb + 3);
      const tg = isBite ? T : torso(T, b);
      if (!cur) cur = Object.assign({}, tg);
      const kk = 560, cd = 2 * 0.8 * Math.sqrt(kk);
      for (let sub = 0; sub < 4; sub++) for (const c of ['x', 'y', 'th']) { v[c] += (kk * (tg[c] - cur[c]) - cd * v[c]) / 120; cur[c] += v[c] / 120; }
      BALL.push(Object.assign({}, cur));
    }
  }

  // ---- 手臂 ----
  // 手腕位置写在米团坐标里（x 是离米团中线多远，y 往下），ang 是手指方向（±90 水平朝里，±180 朝上）。
  // 近侧那条胳膊用正常长度，手肘在外下方，小臂斜着伸上来，手顺着小臂搭上米团。
  // 远侧那条胳膊的肩膀被米团挡着，手又在肩膀外面很远：按正常长度算，手肘会落在手腕里侧，小臂从身体中间斜出去、手再折回来，手腕就折成了发夹弯。
  // 所以抱在胸口时把上臂画长、小臂画短（手肘落到手的外下方，露出来的那截胳膊和近侧对称）；
  // 举到嘴边时肩膀露出来了，换回正常长度，手腕放低一点、手指更朝上（小臂是竖着上来的）。中间按举起的高度过渡。
  const NEAR = { x: 33, y: 19, ang: 118, l1: 54, l2: 38 };
  const FAR_CHEST = { x: 34, y: 19, ang: 126, l1: 62, l2: 28 }, FAR_MOUTH = { x: 30, y: 24, ang: 150, l1: 50, l2: 36 };
  // 等着接：两只手张开，拢在磁盘两边
  const OPEN = { x: 38, y: 21, ang: 152 };
  const mix = (p, q, u) => { const r = {}; for (const k in p) r[k] = lerp(p[k], q[k] == null ? p[k] : q[k], u); return r; };
  // j = 第几帧（取那一帧的米团位置和身体），spread = 0 包着 .. 1 张开等着接
  const holdArms = (j, spread) => {
    const c = BALL[j], cs = Math.cos(c.th), sn = Math.sin(c.th);
    const up = EASE.io(clamp((torso(CHEST, body(j)).y - 1 - c.y) / 19, 0, 1));    // 举起来多少：0 胸口 .. 1 嘴边
    return [NEAR, mix(FAR_CHEST, FAR_MOUTH, up)].map((g, k) => {
      const h = mix(g, OPEN, spread), lx = (k ? 1 : -1) * h.x * S, ly = h.y * S;
      const t = { x: c.x + lx * cs - ly * sn, y: c.y + lx * sn + ly * cs, ang: (k ? h.ang : -h.ang) + c.th * 57.3, frame: spread > 0.5 ? 0 : 1, l1: h.l1, l2: h.l2 };
      if (k) { t.bend = 1; t.fold = true; }
      return t;
    });
  };
  // 捂脸颊：手心贴着脸颊下半截，上臂朝着镜头画短，小臂竖起来
  const cheekArms = sk => [Object.assign(headPt(sk, -24, 0), { ang: 200, frame: 1, l1: 22, l2: 34, front: true }), Object.assign(headPt(sk, 62, -6), { ang: 160, frame: 1, l1: 26, l2: 34 })];
  // 合十：两只手掌贴在一起立在胸前
  const gasshoArms = b => { const p = torso({ x: 31, y: -77 }, b), q = torso({ x: 33.5, y: -77 }, b), a = b.lean;
    return [{ x: p.x, y: p.y, ang: 180 + a, frame: 1, elbow: 'down', l1: 50, l2: 34 }, { x: q.x, y: q.y, ang: 180 + a, frame: 1, elbow: 'down', l1: 46, l2: 32 }]; };

  // ---- 小道具 ----
  // 咬下去掉几粒米：从咬口那儿往前下方掉下去
  const crumbs = (ctx, sk, i) => {
    for (const [k, b] of BITE.entries()) {
      const t = i - b; if (t < 0 || t > 9) continue;
      const m = headPt(sk, MOUTH.x, MOUTH.y);
      for (let g = 0; g < 3; g++) {
        const vx = 0.6 + rnd(b * 3 + g) * 2.2, vy = -1.4 + rnd(b * 5 + g) * 1.2, x = sk.hips.x + m.x + 2 + g * 3 + vx * t, y = sk.hips.y + m.y + 9 + vy * t + 0.55 * t * t;
        ctx.save(); ctx.globalAlpha = clamp((9 - t) / 3, 0, 1); ctx.translate(x, y); ctx.rotate(g * 1.3 + t * 0.5);
        ctx.beginPath(); ctx.ellipse(0, 0, 2.7, 1.7, 0, 0, TAU); ctx.fillStyle = '#ffffff'; ctx.fill(); ctx.lineWidth = 1.3; ctx.strokeStyle = C.ink; ctx.stroke();
        ctx.restore();
      }
    }
  };
  const ballProp = (i, sk, c) => ({ layer: 'prehand', arm: 1, draw: ctx => {
    const bites = i >= BITE[1] ? 2 : i >= BITE[0] ? 1 : 0;
    // 出现：一闪弹出来（略大一下再落回）；最后一口：整块往嘴里一塞，缩没了
    let s = S * (i < POP + 6 ? lerp(0.55, 1, EASE.back(ramp01(i, POP, POP + 6))) : 1), ax = 0, ay = 0;
    if (i >= BITE[2] - 2) { const t = ramp01(i, BITE[2] - 2, BITE[2] + 1); s *= 1 - t; ay = -TOP[2]; }
    glow(ctx, sk.hips.x + c.x, sk.hips.y + c.y - 4, i);
    ctx.save(); ctx.translate(sk.hips.x + c.x, sk.hips.y + c.y); ctx.rotate(c.th);
    ctx.translate(0, ay * S); ctx.scale(s / S, s / S); ctx.translate(0, -ay * S);
    ctx.save(); ctx.scale(-1, 1); drawRiceBall(ctx, bites, S); ctx.restore();
    ctx.restore();
  } });
  const diskProp = (i, sk, c) => ({ layer: 'prehand', arm: 1, draw: ctx => {
    // 磁盘：从一点光长出来，浮在两手之间，越转越快
    const app = EASE.back(ramp01(i, 7, 13)), ph = i < 14 ? 0 : 0.18 * Math.pow(i - 14, 1.7), bob = Math.sin(i / 3) * 1.4;
    ctx.save(); ctx.translate(sk.hips.x + c.x, sk.hips.y + c.y - 4 + bob); ctx.scale(Math.cos(ph) * 0.85 + Math.sign(Math.cos(ph) || 1) * 0.15, 1);
    drawDisk(ctx, 1.15 * app, 1 + 0.8 * ramp01(i, 14, POP)); ctx.restore();
  } });
  // 变身那一下：米团后面一团白光很快散开（画在米团后面，不糊住手），外面一圈小星星
  const glow = (ctx, x, y, i) => {
    const t = (i - POP + 1) / 6; if (t <= 0 || t >= 1) return;
    ctx.save(); ctx.globalAlpha = 1 - t;
    const r = 22 + 30 * EASE.o(t), g = ctx.createRadialGradient(x, y, 0, x, y, r); g.addColorStop(0, 'rgba(255,255,255,0.95)'); g.addColorStop(0.5, 'rgba(190,240,255,0.5)'); g.addColorStop(1, 'rgba(120,200,255,0)');
    ctx.beginPath(); ctx.arc(x, y, r, 0, TAU); ctx.fillStyle = g; ctx.fill();
    ctx.restore();
  };
  const flash = (ctx, sk, c, i) => sparkleBurst(ctx, sk.hips.x + c.x, sk.hips.y + c.y - 6, (i - POP + 1) / 9, 6, 22, 60, 9, 0.3);

  const f = i => {
    const b = body(i), c = BALL[i];
    const sk = pose({ front: turned(i) && i >= RISE[0] + 3 && i < RELAX[1] - 4, xf: turned(i) ? XF : null, body: b });
    // 手臂
    const hold = holdArms(i, 1 - EASE.io(ramp01(i, POP, CATCH + 1)));
    if (i < CHEEK[0]) {
      const w = EASE.sb(ramp01(i, RISE[0], RISE[1]));
      hold.forEach((t, k) => armPose(sk, k, t, w));
    } else if (i < GASSHO[0]) {
      // 最后一口塞进去以后：空着的两只手从嘴边移到脸颊上
      const last = holdArms(Math.min(i, BITE[2] + 1), 0), w = EASE.sb(ramp01(i, CHEEK[0], CHEEK[1]));
      last.forEach((t, k) => armPose(sk, k, t, 1));
      cheekArms(sk).forEach((t, k) => armPose(sk, k, t, w));
    } else {
      const w = 1 - EASE.io(ramp01(i, RELAX[0], RELAX[1]));
      if (i < GASSHO[1]) cheekArms(sk).forEach((t, k) => armPose(sk, k, t, 1));
      gasshoArms(b).forEach((t, k) => armPose(sk, k, t, i < GASSHO[1] ? EASE.io(ramp01(i, GASSHO[0], GASSHO[1])) : w));
    }
    // 表情
    let eyes = 'open', mouth = 'smile', blush = 0.15, blink = 0, gaze = null, shine = 0;
    if (i >= 6 && i < POP) { eyes = 'wide'; mouth = 'o'; gaze = { x: 1.6, y: 3 }; }
    if (i >= POP && i < JOY[0]) { eyes = 'wide'; mouth = 'open'; shine = 1; gaze = { x: 1.2, y: 2.4 }; blush = 0.4; }
    if (i >= JOY[0] && i < BOW[0]) { eyes = 'happy'; mouth = 'open'; blush = 0.6; }
    if (i >= BOW[0] && i < BOW[1]) { eyes = 'happy'; mouth = 'smile'; blush = 0.5; }
    BITE.forEach((bb, k) => {
      if (i >= bb - 11 && i < bb - 2) { eyes = 'open'; gaze = { x: 1.4, y: 3.2 }; blush = 0.4; mouth = i >= bb - 5 ? 'ah' : 'smile'; }
      if (i >= bb - 2 && i < bb) { eyes = 'happy'; mouth = 'ah'; blush = 0.5; }
      if (i >= bb && i < bb + 3) { eyes = 'happy'; mouth = 'chew1'; blush = 0.6; }
    });
    const cw = chewW(i);
    if (cw > 0 || (puffOf(i) > 0.3 && !BITE.some(bb => i >= bb - 11 && i < bb))) { eyes = 'happy'; mouth = Math.cos(chewPh(i)) > 0 ? 'chew1' : 'chew2'; blush = i >= BITE[2] ? 1 : 0.75; }
    for (const g of [OISHII[0] - 4, BITE[2] - 14, GULP]) if (i >= g && i < g + 4) { eyes = 'open'; mouth = 'chew1'; blink = i === g + 1 || i === g + 2 ? 1 : 0.5; }
    if (i >= OISHII[0] && i < OISHII[1]) { eyes = 'wide'; mouth = 'open'; shine = 1; blush = 0.9; }
    if (i >= GULP + 4 && i < GASSHO[0] + 4) { eyes = 'happy'; mouth = 'open'; blush = 0.8; }
    if (i >= GASSHO[0] + 4 && i < RELAX[0] + 2) { eyes = 'happy'; mouth = 'smile'; blush = 0.6; }
    if (i >= RELAX[0] + 2) { blush = 0.3; blink = blinkSeq(i, [RELAX[0] + 6]); }
    // 腮帮子：嚼的时候两边轮流鼓（饭在嘴里换边）
    const pf = puffOf(i), ps = chewW(i) * Math.sin(chewPh(i) * 0.5);
    sk.expr = { eyes, mouth, blush, blink, gaze, shine, puff: pf > 0 ? { n: pf * (1 + 0.25 * ps), f: pf * (1 - 0.25 * ps) } : 0 };
    // 道具
    const props = [];
    if (i >= 7 && i < POP) props.push(diskProp(i, sk, c));
    if (i >= POP && i < BITE[2] + 1) props.push(ballProp(i, sk, c));
    props.push({ layer: 'top', draw: ctx => {
      flash(ctx, sk, c, i);
      crumbs(ctx, sk, i);
      // 接住以后米团旁边冒两颗小星星
      sparkleBurst(ctx, sk.hips.x + c.x, sk.hips.y + c.y - 10, (i - JOY[0] - 2) / 14, 4, 30, 50, 7, 0.9);
      // 「好吃！」：头旁边一闪一闪
      if (i >= OISHII[0] && i < OISHII[1] + 4) {
        const t = (i - OISHII[0]) / 16; ctx.save(); ctx.globalAlpha = Math.sin(t * Math.PI);
        for (const [dx, dy, r, ph] of [[96, -214, 12, 0], [-84, -200, 9, 1.3], [88, -150, 7, 2.1], [-70, -150, 6, 0.6]]) star4(ctx, sk.hips.x + dx, sk.hips.y + dy - t * 12, r * (0.8 + 0.25 * Math.sin(i * 0.9 + ph)), '#fff6a8');
        ctx.restore();
      }
      // 最后一口嚼着：冒爱心
      const hb = CHEEK[0] + 8;
      if (i >= hb && i < GULP + 10) for (let k = 0; k < 3; k++) { const t = (i - hb - k * 9) / 22; if (t <= 0 || t >= 1) continue; drawHeart(ctx, sk.hips.x + [98, 122, 74][k] + Math.sin(t * 6 + k) * 5, sk.hips.y - 218 - t * 46 - k * 6, 0.8 + 0.35 * EASE.back(clamp(t * 3, 0, 1)), Math.sin(t * Math.PI)); }
      // 谢谢款待：一颗大一点的爱心
      if (i >= BOW2[0] && i < RELAX[0] + 6) { const t = (i - BOW2[0]) / (RELAX[0] + 6 - BOW2[0]); drawHeart(ctx, sk.hips.x + 122, sk.hips.y - 212 - 22 * t, 1.1 * EASE.back(clamp(t * 4, 0, 1)), Math.min(1, (1 - t) * 3)); }
    } });
    sk.props = props;
    return sk;
  };
  return { n: N, f };
}
