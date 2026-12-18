import React, { useEffect, useMemo, useRef, useState } from 'react';
import { useMotionValue } from 'framer-motion';
import { DAYLIGHT_THEME, DEFAULT_THEME } from '../../src/services/baseThemes';
import { getVisualizerRegistryEntry } from '../../src/components/visualizer/registry';
import { DEFAULT_LUMIERE_TUNING, DEFAULT_PENDOLO_TUNING, DEFAULT_SONNET_TUNING, type Line, type LumiereRenderQuality, type Theme } from '../../src/types';
import type { ProbeDefinition } from './definition';

// dev/probes/visualizerMemory.probe.tsx

/**
 * 单个 visualizer 的长跑内存/性能台架。
 *
 * 存在的理由：visualizer 的内存可能来自 JS 堆之外的 canvas backing store、合成层和 GPU
 * 资源，单测和 jsdom 无法覆盖这些路径。这个探针只挂一个 visualizer，用加速时间轴喂它
 * 合成歌词，配合 `npm run manual:visualizer-memory` 采样 Chromium 各进程的工作集，可用于
 * 横向对比不同 visualizer，或者 A/B 同一个 visualizer 改动前后的稳态占用。
 *
 * 用法见文件末尾的 description，或直接 `?probe=visualizerMemory&vis=<mode>`。
 */

const WORDS = ['echo', 'lantern', 'drift', 'harbour', 'salt', 'quiet', 'ember', 'tide', 'glass', 'shore'];

/** 每行 3 秒、逐字计时的合成歌词，长度足够让窗口化的行布局反复进出。 */
const buildLines = (count: number): Line[] => {
    const lines: Line[] = [];
    for (let index = 0; index < count; index += 1) {
        const start = index * SECONDS_PER_LINE;
        const wordCount = 5 + (index % 5);
        const words = Array.from({ length: wordCount }, (_, offset) => ({
            text: WORDS[(index + offset) % WORDS.length]!,
            startTime: start + (offset * SECONDS_PER_LINE) / wordCount,
            endTime: start + ((offset + 1) * SECONDS_PER_LINE) / wordCount,
        }));
        lines.push({
            id: `line-${index}`,
            words,
            startTime: start,
            endTime: start + SECONDS_PER_LINE - 0.1,
            fullText: words.map(word => word.text).join(' '),
            translation: `译文 ${index} ${words.slice(0, 3).map(word => word.text).join('')}`,
            isChorus: index % 4 === 0,
        });
    }
    return lines;
};

const SECONDS_PER_LINE = 3;

/** 中文长短句（2–32 字，含逗号与中英混排），测竖排 / 横排的折行与缩字。 */
const CJK_LINES = [
    '迷失在无边际这幽深的森林',
    '风吹过',
    '我们慢慢走回去，星河与风一起落在很远很远的地方',
    '光落在晨雾里',
    '你说夜色会把所有的名字都轻轻藏起来',
    '晚安',
    '在城市尽头等一场迟到的雨',
    '把回忆折成纸船放进河流',
    '轻轻唱 hello again 在无人的街角',
    '我听见远方的海潮一遍一遍拍打着沉默的礁石和那座早已熄灭多年的灯塔',
];

/** 与 buildLines 同样的节奏，但歌词是 CJK_LINES 循环、逐字计时（分词交给 Intl.Segmenter）。 */
const buildCjkLines = (count: number): Line[] => Array.from({ length: count }, (_, index) => {
    const start = index * SECONDS_PER_LINE;
    const fullText = CJK_LINES[index % CJK_LINES.length]!;
    const chars = Array.from(fullText);
    const step = (SECONDS_PER_LINE - 0.2) / chars.length;
    return {
        id: `line-${index}`,
        words: chars.map((text, offset) => ({ text, startTime: start + offset * step, endTime: start + (offset + 1) * step })),
        startTime: start,
        endTime: start + SECONDS_PER_LINE - 0.1,
        fullText,
        translation: `translation ${index}`,
        isChorus: index % 4 === 0,
    };
});

const LONG_SONG_WORDS = ['hello', 'again', 'midnight', 'river', 'we', 'were', 'young', 'under', 'neon', 'rain', 'hold', 'on'];
/** 长歌的段落长度（行数）循环。 */
const LONG_SONG_PARAGRAPHS = [4, 6, 8, 5, 6, 7];

/**
 * 长歌：80 行、约 5 分钟，中文长短句与英文行 2:1 混排，行长 2.4–4.2 秒，4–8 行一个段落、段落之间空 3 秒，
 * 前奏 6 秒，隔一个段落标一次副歌。测整首编成一个单元（轨迹过渡）时的构建耗时与内存。
 */
const buildLongSong = (): Line[] => {
    const lines: Line[] = [];
    let time = 6;
    let paragraph = 0;
    let inParagraph = 0;
    for (let index = 0; index < 80; index += 1) {
        const duration = 2.4 + (((index * 7) % 10) / 10) * 1.8;
        const latin = index % 3 === 2;
        const tokens = latin
            ? Array.from({ length: 4 + (index % 4) }, (_, offset) => LONG_SONG_WORDS[(index + offset) % LONG_SONG_WORDS.length]!)
            : Array.from(CJK_LINES[index % CJK_LINES.length]!);
        const step = (duration - 0.1) / tokens.length;
        const words = tokens.map((text, offset) => ({
            text: latin && offset < tokens.length - 1 ? `${text} ` : text,
            startTime: time + offset * step,
            endTime: time + (offset + 1) * step,
        }));
        lines.push({
            id: `line-${index}`,
            words,
            startTime: time,
            endTime: time + duration,
            fullText: words.map(word => word.text).join(''),
            translation: `translation ${index}`,
            isChorus: paragraph % 2 === 1,
        });
        time += duration + 0.15;
        inParagraph += 1;
        if (inParagraph >= LONG_SONG_PARAGRAPHS[paragraph % LONG_SONG_PARAGRAPHS.length]!) {
            paragraph += 1;
            inParagraph = 0;
            time += 3;
        }
    }
    return lines;
};

const COVER_URL = `data:image/svg+xml;utf8,${encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" width="600" height="600">'
    + '<rect width="600" height="600" fill="#2563eb"/>'
    + '<circle cx="300" cy="300" r="180" fill="#f97316"/>'
    + '</svg>',
)}`;

const params = new URLSearchParams(window.location.search);
const MODE = params.get('vis') ?? 'pendolo';
/** 时间轴倍速。8x 意味着每 0.375 秒过一行，几分钟就能跑完一整首歌的行切换量。 */
const SPEED = Number(params.get('speed') ?? '8');
/** 中文长短句歌词（默认是拉丁合成词）。 */
const CJK = params.get('cjk') === '1';
/** 长歌（80 行、约 5 分钟、中英混排、有段落空隙，见 buildLongSong）；给了它 lines= 与 cjk= 不起作用。 */
const LONG_SONG = params.get('long') === '1';
const REAL = params.get('real') === '1';
const REAL_LINES: Line[] = [{"id": "real-0", "words": [{"text": "心", "startTime": 13.93, "endTime": 14.61}, {"text": "の", "startTime": 14.61, "endTime": 14.78}, {"text": "中", "startTime": 14.78, "endTime": 16.41}, {"text": "た", "startTime": 16.41, "endTime": 16.79}, {"text": "く", "startTime": 16.79, "endTime": 16.97}, {"text": "さ", "startTime": 16.97, "endTime": 17.43}, {"text": "ん", "startTime": 17.43, "endTime": 17.62}, {"text": "の", "startTime": 17.62, "endTime": 20.19}, {"text": "思", "startTime": 20.19, "endTime": 20.64}, {"text": "い", "startTime": 20.64, "endTime": 20.86}, {"text": "出", "startTime": 20.86, "endTime": 21.05}, {"text": "た", "startTime": 21.05, "endTime": 21.22}, {"text": "ち", "startTime": 21.22, "endTime": 21.49}, {"text": "が", "startTime": 21.49, "endTime": 22.4}, {"text": "輝", "startTime": 22.4, "endTime": 23.54}, {"text": "い", "startTime": 23.54, "endTime": 23.92}, {"text": "て", "startTime": 23.92, "endTime": 24.14}, {"text": "る", "startTime": 24.14, "endTime": 26.2}], "startTime": 13.93, "endTime": 26.2, "fullText": "心の中たくさんの思い出たちが輝いてる", "translation": "在我的心中，有许多回忆在闪耀", "isChorus": false}, {"id": "real-1", "words": [{"text": "手", "startTime": 26.89, "endTime": 27.15}, {"text": "を", "startTime": 27.15, "endTime": 27.33}, {"text": "伸", "startTime": 27.33, "endTime": 27.55}, {"text": "ば", "startTime": 27.55, "endTime": 27.7}, {"text": "せ", "startTime": 27.7, "endTime": 27.95}, {"text": "ば", "startTime": 27.95, "endTime": 29.05}, {"text": "触", "startTime": 29.05, "endTime": 29.31}, {"text": "れ", "startTime": 29.31, "endTime": 29.41}, {"text": "ら", "startTime": 29.41, "endTime": 29.73}, {"text": "れ", "startTime": 29.73, "endTime": 30.28}, {"text": "る", "startTime": 30.28, "endTime": 30.38}, {"text": "く", "startTime": 30.38, "endTime": 30.55}, {"text": "ら", "startTime": 30.55, "endTime": 30.73}, {"text": "い", "startTime": 30.73, "endTime": 33.39}, {"text": "熱", "startTime": 33.39, "endTime": 33.82}, {"text": "く", "startTime": 33.82, "endTime": 33.96}, {"text": "光", "startTime": 33.96, "endTime": 35.59}, {"text": "放", "startTime": 35.59, "endTime": 36.4}, {"text": "っ", "startTime": 36.4, "endTime": 36.47}, {"text": "て", "startTime": 36.47, "endTime": 36.88}, {"text": "る", "startTime": 36.88, "endTime": 37.06}, {"text": "の", "startTime": 37.06, "endTime": 39.34}], "startTime": 26.89, "endTime": 39.34, "fullText": "手を伸ばせば触れられるくらい熱く光放ってるの", "translation": "如同伸出手就可触碰到的炽热光芒", "isChorus": false}, {"id": "real-2", "words": [{"text": "時", "startTime": 40.06, "endTime": 40.52}, {"text": "を", "startTime": 40.52, "endTime": 40.94}, {"text": "時", "startTime": 40.94, "endTime": 41.33}, {"text": "を", "startTime": 41.33, "endTime": 41.75}, {"text": "時", "startTime": 41.75, "endTime": 42.15}, {"text": "を", "startTime": 42.15, "endTime": 42.53}, {"text": "積", "startTime": 42.53, "endTime": 42.74}, {"text": "み", "startTime": 42.74, "endTime": 42.96}, {"text": "重", "startTime": 42.96, "endTime": 43.53}, {"text": "ね", "startTime": 43.53, "endTime": 43.74}, {"text": "て", "startTime": 43.74, "endTime": 44.1}, {"text": "き", "startTime": 44.1, "endTime": 44.37}, {"text": "た", "startTime": 44.37, "endTime": 46.07}], "startTime": 40.06, "endTime": 46.07, "fullText": "時を時を時を積み重ねてきた", "translation": "积累起的时间", "isChorus": false}, {"id": "real-3", "words": [{"text": "同", "startTime": 46.56, "endTime": 47.0}, {"text": "じ", "startTime": 47.0, "endTime": 47.41}, {"text": "同", "startTime": 47.41, "endTime": 47.8}, {"text": "じ", "startTime": 47.8, "endTime": 48.23}, {"text": "同", "startTime": 48.23, "endTime": 48.63}, {"text": "じ", "startTime": 48.63, "endTime": 49.03}, {"text": "景", "startTime": 49.03, "endTime": 49.16}, {"text": "色", "startTime": 49.16, "endTime": 49.78}, {"text": "見", "startTime": 49.78, "endTime": 50.04}, {"text": "て", "startTime": 50.04, "endTime": 50.22}, {"text": "た", "startTime": 50.22, "endTime": 51.6}], "startTime": 46.56, "endTime": 51.6, "fullText": "同じ同じ同じ景色見てた", "translation": "望着相同的景色", "isChorus": false}, {"id": "real-4", "words": [{"text": "共", "startTime": 52.03, "endTime": 52.45}, {"text": "感", "startTime": 52.45, "endTime": 53.02}, {"text": "し", "startTime": 53.02, "endTime": 53.33}, {"text": "あ", "startTime": 53.33, "endTime": 54.07}, {"text": "っ", "startTime": 54.07, "endTime": 54.13}, {"text": "た", "startTime": 54.13, "endTime": 54.83}, {"text": "思", "startTime": 54.83, "endTime": 55.43}, {"text": "い", "startTime": 55.43, "endTime": 55.61}, {"text": "を", "startTime": 55.61, "endTime": 56.25}, {"text": "繋", "startTime": 56.25, "endTime": 56.71}, {"text": "ぎ", "startTime": 56.71, "endTime": 56.96}, {"text": "あ", "startTime": 56.96, "endTime": 57.25}, {"text": "っ", "startTime": 57.25, "endTime": 57.36}, {"text": "た", "startTime": 57.36, "endTime": 57.51}, {"text": "絆", "startTime": 57.51, "endTime": 58.78}, {"text": "を", "startTime": 58.78, "endTime": 59.37}], "startTime": 52.03, "endTime": 59.37, "fullText": "共感しあった思いを繋ぎあった絆を", "translation": "将这共鸣的回忆紧密连接起来", "isChorus": false}, {"id": "real-5", "words": [{"text": "ひ", "startTime": 59.66, "endTime": 59.98}, {"text": "と", "startTime": 59.98, "endTime": 60.14}, {"text": "つ", "startTime": 60.14, "endTime": 60.56}, {"text": "ず", "startTime": 60.56, "endTime": 60.77}, {"text": "つ", "startTime": 60.77, "endTime": 61.26}, {"text": "ひ", "startTime": 61.26, "endTime": 61.59}, {"text": "と", "startTime": 61.59, "endTime": 61.78}, {"text": "つ", "startTime": 61.78, "endTime": 62.19}, {"text": "ず", "startTime": 62.19, "endTime": 62.42}, {"text": "つ", "startTime": 62.42, "endTime": 62.96}, {"text": "胸", "startTime": 62.96, "endTime": 63.43}, {"text": "に", "startTime": 63.43, "endTime": 64.58}, {"text": "刻", "startTime": 64.58, "endTime": 65.39}, {"text": "ん", "startTime": 65.39, "endTime": 65.66}, {"text": "で", "startTime": 65.66, "endTime": 65.99}, {"text": "ゆ", "startTime": 65.99, "endTime": 66.27}, {"text": "く", "startTime": 66.27, "endTime": 66.48}, {"text": "よ", "startTime": 66.48, "endTime": 68.49}], "startTime": 59.66, "endTime": 68.49, "fullText": "ひとつずつひとつずつ胸に刻んでゆくよ", "translation": "逐个铭刻在心中", "isChorus": false}, {"id": "real-6", "words": [{"text": "あ", "startTime": 69.05, "endTime": 69.3}, {"text": "な", "startTime": 69.3, "endTime": 69.48}, {"text": "た", "startTime": 69.48, "endTime": 69.71000000000001}, {"text": "が", "startTime": 69.71000000000001, "endTime": 69.88}, {"text": "く", "startTime": 69.88, "endTime": 70.01}, {"text": "れ", "startTime": 70.01, "endTime": 70.3}, {"text": "た", "startTime": 70.3, "endTime": 70.84}, {"text": "優", "startTime": 70.84, "endTime": 71.28}, {"text": "し", "startTime": 71.28, "endTime": 71.53999999999999}, {"text": "い", "startTime": 71.53999999999999, "endTime": 71.82}, {"text": "そ", "startTime": 71.82, "endTime": 72.13}, {"text": "の", "startTime": 72.13, "endTime": 72.52}, {"text": "ぬ", "startTime": 72.52, "endTime": 72.75}, {"text": "く", "startTime": 72.75, "endTime": 72.94}, {"text": "も", "startTime": 72.94, "endTime": 73.35}, {"text": "り", "startTime": 73.35, "endTime": 73.53999999999999}, {"text": "は", "startTime": 73.53999999999999, "endTime": 75.1}], "startTime": 69.05, "endTime": 75.1, "fullText": "あなたがくれた優しいそのぬくもりは", "translation": "你给予我那温柔的温暖", "isChorus": false}, {"id": "real-7", "words": [{"text": "ど", "startTime": 75.52, "endTime": 75.8}, {"text": "ん", "startTime": 75.8, "endTime": 76.0}, {"text": "な", "startTime": 76.0, "endTime": 76.16}, {"text": "時", "startTime": 76.16, "endTime": 76.57}, {"text": "も", "startTime": 76.57, "endTime": 76.72}, {"text": "そ", "startTime": 76.72, "endTime": 77.28}, {"text": "う", "startTime": 77.28, "endTime": 77.34}, {"text": "心", "startTime": 77.34, "endTime": 78.14}, {"text": "を", "startTime": 78.14, "endTime": 78.23}, {"text": "包", "startTime": 78.23, "endTime": 78.93}, {"text": "ん", "startTime": 78.93, "endTime": 79.03999999999999}, {"text": "で", "startTime": 79.03999999999999, "endTime": 79.23}, {"text": "る", "startTime": 79.23, "endTime": 79.45}, {"text": "よ", "startTime": 79.45, "endTime": 81.27}], "startTime": 75.52, "endTime": 81.27, "fullText": "どんな時もそう心を包んでるよ", "translation": "无论何时都包裹着我的心", "isChorus": false}, {"id": "real-8", "words": [{"text": "降", "startTime": 81.63, "endTime": 81.83}, {"text": "り", "startTime": 81.83, "endTime": 82.03}, {"text": "し", "startTime": 82.03, "endTime": 82.37}, {"text": "き", "startTime": 82.37, "endTime": 82.7}, {"text": "る", "startTime": 82.7, "endTime": 82.84}, {"text": "雪", "startTime": 82.84, "endTime": 83.28999999999999}, {"text": "も", "startTime": 83.28999999999999, "endTime": 84.78999999999999}, {"text": "激", "startTime": 84.78999999999999, "endTime": 85.26}, {"text": "し", "startTime": 85.26, "endTime": 85.55}, {"text": "く", "startTime": 85.55, "endTime": 85.68}, {"text": "吹", "startTime": 85.68, "endTime": 85.89}, {"text": "き", "startTime": 85.89, "endTime": 86.13}, {"text": "つ", "startTime": 86.13, "endTime": 86.28}, {"text": "け", "startTime": 86.28, "endTime": 86.56}, {"text": "る", "startTime": 86.56, "endTime": 87.28999999999999}, {"text": "風", "startTime": 87.28999999999999, "endTime": 87.76}, {"text": "も", "startTime": 87.76, "endTime": 88.45}, {"text": "寒", "startTime": 88.45, "endTime": 88.95}, {"text": "く", "startTime": 88.95, "endTime": 89.16}, {"text": "な", "startTime": 89.16, "endTime": 89.47}, {"text": "い", "startTime": 89.47, "endTime": 89.58}, {"text": "よ", "startTime": 89.58, "endTime": 89.98}, {"text": "苦", "startTime": 89.98, "endTime": 90.34}, {"text": "し", "startTime": 90.34, "endTime": 90.55}, {"text": "く", "startTime": 90.55, "endTime": 90.78}, {"text": "な", "startTime": 90.78, "endTime": 91.12}, {"text": "い", "startTime": 91.12, "endTime": 91.22}, {"text": "よ", "startTime": 91.22, "endTime": 91.43}], "startTime": 81.63, "endTime": 91.43, "fullText": "降りしきる雪も激しく吹きつける風も寒くないよ苦しくないよ", "translation": "在这飘落的雪花中，吹来的狂风里，也依旧不会感到寒冷和痛苦", "isChorus": false}, {"id": "real-9", "words": [{"text": "あ", "startTime": 91.58, "endTime": 91.78999999999999}, {"text": "な", "startTime": 91.78999999999999, "endTime": 91.98}, {"text": "た", "startTime": 91.98, "endTime": 92.19}, {"text": "が", "startTime": 92.19, "endTime": 92.36}, {"text": "そ", "startTime": 92.36, "endTime": 92.82}, {"text": "ば", "startTime": 92.82, "endTime": 93.00999999999999}, {"text": "に", "startTime": 93.00999999999999, "endTime": 93.07}, {"text": "い", "startTime": 93.07, "endTime": 94.63}, {"text": "る", "startTime": 94.63, "endTime": 95.25}, {"text": "だ", "startTime": 95.25, "endTime": 95.42}, {"text": "け", "startTime": 95.42, "endTime": 95.65}, {"text": "で", "startTime": 95.65, "endTime": 101.28}, {"text": "暖", "startTime": 101.28, "endTime": 101.88}, {"text": "か", "startTime": 101.88, "endTime": 102.11}, {"text": "く", "startTime": 102.11, "endTime": 102.37}, {"text": "っ", "startTime": 102.37, "endTime": 102.56}, {"text": "て", "startTime": 102.56, "endTime": 104.17}], "startTime": 91.58, "endTime": 104.17, "fullText": "あなたがそばにいるだけで暖かくって", "translation": "因为只要有你在我身边就很温暖", "isChorus": false}, {"id": "real-10", "words": [{"text": "記", "startTime": 108.0, "endTime": 108.25999999999999}, {"text": "憶", "startTime": 108.25999999999999, "endTime": 108.58}, {"text": "の", "startTime": 108.58, "endTime": 108.77000000000001}, {"text": "底", "startTime": 108.77000000000001, "endTime": 110.38}, {"text": "幾", "startTime": 110.38, "endTime": 110.99000000000001}, {"text": "千", "startTime": 110.99000000000001, "endTime": 111.65}, {"text": "の", "startTime": 111.65, "endTime": 114.47999999999999}, {"text": "言", "startTime": 114.47999999999999, "endTime": 114.9}, {"text": "葉", "startTime": 114.9, "endTime": 115.08}, {"text": "た", "startTime": 115.08, "endTime": 115.25999999999999}, {"text": "ち", "startTime": 115.25999999999999, "endTime": 115.53}, {"text": "が", "startTime": 115.53, "endTime": 116.47999999999999}, {"text": "息", "startTime": 116.47999999999999, "endTime": 117.28}, {"text": "づ ", "startTime": 117.28, "endTime": 117.58}, {"text": "い", "startTime": 117.58, "endTime": 117.91}, {"text": "て", "startTime": 117.91, "endTime": 118.16}, {"text": "る", "startTime": 118.16, "endTime": 120.36}], "startTime": 108.0, "endTime": 120.36, "fullText": "記憶の底幾千の言葉たちが息づ いてる", "translation": "记忆深处中那千万句话令我屏住呼吸", "isChorus": false}, {"id": "real-11", "words": [{"text": "耳", "startTime": 120.91, "endTime": 121.38}, {"text": "を", "startTime": 121.38, "endTime": 121.52}, {"text": "澄", "startTime": 121.52, "endTime": 121.81}, {"text": "ま", "startTime": 121.81, "endTime": 121.95}, {"text": "し", "startTime": 121.95, "endTime": 123.12}, {"text": "目", "startTime": 123.12, "endTime": 123.43}, {"text": "を", "startTime": 123.43, "endTime": 123.8}, {"text": "閉", "startTime": 123.8, "endTime": 123.97}, {"text": "じ", "startTime": 123.97, "endTime": 124.46}, {"text": "れ", "startTime": 124.46, "endTime": 124.61}, {"text": "ば", "startTime": 124.61, "endTime": 127.25}, {"text": "あ", "startTime": 127.25, "endTime": 127.47}, {"text": "な", "startTime": 127.47, "endTime": 127.65}, {"text": "た", "startTime": 127.65, "endTime": 127.88}, {"text": "の", "startTime": 127.88, "endTime": 128.05}, {"text": "声", "startTime": 128.05, "endTime": 128.49}, {"text": "が", "startTime": 128.49, "endTime": 129.64}, {"text": "聞", "startTime": 129.64, "endTime": 129.86}, {"text": "こ", "startTime": 129.86, "endTime": 130.33}, {"text": "え", "startTime": 130.33, "endTime": 130.5}, {"text": "て", "startTime": 130.5, "endTime": 130.88}, {"text": "く", "startTime": 130.88, "endTime": 133.06}, {"text": "る", "startTime": 133.06, "endTime": 133.47}], "startTime": 120.91, "endTime": 133.47, "fullText": "耳を澄まし目を閉じればあなたの声が聞こえてくる", "translation": "但如果闭目细细侧耳聆听，也会听到你的声音", "isChorus": false}, {"id": "real-12", "words": [{"text": "た", "startTime": 134.15, "endTime": 134.34}, {"text": "と", "startTime": 134.34, "endTime": 134.63}, {"text": "え", "startTime": 134.63, "endTime": 134.98}, {"text": "た", "startTime": 134.98, "endTime": 135.12}, {"text": "と", "startTime": 135.12, "endTime": 135.4}, {"text": "え", "startTime": 135.4, "endTime": 135.8}, {"text": "た", "startTime": 135.8, "endTime": 135.92}, {"text": "と", "startTime": 135.92, "endTime": 136.2}, {"text": "え", "startTime": 136.2, "endTime": 136.57999999999998}, {"text": "ど", "startTime": 136.57999999999998, "endTime": 136.78}, {"text": "ん", "startTime": 136.78, "endTime": 137.01}, {"text": "な", "startTime": 137.01, "endTime": 137.34}, {"text": "に", "startTime": 137.34, "endTime": 137.64}, {"text": "辛", "startTime": 137.64, "endTime": 138.07999999999998}, {"text": "く", "startTime": 138.07999999999998, "endTime": 138.22}, {"text": "て", "startTime": 138.22, "endTime": 138.39}, {"text": "も", "startTime": 138.39, "endTime": 140.0}], "startTime": 134.15, "endTime": 140.0, "fullText": "たとえたとえたとえどんなに辛くても", "translation": "如果     这会有多么辛苦", "isChorus": false}, {"id": "real-13", "words": [{"text": "強", "startTime": 140.6, "endTime": 141.03}, {"text": "く", "startTime": 141.03, "endTime": 141.5}, {"text": "強", "startTime": 141.5, "endTime": 141.85}, {"text": "く", "startTime": 141.85, "endTime": 142.3}, {"text": "強", "startTime": 142.3, "endTime": 142.67000000000002}, {"text": "く", "startTime": 142.67000000000002, "endTime": 143.05}, {"text": "前", "startTime": 143.05, "endTime": 143.54}, {"text": "を", "startTime": 143.54, "endTime": 143.84}, {"text": "向", "startTime": 143.84, "endTime": 144.1}, {"text": "い", "startTime": 144.1, "endTime": 144.3}, {"text": "て", "startTime": 144.3, "endTime": 145.71}], "startTime": 140.6, "endTime": 145.71, "fullText": "強く強く強く前を向いて", "translation": "也会坚强的向前方走去", "isChorus": false}, {"id": "real-14", "words": [{"text": "小", "startTime": 146.03, "endTime": 146.48}, {"text": "さ", "startTime": 146.48, "endTime": 146.75}, {"text": "な", "startTime": 146.75, "endTime": 147.16}, {"text": "体", "startTime": 147.16, "endTime": 148.17000000000002}, {"text": "で", "startTime": 148.17000000000002, "endTime": 148.26}, {"text": "目", "startTime": 148.26, "endTime": 149.12}, {"text": "一", "startTime": 149.12, "endTime": 149.59}, {"text": "杯", "startTime": 149.59, "endTime": 150.24}, {"text": "伝", "startTime": 150.24, "endTime": 150.81}, {"text": "え", "startTime": 150.81, "endTime": 150.98}, {"text": "て", "startTime": 150.98, "endTime": 151.36}, {"text": "く", "startTime": 151.36, "endTime": 151.59}, {"text": "れ", "startTime": 151.59, "endTime": 152.13}, {"text": "る", "startTime": 152.13, "endTime": 152.41}, {"text": "こ", "startTime": 152.41, "endTime": 152.82}, {"text": "と", "startTime": 152.82, "endTime": 153.46}], "startTime": 146.03, "endTime": 153.46, "fullText": "小さな体で目一杯伝えてくれること", "translation": "无论多么娇小的身躯，也一定会传达到的", "isChorus": false}, {"id": "real-15", "words": [{"text": "こ", "startTime": 153.76, "endTime": 154.01}, {"text": "れ", "startTime": 154.01, "endTime": 154.22}, {"text": "か", "startTime": 154.22, "endTime": 154.62}, {"text": "ら", "startTime": 154.62, "endTime": 154.82999999999998}, {"text": "も", "startTime": 154.82999999999998, "endTime": 155.43}, {"text": "こ", "startTime": 155.43, "endTime": 155.65}, {"text": "れ", "startTime": 155.65, "endTime": 155.84}, {"text": "か", "startTime": 155.84, "endTime": 156.24}, {"text": "ら", "startTime": 156.24, "endTime": 156.46}, {"text": "も", "startTime": 156.46, "endTime": 157.01}, {"text": "ず", "startTime": 157.01, "endTime": 157.41}, {"text": "っ", "startTime": 157.41, "endTime": 157.49}, {"text": "と", "startTime": 157.49, "endTime": 158.62}, {"text": "抱", "startTime": 158.62, "endTime": 158.85}, {"text": "き", "startTime": 158.85, "endTime": 159.4}, {"text": "し", "startTime": 159.4, "endTime": 159.64}, {"text": "め", "startTime": 159.64, "endTime": 160.11}, {"text": "て", "startTime": 160.11, "endTime": 160.26}, {"text": "く", "startTime": 160.26, "endTime": 160.5}, {"text": "よ", "startTime": 160.5, "endTime": 162.5}], "startTime": 153.76, "endTime": 162.5, "fullText": "これからもこれからもずっと抱きしめてくよ", "translation": "今后，也会一直拥抱着你哟", "isChorus": false}, {"id": "real-16", "words": [{"text": "あ", "startTime": 163.1, "endTime": 163.35}, {"text": "な", "startTime": 163.35, "endTime": 163.53}, {"text": "た", "startTime": 163.53, "endTime": 163.75}, {"text": "が", "startTime": 163.75, "endTime": 163.95}, {"text": "く", "startTime": 163.95, "endTime": 164.13}, {"text": "れ", "startTime": 164.13, "endTime": 164.37}, {"text": "た", "startTime": 164.37, "endTime": 164.9}, {"text": "ま", "startTime": 164.9, "endTime": 165.14}, {"text": "ば", "startTime": 165.14, "endTime": 165.37}, {"text": "ゆ", "startTime": 165.37, "endTime": 165.7}, {"text": "い", "startTime": 165.7, "endTime": 165.96}, {"text": "ほ", "startTime": 165.96, "endTime": 166.2}, {"text": "ど", "startTime": 166.2, "endTime": 166.59}, {"text": "の", "startTime": 166.59, "endTime": 166.8}, {"text": "笑", "startTime": 166.8, "endTime": 167.0}, {"text": "顔", "startTime": 167.0, "endTime": 167.61}, {"text": "は", "startTime": 167.61, "endTime": 169.27}], "startTime": 163.1, "endTime": 169.27, "fullText": "あなたがくれたまばゆいほどの笑顔は", "translation": "你给予我的那耀眼的笑容", "isChorus": false}, {"id": "real-17", "words": [{"text": "ど", "startTime": 169.53, "endTime": 169.88}, {"text": "ん", "startTime": 169.88, "endTime": 170.05}, {"text": "な", "startTime": 170.05, "endTime": 170.22}, {"text": "時", "startTime": 170.22, "endTime": 170.64}, {"text": "も", "startTime": 170.64, "endTime": 170.77}, {"text": "そ", "startTime": 170.77, "endTime": 171.32}, {"text": "う", "startTime": 171.32, "endTime": 171.38}, {"text": "心", "startTime": 171.38, "endTime": 172.36}, {"text": "を", "startTime": 172.36, "endTime": 172.44}, {"text": "照", "startTime": 172.44, "endTime": 172.69}, {"text": "ら", "startTime": 172.69, "endTime": 173.01}, {"text": "し", "startTime": 173.01, "endTime": 173.1}, {"text": "て", "startTime": 173.1, "endTime": 173.28}, {"text": "る", "startTime": 173.28, "endTime": 173.52}, {"text": "よ", "startTime": 173.52, "endTime": 175.37}], "startTime": 169.53, "endTime": 175.37, "fullText": "どんな時もそう心を照らしてるよ", "translation": "无论何时，都会在我的心中闪耀着", "isChorus": false}, {"id": "real-18", "words": [{"text": "押", "startTime": 175.69, "endTime": 175.86}, {"text": "し", "startTime": 175.86, "endTime": 176.15}, {"text": "寄", "startTime": 176.15, "endTime": 176.46}, {"text": "せ", "startTime": 176.46, "endTime": 176.75}, {"text": "る", "startTime": 176.75, "endTime": 176.93}, {"text": "闇", "startTime": 176.93, "endTime": 177.32999999999998}, {"text": "も", "startTime": 177.32999999999998, "endTime": 178.86}, {"text": "激", "startTime": 178.86, "endTime": 179.34}, {"text": "し", "startTime": 179.34, "endTime": 179.41}, {"text": "い", "startTime": 179.41, "endTime": 179.75}, {"text": "こ", "startTime": 179.75, "endTime": 179.98}, {"text": "の", "startTime": 179.98, "endTime": 180.18}, {"text": "痛", "startTime": 180.18, "endTime": 180.59}, {"text": "み", "startTime": 180.59, "endTime": 181.27}, {"text": "さ", "startTime": 181.27, "endTime": 181.86}, {"text": "え", "startTime": 181.86, "endTime": 182.01}, {"text": "も", "startTime": 182.01, "endTime": 182.34}], "startTime": 175.69, "endTime": 182.34, "fullText": "押し寄せる闇も激しいこの痛みさえも", "translation": "冲涌过来的黑暗也好，这剧烈的疼痛也好", "isChorus": false}, {"id": "real-19", "words": [{"text": "怖", "startTime": 182.56, "endTime": 183.0}, {"text": "く", "startTime": 183.0, "endTime": 183.22}, {"text": "な", "startTime": 183.22, "endTime": 183.53}, {"text": "い", "startTime": 183.53, "endTime": 183.65}, {"text": "よ", "startTime": 183.65, "endTime": 183.94}, {"text": "寂", "startTime": 183.94, "endTime": 184.38}, {"text": "し", "startTime": 184.38, "endTime": 184.62}, {"text": "く", "startTime": 184.62, "endTime": 184.83}, {"text": "な", "startTime": 184.83, "endTime": 185.14}, {"text": "い", "startTime": 185.14, "endTime": 185.26}, {"text": "よ", "startTime": 185.26, "endTime": 185.6}, {"text": "あ", "startTime": 185.6, "endTime": 185.81}, {"text": "な", "startTime": 185.81, "endTime": 186.03}, {"text": "た", "startTime": 186.03, "endTime": 186.26}, {"text": "が", "startTime": 186.26, "endTime": 186.41}, {"text": "そ", "startTime": 186.41, "endTime": 186.87}, {"text": "ば", "startTime": 186.87, "endTime": 187.05}, {"text": "に", "startTime": 187.05, "endTime": 187.13}, {"text": "い", "startTime": 187.13, "endTime": 188.67}, {"text": "る", "startTime": 188.67, "endTime": 189.29}, {"text": "だ", "startTime": 189.29, "endTime": 189.47}, {"text": "け", "startTime": 189.47, "endTime": 189.68}, {"text": "で", "startTime": 189.68, "endTime": 190.73}], "startTime": 182.56, "endTime": 190.73, "fullText": "怖くないよ寂しくないよあなたがそばにいるだけで", "translation": "即便如此也不会感到恐惧与寂寞哟，因为你一直都在我的身边", "isChorus": false}, {"id": "real-20", "words": [{"text": "限", "startTime": 191.11, "endTime": 191.9}, {"text": "ら", "startTime": 191.9, "endTime": 192.15}, {"text": "れ", "startTime": 192.15, "endTime": 192.73}, {"text": "た", "startTime": 192.73, "endTime": 192.93}, {"text": "時", "startTime": 192.93, "endTime": 193.6}, {"text": "を", "startTime": 193.6, "endTime": 193.76}, {"text": "止", "startTime": 193.76, "endTime": 193.82}, {"text": "ま", "startTime": 193.82, "endTime": 193.88}, {"text": "ら", "startTime": 193.88, "endTime": 196.25}, {"text": "な", "startTime": 196.25, "endTime": 196.35}, {"text": "い", "startTime": 196.35, "endTime": 196.38}, {"text": "時", "startTime": 196.38, "endTime": 196.44}, {"text": "間", "startTime": 196.44, "endTime": 196.57999999999998}, {"text": "を", "startTime": 196.57999999999998, "endTime": 197.67000000000002}, {"text": "大", "startTime": 197.67000000000002, "endTime": 198.32}, {"text": "切", "startTime": 198.32, "endTime": 199.06}, {"text": "に", "startTime": 199.06, "endTime": 199.17000000000002}, {"text": "し", "startTime": 199.17000000000002, "endTime": 199.46}, {"text": "よ", "startTime": 199.46, "endTime": 199.52}, {"text": "う", "startTime": 199.52, "endTime": 201.23}], "startTime": 191.11, "endTime": 201.23, "fullText": "限られた時を止まらない時間を大切にしよう", "translation": "在这有限的时间里，在这无法停止的时间中，让我们珍惜", "isChorus": false}, {"id": "real-21", "words": [{"text": "一", "startTime": 201.62, "endTime": 202.03}, {"text": "緒", "startTime": 202.03, "endTime": 202.41}, {"text": "に", "startTime": 202.41, "endTime": 202.66}, {"text": "笑", "startTime": 202.66, "endTime": 203.28}, {"text": "い", "startTime": 203.28, "endTime": 203.9}, {"text": "過", "startTime": 203.9, "endTime": 204.25}, {"text": "ご", "startTime": 204.25, "endTime": 204.6}, {"text": "し", "startTime": 204.6, "endTime": 204.74}, {"text": "た", "startTime": 204.74, "endTime": 205.46}, {"text": "一", "startTime": 205.46, "endTime": 206.11}, {"text": "分", "startTime": 206.11, "endTime": 206.56}, {"text": "一", "startTime": 206.56, "endTime": 207.31}, {"text": "秒", "startTime": 207.31, "endTime": 207.65}, {"text": "は", "startTime": 207.65, "endTime": 208.57999999999998}], "startTime": 201.62, "endTime": 208.57999999999998, "fullText": "一緒に笑い過ごした一分一秒は", "translation": "在这一分一秒中的微笑", "isChorus": false}, {"id": "real-22", "words": [{"text": "い", "startTime": 208.93, "endTime": 209.13}, {"text": "つ", "startTime": 209.13, "endTime": 209.35}, {"text": "ま", "startTime": 209.35, "endTime": 209.77}, {"text": "で", "startTime": 209.77, "endTime": 209.99}, {"text": "も", "startTime": 209.99, "endTime": 210.53}, {"text": "い", "startTime": 210.53, "endTime": 210.76}, {"text": "つ", "startTime": 210.76, "endTime": 210.99}, {"text": "ま", "startTime": 210.99, "endTime": 211.4}, {"text": "で", "startTime": 211.4, "endTime": 211.6}, {"text": "も", "startTime": 211.6, "endTime": 212.16}, {"text": "消", "startTime": 212.16, "endTime": 212.42000000000002}, {"text": "え", "startTime": 212.42000000000002, "endTime": 212.6}, {"text": "な", "startTime": 212.6, "endTime": 212.77}, {"text": "い", "startTime": 212.77, "endTime": 213.79}, {"text": "思", "startTime": 213.79, "endTime": 214.49}, {"text": "い", "startTime": 214.49, "endTime": 214.63}, {"text": "出", "startTime": 214.63, "endTime": 214.86}, {"text": "の", "startTime": 214.86, "endTime": 215.24}, {"text": "結", "startTime": 215.24, "endTime": 215.64}, {"text": "晶", "startTime": 215.64, "endTime": 217.82}], "startTime": 208.93, "endTime": 217.82, "fullText": "いつまでもいつまでも消えない思い出の結晶", "translation": "那永远不会消失的回忆的结晶", "isChorus": false}, {"id": "real-23", "words": [{"text": "あ", "startTime": 218.27, "endTime": 218.49}, {"text": "な", "startTime": 218.49, "endTime": 218.67000000000002}, {"text": "た", "startTime": 218.67000000000002, "endTime": 218.89}, {"text": "が", "startTime": 218.89, "endTime": 219.06}, {"text": "く", "startTime": 219.06, "endTime": 219.25}, {"text": "れ", "startTime": 219.25, "endTime": 219.49}, {"text": "た", "startTime": 219.49, "endTime": 220.01}, {"text": "優", "startTime": 220.01, "endTime": 220.49}, {"text": "し", "startTime": 220.49, "endTime": 220.57}, {"text": "い", "startTime": 220.57, "endTime": 221.04}, {"text": "そ", "startTime": 221.04, "endTime": 221.31}, {"text": "の", "startTime": 221.31, "endTime": 221.71}, {"text": "ぬ", "startTime": 221.71, "endTime": 221.96}, {"text": "く", "startTime": 221.96, "endTime": 222.14}, {"text": "も", "startTime": 222.14, "endTime": 222.52}, {"text": "り", "startTime": 222.52, "endTime": 222.7}, {"text": "は", "startTime": 222.7, "endTime": 224.1}], "startTime": 218.27, "endTime": 224.1, "fullText": "あなたがくれた優しいそのぬくもりは", "translation": "你给予我的那温柔的温暖", "isChorus": false}, {"id": "real-24", "words": [{"text": "ど", "startTime": 224.72, "endTime": 224.99}, {"text": "ん", "startTime": 224.99, "endTime": 225.2}, {"text": "な", "startTime": 225.2, "endTime": 225.36}, {"text": "時", "startTime": 225.36, "endTime": 225.78}, {"text": "も", "startTime": 225.78, "endTime": 225.91}, {"text": "そ", "startTime": 225.91, "endTime": 226.36}, {"text": "う", "startTime": 226.36, "endTime": 226.57999999999998}, {"text": "心", "startTime": 226.57999999999998, "endTime": 227.31}, {"text": "を", "startTime": 227.31, "endTime": 227.56}, {"text": "包", "startTime": 227.56, "endTime": 228.12}, {"text": "ん", "startTime": 228.12, "endTime": 228.22}, {"text": "で", "startTime": 228.22, "endTime": 228.43}, {"text": "る", "startTime": 228.43, "endTime": 228.65}, {"text": "よ", "startTime": 228.65, "endTime": 230.36}], "startTime": 224.72, "endTime": 230.36, "fullText": "どんな時もそう心を包んでるよ", "translation": "无论何时都包裹着我的心", "isChorus": false}, {"id": "real-25", "words": [{"text": "降", "startTime": 230.79, "endTime": 231.02}, {"text": "り", "startTime": 231.02, "endTime": 231.23}, {"text": "し", "startTime": 231.23, "endTime": 231.64}, {"text": "き", "startTime": 231.64, "endTime": 231.91}, {"text": "る", "startTime": 231.91, "endTime": 232.03}, {"text": "雪", "startTime": 232.03, "endTime": 232.48}, {"text": "も", "startTime": 232.48, "endTime": 234.01}, {"text": "激", "startTime": 234.01, "endTime": 234.46}, {"text": "し", "startTime": 234.46, "endTime": 234.76}, {"text": "く", "startTime": 234.76, "endTime": 234.87}, {"text": "吹", "startTime": 234.87, "endTime": 235.07999999999998}, {"text": "き", "startTime": 235.07999999999998, "endTime": 235.3}, {"text": "つ", "startTime": 235.3, "endTime": 235.48}, {"text": "け", "startTime": 235.48, "endTime": 235.76}, {"text": "る", "startTime": 235.76, "endTime": 236.48}, {"text": "風", "startTime": 236.48, "endTime": 237.14}, {"text": "も", "startTime": 237.14, "endTime": 237.46}], "startTime": 230.79, "endTime": 237.46, "fullText": "降りしきる雪も激しく吹きつける風も", "translation": "在这飘落的雪花中，吹来的狂风里", "isChorus": false}, {"id": "real-26", "words": [{"text": "寒", "startTime": 237.61, "endTime": 238.13}, {"text": "く", "startTime": 238.13, "endTime": 238.32999999999998}, {"text": "な", "startTime": 238.32999999999998, "endTime": 238.66}, {"text": "い", "startTime": 238.66, "endTime": 238.78}, {"text": "よ", "startTime": 238.78, "endTime": 239.13}, {"text": "苦", "startTime": 239.13, "endTime": 239.5}, {"text": "し", "startTime": 239.5, "endTime": 239.73}, {"text": "く", "startTime": 239.73, "endTime": 239.98}, {"text": "な", "startTime": 239.98, "endTime": 240.31}, {"text": "い", "startTime": 240.31, "endTime": 240.37}, {"text": "よ", "startTime": 240.37, "endTime": 240.73}, {"text": "い", "startTime": 240.73, "endTime": 240.93}, {"text": "つ", "startTime": 240.93, "endTime": 241.18}, {"text": "で", "startTime": 241.18, "endTime": 241.36}, {"text": "も", "startTime": 241.36, "endTime": 241.57}, {"text": "そ", "startTime": 241.57, "endTime": 241.99}, {"text": "ば", "startTime": 241.99, "endTime": 242.19}, {"text": "に", "startTime": 242.19, "endTime": 242.41}, {"text": "い", "startTime": 242.41, "endTime": 243.05}, {"text": "る", "startTime": 243.05, "endTime": 243.27}, {"text": "よ", "startTime": 243.27, "endTime": 243.84}], "startTime": 237.61, "endTime": 243.84, "fullText": "寒くないよ苦しくないよいつでもそばにいるよ", "translation": "寒冷也没事哟，痛苦也可以哟，我会一直站在这里", "isChorus": false}, {"id": "real-27", "words": [{"text": "辛", "startTime": 244.31, "endTime": 244.63}, {"text": "く", "startTime": 244.63, "endTime": 244.84}, {"text": "な", "startTime": 244.84, "endTime": 245.19}, {"text": "い", "startTime": 245.19, "endTime": 245.29}, {"text": "よ", "startTime": 245.29, "endTime": 245.62}, {"text": "悲", "startTime": 245.62, "endTime": 246.01}, {"text": "し", "startTime": 246.01, "endTime": 246.26}, {"text": "く", "startTime": 246.26, "endTime": 246.48}, {"text": "な", "startTime": 246.48, "endTime": 246.79}, {"text": "い", "startTime": 246.79, "endTime": 246.88}, {"text": "よ", "startTime": 246.88, "endTime": 247.09}], "startTime": 244.31, "endTime": 247.09, "fullText": "辛くないよ悲しくないよ", "translation": "不会辛苦也不会悲伤", "isChorus": false}, {"id": "real-28", "words": [{"text": "あ", "startTime": 247.25, "endTime": 247.42}, {"text": "な", "startTime": 247.42, "endTime": 247.62}, {"text": "た", "startTime": 247.62, "endTime": 247.87}, {"text": "の", "startTime": 247.87, "endTime": 248.01}, {"text": "そ", "startTime": 248.01, "endTime": 248.48}, {"text": "ば", "startTime": 248.48, "endTime": 248.68}, {"text": "に", "startTime": 248.68, "endTime": 248.74}, {"text": "い", "startTime": 248.74, "endTime": 250.24}, {"text": "る", "startTime": 250.24, "endTime": 250.92}, {"text": "だ", "startTime": 250.92, "endTime": 251.09}, {"text": "け", "startTime": 251.09, "endTime": 251.32}, {"text": "で", "startTime": 251.32, "endTime": 256.87}, {"text": "幸", "startTime": 256.87, "endTime": 257.56}, {"text": "せ", "startTime": 257.56, "endTime": 257.82}, {"text": "だ", "startTime": 257.82, "endTime": 258.23}, {"text": "よ", "startTime": 258.23, "endTime": 261.44}], "startTime": 247.25, "endTime": 261.44, "fullText": "あなたのそばにいるだけで幸せだよ", "translation": "因为只要能在你的身边我就很幸福", "isChorus": false}];
const LINES = REAL ? REAL_LINES : LONG_SONG ? buildLongSong() : (CJK ? buildCjkLines : buildLines)(Number(params.get('lines') ?? '400'));
/** 最后一行之后再放多少秒才循环（片尾卡之类在歌词唱完后才出现的东西要用）。 */
const TAIL_SECONDS = Number(params.get('tail') ?? '0');
const TOTAL_SECONDS = REAL ? 120 : (LONG_SONG ? LINES.at(-1)!.endTime + 1 : LINES.length * SECONDS_PER_LINE) + TAIL_SECONDS;
/** 从第几秒开始放；配合 speed=0 可以停在一帧上持续渲染（测稳态帧时间）。 */
const START_SECONDS = Number(params.get('start') ?? '0');
/** 每隔 N 秒换一次 seed，模拟切歌时输入 seed 变化；是否重挂载由宿主的 key 策略决定。0 表示不换。 */
const SWITCH_SECONDS = Number(params.get('switch') ?? '0');
/** 冻结在固定一帧，用来逐像素比对改动前后的渲染结果。 */
const FREEZE = params.get('freeze') === '1';
const HIDE_TEXT = params.get('notext') === '1';
/** 打开该 visualizer 全部可选装饰，测最坏情况。 */
const HEAVY = params.get('heavy') === '1';
/** 商籁后处理默认关闭；测试时开启，用于覆盖含滤镜的缩放路径。 */
const SONNET_TUNING = params.get('postprocess') === '1'
    ? { ...DEFAULT_SONNET_TUNING, postProcessEnabled: true }
    : DEFAULT_SONNET_TUNING;
/**
 * Pendolo 专用消融开关，用来把内存归因到具体图层：
 * - `canvas` 整个机芯 canvas 不挂载
 * - `gears` canvas 照常每帧重绘，但只画中心渐变，不画齿轮线条
 */
const ABLATE = params.get('ablate');

/** 给主题加上 wordColors / lyricsIcons（关键字着色与主题图标）。 */
const KEYWORDS = params.get('keywords') === '1';
/** 浅色主题（绘光的暗场有 0.94 的保底）。 */
const DAYLIGHT = params.get('daylight') === '1';
/** 带曲名 / 艺人 / 专辑，走到片尾卡（配合 lines= 让歌词早点唱完）。 */
const META = params.get('meta') === '1';
/** 绘光画质档：full / balanced / low。 */
const LUMIERE_QUALITY = (params.get('quality') ?? 'full') as LumiereRenderQuality;
/** 绘光暗场强度（0..1）；不给用默认值。 */
const LUMIERE_DARK_FIELD = params.has('dark') ? Number(params.get('dark')) : DEFAULT_LUMIERE_TUNING.darkField;
/** 绘光轨迹过渡（整首歌一个单元，段落之间也走光位交接）。 */
const LUMIERE_SEAMLESS = params.get('seamless') === '1';
/** 绘光仅显示歌词文字（光源、烟雾等装饰都不画）。 */
const LUMIERE_TEXT_ONLY = params.get('textonly') === '1';
/** 绘光主题色占比（0..1）；不给用默认值。 */
const LUMIERE_THEME_MIX = params.has('mix') ? Number(params.get('mix')) : DEFAULT_LUMIERE_TUNING.themeColorMix;
/** 覆盖主题色：colors=<强调>,<主>,<次>（不带 #），用来看主题色占比的效果。 */
/** 绘光图形 / 文字辉光倍率（两者同值）；不给用默认值。bloom=0 用来排查辉光滤镜的问题。 */
const LUMIERE_BLOOM = params.has('bloom') ? Number(params.get('bloom')) : null;
const THEME_COLORS = params.get('colors')?.split(',').map(hex => `#${hex}`) ?? null;

/** 时刻 time 的当前行（第一行之前算第一行）。 */
const lineIndexAt = (time: number) => {
    let index = 0;
    for (let i = 0; i < LINES.length; i += 1) if (LINES[i]!.startTime <= time) index = i;
    return index;
};

const resolveProbeTheme = (): Theme => {
    const preset = DAYLIGHT ? DAYLIGHT_THEME : DEFAULT_THEME;
    const base = THEME_COLORS
        ? {
            ...preset,
            accentColor: THEME_COLORS[0] ?? preset.accentColor,
            primaryColor: THEME_COLORS[1] ?? preset.primaryColor,
            secondaryColor: THEME_COLORS[2] ?? preset.secondaryColor,
        }
        : preset;
    if (!KEYWORDS) return base;
    return {
        ...base,
        wordColors: [
            { word: 'lantern', color: '#ff5a8a' },
            { word: 'ember', color: '#ffb347' },
            { word: 'tide', color: '#5ad1ff' },
        ],
        lyricsIcons: ['Moon', 'Star', 'Flame', 'Waves'],
    };
};
const PROBE_THEME = resolveProbeTheme();

const FREEZE_TIME_SECONDS = Number(params.get('at') ?? '37.5');
const FREEZE_LINE_INDEX = 12;

const resolvePendoloTuning = () => {
    if (ABLATE === 'canvas') {
        return { ...DEFAULT_PENDOLO_TUNING, showGearDecor: 'none' as const, showCenterGradient: false, showCoverOnWatchFace: false };
    }
    if (ABLATE === 'gears') {
        return { ...DEFAULT_PENDOLO_TUNING, showGearDecor: 'none' as const, showCenterGradient: true };
    }
    if (HEAVY) {
        return { ...DEFAULT_PENDOLO_TUNING, showGearDecor: 'full' as const, enableLineGlow: true, showCoverOnWatchFace: true };
    }
    return DEFAULT_PENDOLO_TUNING;
};

const VisualizerMemoryProbe: React.FC = () => {
    const currentTime = useMotionValue(0);
    const audioPower = useMotionValue(0.4);
    const bass = useMotionValue(0.4);
    const lowMid = useMotionValue(0.4);
    const mid = useMotionValue(0.4);
    const vocal = useMotionValue(0.4);
    const treble = useMotionValue(0.4);
    const [currentLineIndex, setCurrentLineIndex] = useState(0);
    const [seedTick, setSeedTick] = useState(0);
    const lineIndexRef = useRef(0);

    const audioBands = useMemo(
        () => ({ bass, lowMid, mid, vocal, treble }),
        [bass, lowMid, mid, vocal, treble],
    );

    useEffect(() => {
        if (SWITCH_SECONDS <= 0 || FREEZE) return undefined;
        const id = window.setInterval(() => setSeedTick(value => value + 1), SWITCH_SECONDS * 1000);
        return () => window.clearInterval(id);
    }, []);

    useEffect(() => {
        if (FREEZE) {
            currentTime.set(FREEZE_TIME_SECONDS);
            setCurrentLineIndex(LONG_SONG || REAL ? lineIndexAt(FREEZE_TIME_SECONDS) : FREEZE_LINE_INDEX);
            return undefined;
        }

        let raf = 0;
        let lastFrameAt = performance.now();
        let elapsed = START_SECONDS;
        const tick = (now: number) => {
            const dt = (now - lastFrameAt) / 1000;
            lastFrameAt = now;
            elapsed = (elapsed + dt * SPEED) % TOTAL_SECONDS;
            currentTime.set(elapsed);

            // 合成一点频谱起伏，让依赖音频的图层走到它们的活跃分支。
            const phase = now / 1000;
            bass.set(0.35 + 0.3 * Math.sin(phase * 2.1));
            lowMid.set(0.35 + 0.3 * Math.sin(phase * 1.7));
            mid.set(0.35 + 0.3 * Math.sin(phase * 1.3));
            vocal.set(0.35 + 0.3 * Math.sin(phase * 2.6));
            treble.set(0.35 + 0.3 * Math.sin(phase * 3.1));
            audioPower.set(0.4 + 0.3 * Math.sin(phase * 1.9));

            const index = LONG_SONG || REAL ? lineIndexAt(elapsed) : Math.min(LINES.length - 1, Math.floor(elapsed / SECONDS_PER_LINE));
            if (index !== lineIndexRef.current) {
                lineIndexRef.current = index;
                setCurrentLineIndex(index);
            }
            raf = requestAnimationFrame(tick);
        };
        raf = requestAnimationFrame(tick);
        return () => cancelAnimationFrame(raf);
    }, [audioPower, bass, currentTime, lowMid, mid, treble, vocal]);

    const entry = getVisualizerRegistryEntry(MODE);

    return (
        <div className="fixed inset-0" data-probe-mode={MODE}>
            {entry.render({
                currentTime,
                currentLineIndex,
                lines: LINES,
                theme: PROBE_THEME,
                audioPower,
                audioBands,
                showText: !HIDE_TEXT,
                paused: FREEZE,
                seed: `probe-${seedTick}`,
                coverUrl: HEAVY ? COVER_URL : null,
                pendoloTuning: resolvePendoloTuning(),
                sonnetTuning: SONNET_TUNING,
                lumiereTuning: {
                    ...DEFAULT_LUMIERE_TUNING,
                    renderQuality: LUMIERE_QUALITY,
                    darkField: LUMIERE_DARK_FIELD,
                    seamlessTransitions: LUMIERE_SEAMLESS,
                    textOnly: LUMIERE_TEXT_ONLY,
                    themeColorMix: LUMIERE_THEME_MIX,
                    ...(LUMIERE_BLOOM === null ? {} : { bloom: LUMIERE_BLOOM, textBloom: LUMIERE_BLOOM }),
                },
                songTitle: META ? 'Lantern Tide' : null,
                songArtist: META ? 'Probe Ensemble' : null,
                songAlbum: META ? 'Synthetic Nights' : null,
            } as never)}
        </div>
    );
};

const definition: ProbeDefinition = {
    id: 'visualizerMemory',
    title: 'Visualizer · 内存长跑台架',
    description: '用加速时间轴长时间驱动单个 visualizer，配合 npm run manual:visualizer-memory 采样各进程内存。'
        + ' 参数：vis=<mode> speed=<倍速> lines=<行数> switch=<切歌间隔秒> heavy=1 notext=1 freeze=1 ablate=canvas|gears'
        + ' tail=<秒> start=<秒> keywords=1 daylight=1 meta=1 quality=full|balanced|low（后四个给绘光这类读主题关键字 / 片尾卡 / 画质的模式）'
        + ' cjk=1（中文长短句歌词，测折行） dark=<0..1>（绘光暗场强度）'
        + ' postprocess=1（商籁开启后处理，测滤镜纹理池缩放释放）'
        + ' long=1（80 行约 5 分钟的中英混排长歌，带段落空隙） seamless=1（绘光轨迹过渡：整首歌一个单元） textonly=1（绘光仅显示歌词文字） mix=<0..1>（绘光主题色占比） colors=<强调>,<主>,<次>（覆盖主题色，十六进制不带 #） bloom=<0..2>（绘光辉光倍率）',
    Component: VisualizerMemoryProbe,
};

export default definition;
