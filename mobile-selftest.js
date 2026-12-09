// 모바일판 신호 함수가 PC판 · 공개 자료의 실제 프레임과 같은지 시험: node selftest.js
const fs = require('fs');
const html = fs.readFileSync(__dirname + '/index.html', 'utf8');
const js = html.split("'use strict';")[1].split('// ── 블루투스')[0];
const api = new Function(js + '; return {frame, tlv, cat, u16, STATUS, densityFrame, rawToBmp, chunkJob, jobs, dither, parse};')();
const hex = a => Array.from(a, b => b.toString(16).padStart(2, '0')).join(' ');
let fail = 0;
const ok = (n, c, d) => { console.log((c ? 'OK   ' : 'FAIL ') + n + (d ? '  — ' + d : '')); if (!c) fail++; };
ok('상태 요청', hex(api.STATUS) === 'aa 01 00 01 54', hex(api.STATUS));
const head = api.frame(4, api.cat(api.tlv(0x0B, api.u16(5)), api.tlv(0x0C, api.u16(1)), api.tlv(0x0A, api.u16(0x29))));
ok('인쇄 머리(ec)', hex(head) === 'aa 10 00 04 0b 02 00 05 00 0c 02 00 01 00 0a 02 00 29 00 ec', hex(head));
ok('진하기 6', hex(api.densityFrame(6)) === 'aa 05 00 03 02 01 00 06 45', hex(api.densityFrame(6)));
const raw = new Uint8Array(48 * 3); raw.fill(255, 0, 48);
const bmp = api.rawToBmp(384, 3, raw);
ok('BMP 크기 206', bmp.length === 206, bmp.length);
ok('BMP 첫 줄 검정=0', bmp[62] === 0 && bmp[110] === 255);
const j = api.jobs(new Uint8Array(48 * 400), 400);
ok('400줄 = 19프레임', j.length === 1 && j[0].length === 19, j[0].length);
const p = api.parse(j[0][18]);
ok('마지막 프레임 해석', p.cmd === 4 && p.t[0x0C][0] === 19 && p.t[0x0B][0] === 19);
ok('2500줄 = 3묶음', api.jobs(new Uint8Array(48 * 2500), 2500).length === 3);
const g = new Uint8Array(384 * 64).fill(128), d = api.dither(g, 64, true);
let black = 0; for (const b of d) for (let k = 0; k < 8; k++) if (b & (0x80 >> k)) black++;
ok('점 섞기 ≈ 절반', Math.abs(black / (384 * 64) - 0.5) < 0.05, (black / (384 * 64)).toFixed(3));
// PC판(C#)과 같은 바이트인지: 같은 BMP 를 PC판이 만든 것과 비교(PC판 selftest 와 같은 값)
console.log(fail ? fail + ' FAIL' : 'ALL PASS');
process.exit(fail ? 1 : 0);
