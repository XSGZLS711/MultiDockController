'use strict';
// 一段一段的小动作（待机的几种小剧情、接活前的「！」、摘头盔后甩头发、登场的招呼、退场的屈膝礼）。
// 每段都从放松站姿开始、回到放松站姿结束，游戏里可以按任意顺序接着播。
// 每个动作 = { n: 帧数, f: i => 骨架 }，f 里用 pose({body, arms, expr, props}) 摆姿势（坐标见 life.js）。

const TAU = Math.PI * 2;
const sinP = (i, P, ph = 0) => Math.sin(i * TAU / P + ph);
// 一次眨眼：b 帧开始，半闭、全闭、全闭、半闭
const blinkSeq = (i, list) => { for (const b of list) { const d = i - b; if (d === 0) return 0.5; if (d === 1 || d === 2) return 1; if (d === 3) return 0.35; } return 0; };
// 呼吸：P 帧一口气，上身微微伸缩、肩膀带着手臂往外一点
const breath = (i, P = 90, k = 1) => { const b = sinP(i, P); return { sq: 1 + 0.013 * k * b, y: -0.6 * k * b, arms: [1.5 * k * b, -1.5 * k * b] }; };
const addArms = (a, b) => [(a[0] || 0) + (b[0] || 0), (a[1] || 0) + (b[1] || 0)];
// 头在世界坐标（角色坐标）里的一点
const headW = (sk, x, y) => ap(headXf(sk, 0), x * (sk.head.flip ? -1 : 1), y);
const NOSE = { x: 44, y: -34 };

function makeActs() {
  const A = {};

  // ---- 待机：站着呼吸、重心在两只脚之间慢慢换、偶尔看玩家一眼、眨眼。3 秒一圈，首尾相接 ----
  A.idle_breathe = { n: 90, f: i => {
    const b = breath(i), w = sinP(i, 90), env = track([[0, 0], [14, 1], [76, 1], [90, 0]])(i);
    const gx = track([[0, 0], [22, 0], [27, -2.6, 'o'], [62, -2.6], [67, 0, 'o']])(i);
    return pose({ body: { sq: b.sq, y: b.y + 0.6 * Math.abs(w), x: 2.2 * w, lean: -0.9 * w, hd: { tilt: 2 * env * sinP(i, 90, -0.5), y: 0.5 * env * sinP(i, 90, -0.6) }, arms: addArms(b.arms, [1.2 * w, 1.2 * w]) },
      expr: { blink: blinkSeq(i, [50]), gaze: { x: gx, y: 0.5 * Math.abs(gx) / 2.6 } } });
  } };

  // ---- 看一眼屏幕：眼睛先瞟过去，头再转，身子往屏幕那边靠，歪头「嗯？」、点两下头「嗯嗯」，再转回来冲玩家笑 ----
  A.idle_look = { n: 126, f: i => {
    const b = breath(i, 63), flip = i >= 11 && i < 76;
    const x = track([[0, 0], [8, 0], [20, -3.4, 'back'], [68, -3.4], [84, 0, 'io']])(i);
    const lean = track([[0, 0], [9, 0], [20, -2.8, 'back'], [68, -2.8], [84, 0, 'io']])(i);
    const tilt = track([[0, 0], [22, 0], [30, -8, 'back'], [44, -8], [50, 0, 'o'], [126, 0]])(i);
    const nod = 3 * (hump(i, 50, 53, 53, 56) + hump(i, 57, 60, 60, 64));
    const gaze = { x: i < 11 ? track([[0, 0], [4, 0], [8, -3.6, 'o']])(i) : flip ? (i < 70 ? 1.6 : -3) : track([[76, -2.6], [96, -2.6], [102, 0, 'io']])(i), y: flip ? 0.6 : 0 };
    let mouth = 'smile';
    if (i >= 24 && i < 46) mouth = 'o';
    if (i >= 50 && i < 66) mouth = 'cat';
    const tl = track([[76, 0], [80, 4, 'o'], [92, -3, 'io'], [102, 0, 'io']])(i);
    return pose({ flip, body: { sq: b.sq, y: b.y + nod * 0.3, x, lean, hd: { tilt: tilt + (i >= 76 ? tl : 0) + nod * 1.6, y: nod }, arms: addArms(b.arms, [lean * 0.8, lean * 0.8]) },
      expr: { blink: blinkSeq(i, [38, 108]), gaze, mouth, eyes: i >= 80 && i < 98 ? 'happy' : 'open', blush: i >= 80 && i < 100 ? 0.25 : 0 } });
  } };

  // ---- 哼歌：两拍一摆，踩着拍子轻轻往下一沉，空着的那只脚点脚尖，音符往上飘 ----
  A.idle_hum = { n: 150, f: i => {
    const env = track([[0, 0], [16, 1], [134, 1], [150, 0]])(i), u = i * TAU / 30, sw = Math.sin(u), b = breath(i, 75, 0.6);
    const ht = i - 4;
    const notes = ctx => {
      if (env <= 0.05) return;
      for (let k = 0; k < 3; k++) { const ph = ((ht / 50) + k / 3) % 1; if (ht < k * 16) continue; drawNote(ctx, HIP.x + 118 + ph * 34 + Math.sin(ph * 7 + k) * 8, HIP.y - 150 - ph * 76, 1.7 - ph * 0.3, Math.sin(ph * Math.PI) * env); }
    };
    const beat = Math.floor(i / 15) % 2;
    return pose({ body: { sq: b.sq + 0.012 * env * Math.abs(Math.cos(u)), y: b.y + 2.2 * env * Math.abs(sw), x: 4 * env * sw, lean: -2.2 * env * sw,
        hd: { tilt: 8 * env * Math.sin(u - 0.55), x: 2.4 * env * Math.sin(u - 0.55), y: -1 * env * Math.abs(Math.cos(u - 0.4)) },
        arms: addArms(b.arms, [-4 * env * Math.sin(u - 0.9), -4 * env * Math.sin(u - 0.9)]),
        legs: [{ foot: -14 * env * Math.pow(Math.max(0, -sw), 2) }, { foot: -14 * env * Math.pow(Math.max(0, sw), 2) }] },
      expr: { eyes: env > 0.6 ? 'happy' : 'open', mouth: env > 0.6 ? (beat ? 'tiny' : 'open') : 'smile', blush: 0.3 * env, blink: blinkSeq(i, [6]) }, scene: { over: notes } });
  } };

  // ---- 伸懒腰：先往下一缩，两手举起来踮脚往上伸、打个哈欠，一下子松下来，晃晃肩膀，舒服地笑 ----
  A.idle_stretch = { n: 126, f: i => {
    const aw = track([[0, 0], [6, 0], [24, 1, 'sb'], [57, 1], [70, 0, 'io']])(i);
    const y = track([[0, 0], [7, 2.8, 'io'], [22, -7, 'back'], [58, -7], [65, 3.2, 'i'], [76, 0, 'el']])(i);
    const sq = track([[0, 1], [7, 0.965], [22, 1.045, 'back'], [58, 1.045], [65, 0.955, 'i'], [78, 1, 'el']])(i);
    const lean = track([[0, 0], [7, 1.5], [22, -4.5, 'back'], [58, -4.5], [65, 2, 'i'], [78, 0, 'el']])(i);
    const tilt = track([[0, 0], [7, 2], [22, -11, 'o'], [42, -13], [58, -10], [65, 5, 'i'], [78, 0, 'el']])(i);
    const toe = track([[0, 0], [10, 0], [22, 24, 'back'], [58, 24], [64, 0, 'i']])(i);
    const shake = hump(i, 78, 80, 92, 96), sh = 3 * shake * Math.sin((i - 78) * TAU / 7);
    const wig = 3 * hump(i, 26, 30, 50, 56) * Math.sin((i - 26) * TAU / 16);
    let mouth = 'smile', eyes = 'open', blink = 0, blush = 0;
    if (i >= 16 && i < 66) blink = 1;
    if (i >= 14 && i < 16) blink = 0.5;
    if (i >= 26 && i < 54) { mouth = 'yawn'; blush = 0.35; }
    if (i >= 66 && i < 98) { eyes = 'happy'; mouth = i < 78 ? 'open' : 'cat'; blush = 0.3; }
    if (blink === 0) blink = blinkSeq(i, [110]);
    const tear = ctx => {     // 打哈欠挤出来的一颗小泪花
      if (i < 44 || i >= 64) return; const sk = cur, p = headW(sk, 20, -50), t = (i - 44) / 20;
      ctx.save(); ctx.globalAlpha = Math.sin(t * Math.PI); star4(ctx, p.x - 6, p.y + 2 + t * 3, 7, '#dff4ff'); ctx.restore();
    };
    let cur = null;
    cur = pose({ body: { sq, y, lean: lean + sh, x: sh * 0.4, hd: { tilt: tilt - sh * 1.6 }, legs: [{ toe }, { toe }], arms: [-sh * 1.5, -sh * 1.5] }, aw: [aw, aw],
      arms: [{ x: -108 + wig, y: -192, ang: 140, frame: 10, l1: 58, l2: 42, front: true }, { x: 128 - wig, y: -192, ang: 222, frame: 10, l1: 58, l2: 42 }],
      expr: { eyes, mouth, blink, blush }, scene: { top: tear } });
    return cur;
  } };

  // ---- 冲玩家挥手：眼睛先转过来，小小跳一下，眨一只眼挥手，再放下 ----
  A.idle_wave = { n: 104, f: i => {
    const b = breath(i, 52);
    const gx = track([[0, 0], [3, 0], [7, -3.6, 'o'], [70, -3.6], [78, 0, 'io']])(i);
    const y = track([[0, 0], [6, 0], [9, 2.5], [13, -6, 'o'], [17, 0.5, 'i'], [22, 0, 'el']])(i);
    const sq = track([[0, 1], [6, 1], [9, 0.96], [13, 1.04, 'o'], [17, 0.975, 'i'], [24, 1, 'el']])(i);
    const toe = track([[0, 0], [9, 0], [13, 16, 'o'], [17, 0, 'i']])(i);
    const aw = track([[0, 0], [8, 0], [22, 1, 'sb'], [66, 1], [80, 0, 'io']])(i);
    const wv = Math.sin((i - 19) * Math.PI / 6.5) * hump(i, 17, 22, 62, 68);
    const lean = track([[0, 0], [12, 0], [22, -2.5, 'back'], [66, -2.5], [80, 0]])(i);
    let eyes = 'open', mouth = 'smile', wink = null;
    if (i >= 8 && i < 14) { eyes = 'wide'; mouth = 'o'; }
    if (i >= 14 && i < 66) mouth = 'open';
    if (i >= 28 && i < 52) wink = 'N';
    if (i >= 66 && i < 82) eyes = 'happy';
    const fx = ctx => { const sk = cur, p = headW(sk, -40, -150); sparkleBurst(ctx, p.x, p.y, (i - 12) / 14, 5, 10, 40, 9); };
    let cur = null;
    cur = pose({ body: { sq: b.sq * sq, y: b.y + y, lean: lean + wv * 0.8, hd: { tilt: track([[0, 0], [14, 0], [22, -7, 'back'], [66, -7], [80, 0]])(i) + wv * 1.5 }, legs: [{ toe }, { toe }], arms: b.arms },
      arms: [{ x: -86 + 4 * wv, y: -160, ang: 162 + 24 * wv, frame: 0, w: aw, front: true }, null],
      expr: { eyes, mouth, wink, blush: 0.25 * aw, gaze: { x: gx, y: 0.6 * Math.abs(gx) / 3.6 }, blink: blinkSeq(i, [92]) }, scene: { top: fx } });
    return cur;
  } };

  // ---- 打瞌睡：眼皮一点点耷拉下来，头一点一点往下沉，鼻涕泡一大一小；头猛地一栽，泡泡破了，
  //      一下子惊醒（呆毛弹起来、蹦出感叹号），左右看看有没有人看见，脸红、冒汗、挠挠头 ----
  A.idle_doze = { n: 160, f: i => {
    const b = i < 70 ? breath(i, 70, 1.4) : breath(i - 70, 45, track([[70, 1.4], [140, 1], [158, 0]])(i));
    const lid = i < 44 ? track([[0, 0], [8, 0], [16, 0.32], [24, 0.2], [34, 0.6], [40, 0.45], [44, 1]])(i) : i < 80 ? 1 : i < 82 ? 0.3 : 0;
    const hy = track([[0, 0], [20, 1], [44, 4], [73, 6], [78, 12, 'i'], [81, 13], [85, -3, 'back'], [95, 0, 'el']])(i);
    const tilt = track([[0, 0], [20, 3], [44, 7], [73, 10], [78, 17, 'i'], [81, 18], [85, -7, 'back'], [97, 0, 'el']])(i);
    const lean = track([[0, 0], [44, 1.5], [73, 2.5], [78, 4, 'i'], [81, 4], [85, -2.5, 'back'], [97, 0, 'el']])(i);
    const y = track([[0, 0], [73, 1.5], [79, 3], [83, -7, 'o'], [87, 0.5, 'i'], [92, 0, 'el']])(i);
    const toe = track([[0, 0], [80, 0], [83, 14, 'o'], [87, 0, 'i']])(i);
    const sleepy = clamp((i - 10) / 34, 0, 1) * (i < 80 ? 1 : 0);
    const gx = track([[84, 0], [88, -3.6, 'o'], [95, -3.6], [99, 3, 'o'], [106, 3], [110, 0, 'o']])(i);
    const aw = track([[0, 0], [90, 0], [106, 1, 'sb'], [122, 1], [136, 0, 'io']])(i), sc = Math.sin((i - 103) * TAU / 9) * hump(i, 103, 106, 118, 122);
    let eyes = 'open', mouth = 'smile', blush = 0;
    if (i >= 8 && i < 80) mouth = 'flat';
    if (i >= 48 && i < 80) mouth = 'tiny';
    if (i >= 81 && i < 90) { eyes = 'wide'; mouth = 'o'; }
    if (i >= 90 && i < 128) { mouth = 'wavy'; blush = 0.75 * hump(i, 90, 96, 122, 132); }
    const fx = ctx => {
      const sk = cur;
      // 鼻涕泡：跟着呼吸一大一小，越睡越大
      if (i >= 48 && i < 92) {
        const nz = headW(sk, NOSE.x + 6, NOSE.y + 4), grow = clamp((i - 48) / 26, 0, 1), r = (5 + 13 * grow) * (1 + 0.18 * Math.sin((i - 48) * TAU / 14));
        drawBubble(ctx, nz.x + r * 0.7 * (sk.head.flip ? -1 : 1), nz.y + 2, i < 80 ? r : 17, i < 80 ? 0 : (i - 80) / 12);
      }
      // Z
      if (i >= 30 && i < 80) for (let k = 0; k < 2; k++) { const ph = (((i - 30) / 36) + k * 0.5) % 1, p = headW(sk, 60, -190); drawZ(ctx, p.x + ph * 24 + k * 6, p.y - ph * 40, 1 + ph * 0.6, Math.sin(ph * Math.PI) * clamp((80 - i) / 6, 0, 1)); }
      // 惊醒：感叹号
      { const p = headW(sk, 84, -176), t = i - 81; if (t >= 0 && t < 18) drawBang(ctx, p.x, p.y, EASE.back(clamp(t / 5, 0, 1)), clamp((18 - t) / 5, 0, 1)); }
      // 冒汗
      { const p = headW(sk, -78, -150), t = i - 92; if (t >= 0 && t < 30) drawSweat(ctx, p.x, p.y + t * 0.5, EASE.back(clamp(t / 5, 0, 1)) * 1.1, clamp((30 - t) / 6, 0, 1)); }
    };
    let cur = null;
    cur = pose({ body: { sq: b.sq, y: b.y + y, lean, hd: { y: hy, tilt }, legs: [{ toe }, { toe }], arms: addArms(b.arms, [-5 * sleepy, 5 * sleepy]) },
      // 挠后脑勺
      arms: [sk => { const p = headW(sk, -62 + 4 * sc, -98 - 3 * sc); return { x: p.x - sk.hips.x, y: p.y - sk.hips.y, ang: 205 + 12 * sc, frame: 1, w: aw, front: true }; }, null],
      expr: { eyes, mouth, blush, blink: Math.max(lid, blinkSeq(i, [142])), gaze: { x: gx, y: 0 } }, scene: { top: fx } });
    return cur;
  } };

  // ---- 来活了：「！」一下精神起来，握拳给自己打气 ----
  A.notice = { n: 26, f: i => {
    const y = track([[0, 0], [3, 2.4], [8, -6, 'o'], [12, 0.6, 'i'], [17, 0, 'el']])(i);
    const sq = track([[0, 1], [3, 0.96], [8, 1.05, 'o'], [12, 0.97, 'i'], [18, 1, 'el']])(i);
    const toe = track([[0, 0], [4, 0], [8, 16, 'o'], [12, 0, 'i']])(i);
    const aw = track([[0, 0], [3, 0], [14, 1, 'sb'], [19, 1], [26, 0, 'io']])(i), pump = hump(i, 13, 15, 16, 19);
    const fx = ctx => { const sk = cur, p = headW(sk, 84, -176); drawBang(ctx, p.x, p.y, EASE.back(clamp((i - 4) / 5, 0, 1)), clamp((26 - i) / 6, 0, 1)); };
    let cur = null;
    cur = pose({ body: { sq, y, lean: track([[0, 0], [3, 1.5], [8, -2.5, 'o'], [14, 0, 'el']])(i), hd: { tilt: track([[0, 0], [3, 3], [8, -6, 'o'], [16, 0, 'el']])(i) }, legs: [{ toe }, { toe }] },
      arms: [{ x: -54, y: -102 - 6 * pump, ang: 180, frame: 11, elbow: 'down', curl: 0.45, w: aw, front: true }, null],
      expr: { eyes: i >= 3 && i < 12 ? 'wide' : 'open', mouth: i >= 6 && i < 22 ? 'open' : 'smile', gaze: { x: 0, y: i >= 3 && i < 14 ? -2.5 : 0 }, blink: blinkSeq(i, [0]) }, scene: { top: fx } });
    return cur;
  } };

  // ---- 摘了头盔：甩甩头把压扁的头发抖开，呆毛弹回来，清清爽爽地笑 ----
  A.fluff = { n: 34, f: i => {
    const sh = hump(i, 0, 2, 14, 20) * Math.sin(i * TAU / 7.5);
    const fx = ctx => { const sk = cur, p = headW(sk, 10, -150); sparkleBurst(ctx, p.x, p.y, (i - 18) / 14, 6, 30, 72, 7); };
    let cur = null;
    cur = pose({ body: { lean: sh * 1.5, x: sh * 1.2, y: track([[0, 0], [16, 1], [21, -2, 'o'], [26, 0, 'el']])(i), hd: { tilt: sh * 13, x: sh * 3 }, arms: [sh * 3, sh * 3] },
      expr: { eyes: i < 18 ? 'happy' : 'open', blink: i >= 18 && i < 20 ? 0.5 : 0, mouth: i < 18 ? 'wavy' : i < 30 ? 'open' : 'smile', blush: 0.3 * hump(i, 14, 20, 26, 34) }, scene: { top: fx } });
    return cur;
  } };

  return A;
}
