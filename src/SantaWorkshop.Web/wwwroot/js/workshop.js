// Santa's Workshop canvas renderer. C# pushes compact snapshots; this module interpolates and draws them.
// World coordinates are in "units" of TILE per tile; the view transform handles zoom and panning.

const TILE = 8;
const TERRAIN_RES = 16;
const ELF_STRIDE = 16;
const PILE_STRIDE = 4;
const BUILDING_STRIDE = 5;
const FIELD_STRIDE = 4;
const ANIMAL_STRIDE = 5;
const MIN_ZOOM = 1;
const MAX_ZOOM = 6;

const TILE_COLORS = ["#eef3f9", "#2f6b3f", "#bfe3f4", "#eef3f9", "#eef3f9", "#eef3f9", "#eef3f9", "#3f7fc9", "#8b9099", "#9a9488", "#eef3f9", "#eef3f9", "#eef3f9"];

let canvas, ctx, terrain, dotnet;
let width = 100, height = 100;
let frame = null, frameTime = 0, frameDuration = 1000;
let labels = [], names = [], activities = [], settlementData = [], settlementNames = [];
let running = false;

const view = { zoom: 1, targetZoom: 1, anchorX: 0, anchorY: 0, cx: 400, cy: 400, follow: false };
let lastDraw = 0;
const drag = { active: false, moved: false, x: 0, y: 0 };

export function init(canvasElement, dotnetRef) {
    canvas = canvasElement;
    ctx = canvas.getContext("2d");
    dotnet = dotnetRef;
    view.cx = width * TILE / 2;
    view.cy = height * TILE / 2;

    canvas.addEventListener("wheel", e => {
        e.preventDefault();
        // Proportional to the wheel/trackpad delta, so zooming is continuous and eased in draw().
        const pixels = e.deltaMode === 1 ? e.deltaY * 33 : e.deltaMode === 2 ? e.deltaY * 400 : e.deltaY;
        const factor = Math.exp(-Math.max(-300, Math.min(300, pixels)) * 0.0022);
        requestZoom(view.targetZoom * factor, e.offsetX * devicePixelRatio, e.offsetY * devicePixelRatio);
    }, { passive: false });

    canvas.addEventListener("pointerdown", e => {
        drag.active = true;
        drag.moved = false;
        drag.x = e.clientX;
        drag.y = e.clientY;
        canvas.setPointerCapture(e.pointerId);
    });

    canvas.addEventListener("pointermove", e => {
        if (!drag.active) return;
        const dx = e.clientX - drag.x, dy = e.clientY - drag.y;
        if (!drag.moved && Math.hypot(dx, dy) < 5) return;
        if (!drag.moved && view.follow) {
            view.follow = false;
            dotnet.invokeMethodAsync("OnFollowChanged", false);
        }
        drag.moved = true;
        const s = scale() / devicePixelRatio;
        view.cx -= dx / s;
        view.cy -= dy / s;
        drag.x = e.clientX;
        drag.y = e.clientY;
        clampView();
    });

    canvas.addEventListener("pointerup", e => {
        if (!drag.active) return;
        drag.active = false;
        if (drag.moved) return;
        const rect = canvas.getBoundingClientRect();
        const sx = (e.clientX - rect.left) * canvas.width / rect.width;
        const sy = (e.clientY - rect.top) * canvas.height / rect.height;
        const world = toWorld(sx, sy);
        dotnet.invokeMethodAsync("OnCanvasClick", Math.floor(world.x / TILE), Math.floor(world.y / TILE));
    });

    if (!running) {
        running = true;
        requestAnimationFrame(draw);
    }
}

export function dispose() {
    running = false;
}

export function zoomBy(factor) {
    requestZoom(view.targetZoom * factor, canvas.width / 2, canvas.height / 2);
}

export function resetView() {
    view.zoom = view.targetZoom = 1;
    view.cx = width * TILE / 2;
    view.cy = height * TILE / 2;
}

export function setFollow(follow) {
    view.follow = follow;
    if (follow && view.targetZoom < 2.5) requestZoom(2.5, canvas.width / 2, canvas.height / 2);
}

function baseScale() {
    return canvas.width / (width * TILE);
}

function scale() {
    return baseScale() * view.zoom;
}

function offset() {
    const s = scale();
    return { x: canvas.width / 2 - view.cx * s, y: canvas.height / 2 - view.cy * s };
}

function toWorld(sx, sy) {
    const s = scale(), o = offset();
    return { x: (sx - o.x) / s, y: (sy - o.y) / s };
}

function toScreen(wx, wy) {
    const s = scale(), o = offset();
    return { x: wx * s + o.x, y: wy * s + o.y };
}

function requestZoom(target, sx, sy) {
    view.targetZoom = Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, target));
    view.anchorX = sx;
    view.anchorY = sy;
}

/** Moves the zoom a fraction of the way to its target, keeping the anchor point fixed on screen. */
function stepZoom(dt) {
    if (Math.abs(view.targetZoom - view.zoom) < 0.0005) {
        view.zoom = view.targetZoom;
        return;
    }
    const next = view.zoom + (view.targetZoom - view.zoom) * (1 - Math.exp(-dt / 90));
    const before = toWorld(view.anchorX, view.anchorY);
    view.zoom = next;
    const after = toWorld(view.anchorX, view.anchorY);
    if (!view.follow) {
        view.cx += before.x - after.x;
        view.cy += before.y - after.y;
    }
    clampView();
}

function clampView() {
    const half = width * TILE / (2 * view.zoom);
    view.cx = Math.min(width * TILE - half, Math.max(half, view.cx));
    view.cy = Math.min(height * TILE - half, Math.max(half, view.cy));
}

function resizeCanvas() {
    const size = Math.round(canvas.clientWidth * devicePixelRatio);
    if (size > 0 && canvas.width !== size) {
        canvas.width = size;
        canvas.height = size;
    }
}

export function setTerrain(w, h, tiles) {
    if (w !== width || h !== height) {
        view.cx = w * TILE / 2;
        view.cy = h * TILE / 2;
    }
    width = w;
    height = h;
    terrain = document.createElement("canvas");
    terrain.width = w * TERRAIN_RES;
    terrain.height = h * TERRAIN_RES;
    const t = terrain.getContext("2d");
    const T = TERRAIN_RES;
    for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
            const type = tiles[y * w + x];
            const shade = ((x * 7 + y * 13) % 5) * 2;
            t.fillStyle = TILE_COLORS[type] ?? TILE_COLORS[0];
            t.fillRect(x * T, y * T, T, T);
            if (type === 0 || (type > 2 && type < 7) || type > 9) {
                t.fillStyle = `rgba(160, 180, 210, ${0.04 + shade / 200})`;
                t.fillRect(x * T, y * T, T, T);
            } else if (type === 7) {
                // Open water with ripples; shores fade into it.
                t.fillStyle = shade > 4 ? "#4a8bd6" : "#3676c2";
                t.fillRect(x * T, y * T, T, T);
                t.strokeStyle = "rgba(255,255,255,0.35)";
                t.lineWidth = 1;
                t.beginPath();
                const oy = y * T + 5 + (x % 3) * 2;
                t.moveTo(x * T + 2, oy);
                t.quadraticCurveTo(x * T + 5, oy - 2, x * T + 8, oy);
                t.quadraticCurveTo(x * T + 11, oy + 2, x * T + 14, oy);
                t.stroke();
            } else if (type === 8) {
                t.fillStyle = shade > 4 ? "#7d828c" : "#6b707a";
                t.beginPath();
                t.moveTo(x * T + 1, y * T + T - 1);
                t.lineTo(x * T + T / 2, y * T + 2);
                t.lineTo(x * T + T - 1, y * T + T - 1);
                t.fill();
                t.fillStyle = "rgba(255,255,255,0.7)";
                t.beginPath();
                t.moveTo(x * T + T / 2 - 3, y * T + 7);
                t.lineTo(x * T + T / 2, y * T + 2);
                t.lineTo(x * T + T / 2 + 3, y * T + 7);
                t.fill();
            } else if (type === 9) {
                // Wall: stacked stone blocks.
                t.fillStyle = "#6f6a60";
                for (let r = 0; r < 4; r++) {
                    const off = r % 2 === 0 ? 0 : 4;
                    for (let c = -1; c < 2; c++) {
                        t.fillRect(x * T + off + c * 8 + 1, y * T + r * 4 + 1, 6, 3);
                    }
                }
            } else if (type === 1) {
                t.fillStyle = "#5a3a1e";
                t.fillRect(x * T + T / 2 - 1, y * T + T - 4, 2, 3);
                t.fillStyle = shade > 4 ? "#3f8a52" : "#2a5e37";
                t.beginPath();
                t.moveTo(x * T + T / 2, y * T + 1);
                t.lineTo(x * T + T - 2, y * T + T - 4);
                t.lineTo(x * T + 2, y * T + T - 4);
                t.fill();
                t.fillStyle = "rgba(255,255,255,0.45)";
                t.fillRect(x * T + T / 2 - 2, y * T + 4, 4, 1);
            } else if (type === 2) {
                t.fillStyle = "rgba(255,255,255,0.5)";
                if ((x + y) % 3 === 0) t.fillRect(x * T + 2, y * T + 4, 8, 1);
            }
        }
    }
}

export function pushFrame(data, frameLabels, frameNames, durationMs) {
    frame = data;
    labels = frameLabels;
    names = frameNames;
    frameTime = performance.now();
    frameDuration = Math.max(1, durationMs);
}

export function pushExtras(frameActivities, settlements, settlementLabels, voiceWords, voiceData, audible) {
    activities = frameActivities;
    settlementData = settlements;
    settlementNames = settlementLabels;
    for (let i = 0; i < voiceWords.length; i++) {
        queueVoice(voiceWords[i], voiceData[i * 3], voiceData[i * 3 + 1], voiceData[i * 3 + 2]);
    }
    if (audible) maybeAnimalSound();
}

// ---------------------------------------------------------------- Voices

const sound = { on: false, lang: "hu-HU", voice: null, last: 0, nextAnimal: 0 };
let audio = null;

function ensureAudio() {
    const Context = window.AudioContext || window.webkitAudioContext;
    if (!Context) return null;
    audio ??= new Context();
    if (audio.state === "suspended") audio.resume();
    return audio;
}

/** One synthesized call: a pitch glide through the given frequencies, optionally low-passed. */
function playCall({ type, freqs, duration, volume, lowpass }) {
    const a = ensureAudio();
    if (!a) return;
    const t0 = a.currentTime;
    const osc = a.createOscillator();
    const gain = a.createGain();
    osc.type = type;
    freqs.forEach((f, i) => {
        const t = t0 + duration * (i / Math.max(1, freqs.length - 1));
        if (i === 0) osc.frequency.setValueAtTime(f, t);
        else osc.frequency.linearRampToValueAtTime(f, t);
    });
    gain.gain.setValueAtTime(0.0001, t0);
    gain.gain.linearRampToValueAtTime(volume, t0 + duration * 0.15);
    gain.gain.exponentialRampToValueAtTime(0.0001, t0 + duration);
    let node = osc;
    if (lowpass) {
        const filter = a.createBiquadFilter();
        filter.type = "lowpass";
        filter.frequency.value = lowpass;
        osc.connect(filter);
        node = filter;
    }
    node.connect(gain).connect(a.destination);
    osc.start(t0);
    osc.stop(t0 + duration + 0.05);
}

const ANIMAL_CALLS = {
    0: { type: "sawtooth", freqs: [150, 120, 130], duration: 0.4, volume: 0.1, lowpass: 700 },   // reindeer
    2: { type: "sawtooth", freqs: [150, 120, 130], duration: 0.4, volume: 0.1, lowpass: 700 },   // tamed reindeer
    1: { type: "triangle", freqs: [320, 560, 480, 300], duration: 1.6, volume: 0.09 },           // wolf howl
    3: { type: "sine", freqs: [1500, 2400, 1800], duration: 0.14, volume: 0.07 },                // lokatepe squeak
    4: { type: "sawtooth", freqs: [85, 70, 62], duration: 0.9, volume: 0.16, lowpass: 320 }      // vezero low bellow
};

/** Now and then an animal on screen makes its call; closer zoom makes it louder. */
function maybeAnimalSound() {
    if (!sound.on || !frame) return;
    const now = performance.now();
    if (now < sound.nextAnimal) return;
    sound.nextAnimal = now + 3000 + Math.random() * 6000;
    const animalCount = frame[5];
    if (animalCount === 0) return;
    const start = 6 + frame[1] * ELF_STRIDE + frame[2] * PILE_STRIDE + frame[3] * BUILDING_STRIDE + frame[4] * FIELD_STRIDE;
    const o = start + Math.floor(Math.random() * animalCount) * ANIMAL_STRIDE;
    const p = toScreen(frame[o + 2] * TILE, frame[o + 3] * TILE);
    if (p.x < 0 || p.y < 0 || p.x > canvas.width || p.y > canvas.height) return;
    const call = ANIMAL_CALLS[frame[o + 4]];
    if (!call) return;
    const loudness = 0.35 + 0.65 * Math.min(1, view.zoom / 3);
    const pitch = 0.9 + Math.random() * 0.2;
    playCall({ ...call, freqs: call.freqs.map(f => f * pitch), volume: call.volume * loudness });
}

export function setSound(on, lang) {
    sound.on = on;
    sound.lang = lang;
    if (on) ensureAudio();
    if (!("speechSynthesis" in window)) return;
    if (!on) {
        speechSynthesis.cancel();
        return;
    }
    const pick = () => {
        const voices = speechSynthesis.getVoices();
        const matching = voices.filter(v => v.lang === lang || v.lang.startsWith(lang.slice(0, 2)));
        // Female voices sound thinner and more elf-like; prefer them when the browser has one.
        sound.voice = matching.find(v => /noemi|female|zira|aria|jenny|hedda|katja/i.test(v.name)) ?? matching[0] ?? null;
    };
    pick();
    speechSynthesis.onvoiceschanged = pick;
}

/** Speaks a word if the elf is audible: selected, or visible on screen while zoomed in. */
function queueVoice(word, elfIndex, pitch, rate) {
    if (!sound.on || !frame || !("speechSynthesis" in window)) return;
    const o = 6 + elfIndex * ELF_STRIDE;
    const selected = frame[o + 7];
    if (!selected) {
        if (view.zoom < 2) return;
        const p = toScreen(frame[o + 2] * TILE, frame[o + 3] * TILE);
        if (p.x < 0 || p.y < 0 || p.x > canvas.width || p.y > canvas.height) return;
    }
    const now = performance.now();
    if (now - sound.last < 350 && !selected) return;
    if (speechSynthesis.pending && !selected) return;
    sound.last = now;
    const utterance = new SpeechSynthesisUtterance(word);
    utterance.lang = sound.lang;
    if (sound.voice) utterance.voice = sound.voice;
    utterance.pitch = Math.max(0, Math.min(2, pitch));
    utterance.rate = Math.max(0.5, Math.min(2, rate));
    utterance.volume = selected ? 1 : 0.7;
    speechSynthesis.speak(utterance);
}

function nightAlpha(hour) {
    if (hour >= 7 && hour <= 18) return 0;
    if (hour >= 21 || hour <= 3) return 0.42;
    if (hour > 18) return 0.42 * (hour - 18) / 3;
    return 0.42 * (7 - hour) / 4;
}

// ---------------------------------------------------------------- Vector icons (world units)

function house(x, y, wall, roof, size) {
    ctx.fillStyle = wall;
    ctx.fillRect(x - size, y - size * 0.2, size * 2, size * 1.2);
    ctx.fillStyle = roof;
    ctx.beginPath();
    ctx.moveTo(x - size * 1.25, y - size * 0.2);
    ctx.lineTo(x, y - size * 1.3);
    ctx.lineTo(x + size * 1.25, y - size * 0.2);
    ctx.fill();
    ctx.fillStyle = "#3b2414";
    ctx.fillRect(x - size * 0.25, y + size * 0.35, size * 0.5, size * 0.65);
}

function drawBuilding(type, x, y, alpha) {
    ctx.globalAlpha = alpha;
    const s = TILE * 0.9;
    switch (type) {
        case 0: // storage
            house(x, y, "#a0703e", "#6b3f1d", s);
            ctx.strokeStyle = "#6b3f1d";
            ctx.lineWidth = 0.6;
            ctx.strokeRect(x - s * 0.8, y, s * 0.45, s * 0.45);
            break;
        case 1: // workshop
            house(x, y, "#7d8fa3", "#c0392b", s);
            ctx.fillStyle = "#ddd";
            ctx.fillRect(x + s * 0.4, y - s * 1.2, s * 0.3, s * 0.6);
            break;
        case 2: // bakery
            house(x, y, "#f3d9b1", "#d98ab0", s);
            ctx.fillStyle = "#555";
            ctx.fillRect(x + s * 0.5, y - s * 1.3, s * 0.3, s * 0.7);
            ctx.fillStyle = "#ffb347";
            ctx.fillRect(x - s * 0.8, y + s * 0.1, s * 0.4, s * 0.35);
            break;
        case 4: // house
            house(x, y, "#c98b52", "#8e3b2f", s * 0.8);
            ctx.fillStyle = "#ffe8a3";
            ctx.fillRect(x + s * 0.25, y, s * 0.3, s * 0.3);
            break;
        case 5: // wall: a watchtower in the village centre
            ctx.fillStyle = "#7c776d";
            ctx.fillRect(x - s * 0.5, y - s * 1.2, s, s * 2.1);
            ctx.fillStyle = "#6a655c";
            for (let i = -1; i <= 1; i++) {
                ctx.fillRect(x + i * s * 0.4 - s * 0.12, y - s * 1.55, s * 0.24, s * 0.35);
            }
            ctx.fillStyle = "#c0392b";
            ctx.fillRect(x - 0.3, y - s * 2.5, 0.6, s * 0.95);
            ctx.fillRect(x, y - s * 2.5, s * 0.6, s * 0.35);
            break;
        case 6: // shrine
            ctx.fillStyle = "#f2ead8";
            ctx.fillRect(x - s * 0.9, y - s * 0.3, s * 1.8, s * 1.2);
            ctx.fillStyle = "#e0c068";
            ctx.beginPath();
            ctx.arc(x, y - s * 0.3, s * 0.9, Math.PI, 0);
            ctx.fill();
            ctx.fillStyle = "#ffd700";
            star(x, y - s * 1.6, s * 0.45);
            ctx.fillStyle = "#b9a07a";
            for (const px of [-0.7, -0.25, 0.2, 0.65]) {
                ctx.fillRect(x + px * s, y - s * 0.2, s * 0.12, s * 1.05);
            }
            break;
        case 7: { // castle
            const c = s * 1.5;
            ctx.fillStyle = "#8a8f99";
            ctx.fillRect(x - c, y - c * 0.6, c * 2, c * 1.5);
            ctx.fillStyle = "#757a84";
            for (const tx of [-1, 1]) {
                ctx.fillRect(x + tx * c - c * 0.35, y - c * 1.3, c * 0.7, c * 2.2);
                for (let i = 0; i < 3; i++) {
                    ctx.fillRect(x + tx * c - c * 0.35 + i * c * 0.27, y - c * 1.5, c * 0.16, c * 0.22);
                }
            }
            ctx.fillStyle = "#3b2414";
            ctx.beginPath();
            ctx.arc(x, y + c * 0.5, c * 0.35, Math.PI, 0);
            ctx.fill();
            ctx.fillRect(x - c * 0.35, y + c * 0.5, c * 0.7, c * 0.4);
            ctx.fillStyle = "#e5484d";
            ctx.fillRect(x - c - 0.2, y - c * 2.1, 0.5, c * 0.8);
            ctx.fillRect(x - c + 0.3, y - c * 2.1, c * 0.5, c * 0.3);
            break;
        }
        default: // Christmas tree
            ctx.fillStyle = "#5a3a1e";
            ctx.fillRect(x - 1, y + s * 0.6, 2, s * 0.5);
            ctx.fillStyle = "#1f7a3a";
            for (let i = 0; i < 3; i++) {
                const w = s * (1.2 - i * 0.3), top = y - s * (0.4 + i * 0.55);
                ctx.beginPath();
                ctx.moveTo(x, top - s * 0.6);
                ctx.lineTo(x + w, top + s * 0.6);
                ctx.lineTo(x - w, top + s * 0.6);
                ctx.fill();
            }
            ctx.fillStyle = "#ffd700";
            star(x, y - s * 2.1, s * 0.35);
            ctx.fillStyle = "#e5484d";
            ctx.beginPath();
            ctx.arc(x - s * 0.4, y + s * 0.1, 0.9, 0, Math.PI * 2);
            ctx.arc(x + s * 0.3, y - s * 0.6, 0.9, 0, Math.PI * 2);
            ctx.fill();
    }
    ctx.globalAlpha = 1;
}

function star(x, y, r) {
    ctx.beginPath();
    for (let i = 0; i < 8; i++) {
        const radius = i % 2 === 0 ? r : r * 0.4;
        const a = i * Math.PI / 4 - Math.PI / 2;
        ctx.lineTo(x + Math.cos(a) * radius, y + Math.sin(a) * radius);
    }
    ctx.closePath();
    ctx.fill();
}

function drawPile(type, x, y) {
    switch (type) {
        case 0: // cookie
            ctx.fillStyle = "#c98a4b";
            ctx.beginPath();
            ctx.arc(x, y, 2.6, 0, Math.PI * 2);
            ctx.fill();
            ctx.fillStyle = "#4a2a12";
            ctx.fillRect(x - 1.2, y - 1, 0.8, 0.8);
            ctx.fillRect(x + 0.6, y + 0.3, 0.8, 0.8);
            break;
        case 1: // berries
            ctx.fillStyle = "#7b3fa8";
            ctx.beginPath();
            ctx.arc(x - 1.5, y, 1.8, 0, Math.PI * 2);
            ctx.arc(x + 1.5, y + 1, 1.8, 0, Math.PI * 2);
            ctx.fill();
            break;
        case 2: // magic
            ctx.fillStyle = "#ffe14d";
            star(x, y, 3.2);
            ctx.fillStyle = "rgba(255,240,150,0.5)";
            star(x + 2.5, y - 2.5, 1.4);
            break;
        case 3: // wood
            ctx.fillStyle = "#8b5a2b";
            ctx.fillRect(x - 3, y - 1.8, 6, 1.6);
            ctx.fillRect(x - 3, y + 0.3, 6, 1.6);
            break;
        case 4: // gift
            ctx.fillStyle = "#d62828";
            ctx.fillRect(x - 2.6, y - 2.6, 5.2, 5.2);
            ctx.fillStyle = "#ffd700";
            ctx.fillRect(x - 0.5, y - 2.6, 1, 5.2);
            ctx.fillRect(x - 2.6, y - 0.5, 5.2, 1);
            break;
        case 6: // mushroom
            ctx.fillStyle = "#f3e7d3";
            ctx.fillRect(x - 0.7, y - 0.5, 1.4, 2.6);
            ctx.fillStyle = "#c0392b";
            ctx.beginPath();
            ctx.arc(x, y - 0.4, 2.4, Math.PI, 0);
            ctx.fill();
            ctx.fillStyle = "#fff";
            ctx.fillRect(x - 1.2, y - 1.6, 0.6, 0.6);
            ctx.fillRect(x + 0.6, y - 1.2, 0.6, 0.6);
            break;
        case 7: // nuts
            ctx.fillStyle = "#9c6b30";
            ctx.beginPath();
            ctx.ellipse(x - 1.2, y + 0.4, 1.4, 1.8, 0.3, 0, Math.PI * 2);
            ctx.ellipse(x + 1.4, y + 0.2, 1.4, 1.8, -0.3, 0, Math.PI * 2);
            ctx.fill();
            ctx.fillStyle = "#6b4520";
            ctx.fillRect(x - 1.6, y - 1.8, 0.8, 0.6);
            ctx.fillRect(x + 1, y - 2, 0.8, 0.6);
            break;
        case 8: // meat
            ctx.fillStyle = "#b5443a";
            ctx.beginPath();
            ctx.ellipse(x - 0.5, y, 2.4, 1.7, -0.4, 0, Math.PI * 2);
            ctx.fill();
            ctx.fillStyle = "#f1e4d0";
            ctx.fillRect(x + 1.2, y - 2, 0.9, 2.2);
            break;
        case 9: // stone
            ctx.fillStyle = "#8d9199";
            ctx.beginPath();
            ctx.moveTo(x - 2.6, y + 1.8);
            ctx.lineTo(x - 1.8, y - 1.4);
            ctx.lineTo(x + 1.4, y - 2);
            ctx.lineTo(x + 2.6, y + 1.6);
            ctx.fill();
            break;
        default: // tool
            ctx.fillStyle = "#8b5a2b";
            ctx.fillRect(x - 0.5, y - 1, 1, 4);
            ctx.fillStyle = "#9aa4ad";
            ctx.fillRect(x - 2.5, y - 2.5, 5, 1.8);
    }
}

function drawField(x, y, growth, wild) {
    if (!wild) {
        ctx.fillStyle = "#7a5634";
        ctx.fillRect(x - TILE / 2 + 0.5, y - TILE / 2 + 0.5, TILE - 1, TILE - 1);
        ctx.fillStyle = "#5e3f22";
        ctx.fillRect(x - TILE / 2 + 0.5, y - 1, TILE - 1, 0.6);
        ctx.fillRect(x - TILE / 2 + 0.5, y + 1.5, TILE - 1, 0.6);
    }
    const size = 1 + growth * 2.6;
    ctx.fillStyle = wild ? "#4c8a3e" : "#3fae4f";
    ctx.beginPath();
    ctx.arc(x - 1, y, size * 0.8, 0, Math.PI * 2);
    ctx.arc(x + 1.2, y - 0.6, size * 0.7, 0, Math.PI * 2);
    ctx.fill();
    if (growth >= 1) {
        ctx.fillStyle = "#c0306b";
        for (const [dx, dy] of [[-1.6, -0.8], [0.8, 0.6], [1.8, -1.6], [-0.4, 1.4]]) {
            ctx.beginPath();
            ctx.arc(x + dx, y + dy, 0.8, 0, Math.PI * 2);
            ctx.fill();
        }
    }
}

function drawAnimal(kind, x, y, direction) {
    const flip = direction < 0 ? -1 : 1;
    ctx.save();
    ctx.translate(x, y);
    ctx.scale(flip, 1);
    if (kind === 1) {
        // Wolf
        ctx.fillStyle = "#5d6168";
        ctx.beginPath();
        ctx.ellipse(0, 0.5, 3.6, 2, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillRect(-3.2, 1.5, 0.9, 2.2);
        ctx.fillRect(2.2, 1.5, 0.9, 2.2);
        ctx.beginPath();
        ctx.moveTo(-3.4, 0);
        ctx.lineTo(-6, -1.2);
        ctx.lineTo(-3.4, 1);
        ctx.fill();
        ctx.beginPath();
        ctx.ellipse(3.8, -1.2, 1.9, 1.4, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.beginPath();
        ctx.moveTo(3.2, -2.2);
        ctx.lineTo(3.6, -4);
        ctx.lineTo(4.3, -2.3);
        ctx.fill();
        ctx.fillStyle = "#ff3b30";
        ctx.fillRect(4.4, -1.6, 0.6, 0.6);
    } else if (kind === 3) {
        // Lokatepe: a round fluffy hopper with long ears and a striped tail.
        const hop = Math.abs(Math.sin(performance.now() / 120 + x)) * 0.8;
        ctx.translate(0, -hop);
        ctx.fillStyle = "#f4f1ea";
        ctx.beginPath();
        ctx.arc(0, 0.6, 2.2, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = "#e8b04a";
        ctx.beginPath();
        ctx.ellipse(0.8, -2.4, 0.6, 1.8, 0.3, 0, Math.PI * 2);
        ctx.ellipse(2, -2.2, 0.6, 1.8, 0.6, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = "#e8b04a";
        ctx.fillRect(-3.4, 0, 1.4, 0.8);
        ctx.fillStyle = "#222";
        ctx.fillRect(1.2, -0.2, 0.5, 0.5);
    } else if (kind === 4) {
        // Vezero: a huge shaggy horned beast.
        ctx.fillStyle = "#4a3426";
        ctx.beginPath();
        ctx.ellipse(0, 0, 5, 3.2, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = "#3a281c";
        for (let i = -4; i <= 3; i += 1.4) {
            ctx.fillRect(i, 2.4, 0.8, 1.6);
        }
        ctx.fillRect(-3.6, 2.5, 1.4, 2.6);
        ctx.fillRect(2.4, 2.5, 1.4, 2.6);
        ctx.beginPath();
        ctx.ellipse(5, -0.6, 2.4, 2, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.strokeStyle = "#e9dfc8";
        ctx.lineWidth = 0.8;
        ctx.beginPath();
        ctx.moveTo(4.4, -2);
        ctx.quadraticCurveTo(3, -4.5, 5.2, -5.2);
        ctx.moveTo(6, -2);
        ctx.quadraticCurveTo(7.6, -4.2, 6.4, -5.4);
        ctx.stroke();
        ctx.fillStyle = "#ffcc33";
        ctx.fillRect(6, -1, 0.6, 0.6);
    } else {
        // Reindeer (kind 2 = tamed, wears a red collar)
        ctx.fillStyle = "#8b5a2b";
        ctx.beginPath();
        ctx.ellipse(0, 0.5, 3.4, 2, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillRect(-2.8, 1.5, 0.8, 2.4);
        ctx.fillRect(2, 1.5, 0.8, 2.4);
        ctx.beginPath();
        ctx.ellipse(3.6, -1.6, 1.5, 1.2, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.strokeStyle = "#d9c3a0";
        ctx.lineWidth = 0.5;
        ctx.beginPath();
        ctx.moveTo(3.2, -2.6);
        ctx.lineTo(2.4, -4.8);
        ctx.moveTo(2.8, -3.8);
        ctx.lineTo(1.6, -4.4);
        ctx.moveTo(3.8, -2.6);
        ctx.lineTo(4.4, -4.8);
        ctx.stroke();
        ctx.fillStyle = kind === 2 ? "#e5484d" : "#3b2414";
        ctx.beginPath();
        ctx.arc(5, -1.6, kind === 2 ? 0.8 : 0.5, 0, Math.PI * 2);
        ctx.fill();
        if (kind === 2) {
            ctx.fillStyle = "#e5484d";
            ctx.fillRect(2.2, -1.2, 1, 1.6);
        }
    }
    ctx.restore();
}

function elfPosition(o, alpha) {
    return {
        x: (frame[o] + (frame[o + 2] - frame[o]) * alpha) * TILE + TILE / 2,
        y: (frame[o + 1] + (frame[o + 3] - frame[o + 1]) * alpha) * TILE + TILE / 2
    };
}

// ---------------------------------------------------------------- Frame

/** Bow at the elf's side; while hunting it points at the prey and arrows fly in a shallow arc. */
function drawBow(x, y, r, shooting, huntX, huntY, seed) {
    const tx = huntX * TILE + TILE / 2, ty = huntY * TILE + TILE / 2;
    const angle = shooting ? Math.atan2(ty - y, tx - x) : -2.2;
    ctx.save();
    // While shooting the bow is held out toward the prey; otherwise it rests at the side.
    ctx.translate(shooting ? x + Math.cos(angle) * (r + 1) : x - r - 1, shooting ? y + Math.sin(angle) * (r + 1) : y);
    ctx.rotate(angle);
    ctx.strokeStyle = "#7a4b22";
    ctx.lineWidth = 0.55;
    ctx.beginPath();
    ctx.arc(0, 0, 2.2, -1, 1);
    ctx.stroke();
    const sx = 2.2 * Math.cos(1), sy = 2.2 * Math.sin(1);
    ctx.strokeStyle = "rgba(240,240,240,0.85)";
    ctx.lineWidth = 0.2;
    ctx.beginPath();
    ctx.moveTo(sx, -sy);
    ctx.lineTo(sx, sy);
    ctx.stroke();
    ctx.restore();

    if (!shooting) return;
    const dx = tx - x, dy = ty - y;
    const dist = Math.hypot(dx, dy);
    if (dist < TILE * 0.8 || dist > TILE * 6) return;
    const phase = (performance.now() / 650 + seed * 0.37) % 1;
    if (phase > 0.5) return; // the bow is being drawn between shots
    const t = phase / 0.5;
    const ax = x + dx * t, ay = y + dy * t - Math.sin(Math.PI * t) * 1.5;
    const ux = dx / dist, uy = dy / dist;
    ctx.strokeStyle = "#6b4a24";
    ctx.lineWidth = 0.45;
    ctx.beginPath();
    ctx.moveTo(ax - ux * 2, ay - uy * 2);
    ctx.lineTo(ax, ay);
    ctx.stroke();
    ctx.fillStyle = "#e8e8e8";
    ctx.beginPath();
    ctx.arc(ax, ay, 0.35, 0, Math.PI * 2);
    ctx.fill();
}

/** Hand tools and little particles that make working elves visibly busy (world space). */
function drawWorkEffect(action, x, y, r, seed) {
    const now = performance.now();
    if (action === 8) {
        // Baking: steam puffs rising above the elf.
        for (let k = 0; k < 3; k++) {
            const ph = (now / 2400 + k / 3 + seed * 0.21) % 1;
            ctx.fillStyle = `rgba(255,255,255,${0.45 * (1 - ph)})`;
            ctx.beginPath();
            ctx.arc(x + Math.sin((ph * 5 + k) * 2) * 0.8, y - r * 2.8 - ph * 5, 0.5 + ph * 0.9, 0, Math.PI * 2);
            ctx.fill();
        }
        return;
    }

    const swing = Math.sin(now / 150 + seed * 1.7);
    const hx = x + r + 0.4, hy = y - r * 0.3;
    const len = action === 14 ? 3.4 : 2.6;
    ctx.save();
    ctx.translate(hx, hy);
    ctx.rotate(-0.9 + swing * 0.75);
    ctx.strokeStyle = "#7a4b22";
    ctx.lineWidth = 0.5;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(0, -len);
    ctx.stroke();
    if (action === 6) {
        // Axe blade
        ctx.fillStyle = "#8a96a3";
        ctx.beginPath();
        ctx.moveTo(0, -len);
        ctx.lineTo(1.4, -len + 0.3);
        ctx.lineTo(1.2, -len + 1.2);
        ctx.closePath();
        ctx.fill();
    } else if (action === 7 || action === 9) {
        // Hammer head
        ctx.fillStyle = "#666";
        ctx.fillRect(-0.9, -len - 0.5, 1.8, 1);
    } else if (action === 14) {
        // Hoe blade
        ctx.fillStyle = "#9a8a70";
        ctx.fillRect(0, -len - 0.2, 1.3, 0.6);
    } else if (action === 19) {
        // Pickaxe head
        ctx.strokeStyle = "#555";
        ctx.lineWidth = 0.6;
        ctx.beginPath();
        ctx.arc(0, -len + 1.6, 1.8, -Math.PI * 0.85, -Math.PI * 0.15);
        ctx.stroke();
    }
    ctx.restore();

    // Impact particles near the bottom of the swing: chips, dust and sparks.
    if (swing > 0.8) {
        const colors = { 6: "#a4713d", 7: "#c9c2b4", 9: "#c9a24b", 14: "#7d6a4e", 19: "#ffd34d" };
        ctx.fillStyle = colors[action] || "#ccc";
        for (let k = 0; k < 2; k++) {
            const a = seed * 2.1 + k * 2.4 + Math.floor(now / 150);
            ctx.beginPath();
            ctx.arc(hx + Math.cos(a) * 1.6, hy + 1.5 + Math.sin(a) * 0.8, 0.3, 0, Math.PI * 2);
            ctx.fill();
        }
    }
}

function draw() {
    if (!running) return;
    requestAnimationFrame(draw);
    if (!ctx || !terrain) return;
    resizeCanvas();

    const nowMs = performance.now();
    stepZoom(Math.min(100, nowMs - (lastDraw || nowMs)));
    lastDraw = nowMs;

    const alpha = frame ? Math.min(1, (performance.now() - frameTime) / frameDuration) : 0;
    const elfCount = frame ? frame[1] : 0, pileCount = frame ? frame[2] : 0, buildingCount = frame ? frame[3] : 0;
    const fieldCount = frame ? frame[4] : 0, animalCount = frame ? frame[5] : 0;
    const elvesStart = 6;
    const pilesStart = elvesStart + elfCount * ELF_STRIDE;
    const buildingsStart = pilesStart + pileCount * PILE_STRIDE;
    const fieldsStart = buildingsStart + buildingCount * BUILDING_STRIDE;
    const animalsStart = fieldsStart + fieldCount * FIELD_STRIDE;

    if (view.follow && frame) {
        for (let e = 0; e < elfCount; e++) {
            const o = elvesStart + e * ELF_STRIDE;
            if (frame[o + 7]) {
                const p = elfPosition(o, alpha);
                view.cx = p.x;
                view.cy = p.y;
                clampView();
            }
        }
    }

    const s = scale(), off = offset();
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.fillStyle = "#0f1a2b";
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.setTransform(s, 0, 0, s, off.x, off.y);
    ctx.imageSmoothingEnabled = view.zoom < 2;
    ctx.drawImage(terrain, 0, 0, width * TILE, height * TILE);
    if (!frame) return;

    for (let b = 0; b < buildingCount; b++) {
        const o = buildingsStart + b * BUILDING_STRIDE;
        const x = frame[o] * TILE + TILE / 2, y = frame[o + 1] * TILE + TILE / 2;
        const type = frame[o + 2], completed = frame[o + 3], progress = frame[o + 4];
        if (completed) {
            ctx.fillStyle = "rgba(120, 80, 40, 0.18)";
            ctx.beginPath();
            ctx.ellipse(x, y + TILE * 0.9, TILE * 1.3, TILE * 0.5, 0, 0, Math.PI * 2);
            ctx.fill();
            drawBuilding(type, x, y, 1);
        } else {
            drawBuilding(type, x, y, 0.25 + 0.5 * progress);
            ctx.fillStyle = "#553";
            ctx.fillRect(x - TILE, y + TILE * 1.2, TILE * 2, 1.5);
            ctx.fillStyle = "#e5b53a";
            ctx.fillRect(x - TILE, y + TILE * 1.2, TILE * 2 * progress, 1.5);
        }
    }

    for (let f = 0; f < fieldCount; f++) {
        const o = fieldsStart + f * FIELD_STRIDE;
        drawField(frame[o] * TILE + TILE / 2, frame[o + 1] * TILE + TILE / 2, frame[o + 2], frame[o + 3]);
    }

    for (let p = 0; p < pileCount; p++) {
        const o = pilesStart + p * PILE_STRIDE;
        drawPile(frame[o + 2], frame[o] * TILE + TILE / 2, frame[o + 1] * TILE + TILE / 2);
    }

    for (let a = 0; a < animalCount; a++) {
        const o = animalsStart + a * ANIMAL_STRIDE;
        const pos = elfPosition(o, alpha);
        drawAnimal(frame[o + 4], pos.x, pos.y, frame[o + 2] - frame[o]);
    }

    // Dashed lines show who is talking to whom.
    ctx.setLineDash([1.5, 1.5]);
    ctx.lineWidth = 0.6;
    ctx.strokeStyle = "rgba(40, 60, 120, 0.7)";
    for (let e = 0; e < elfCount; e++) {
        const o = elvesStart + e * ELF_STRIDE;
        const listener = frame[o + 10];
        if (listener < 0 || !labels[e]) continue;
        const a = elfPosition(o, alpha), b = elfPosition(elvesStart + listener * ELF_STRIDE, alpha);
        ctx.beginPath();
        ctx.moveTo(a.x, a.y);
        ctx.lineTo(b.x, b.y);
        ctx.stroke();
    }
    ctx.setLineDash([]);

    for (let e = 0; e < elfCount; e++) {
        const o = elvesStart + e * ELF_STRIDE;
        const pos = elfPosition(o, alpha);
        const action = frame[o + 11], working = frame[o + 13];
        const flags = frame[o + 8];
        const hasBow = (flags & 2) !== 0;
        const huntX = frame[o + 14], huntY = frame[o + 15];
        const busy = working && (action === 6 || action === 7 || action === 8 || action === 9 || action === 14 || action === 19);
        let x = pos.x;
        let y = pos.y - (busy ? Math.abs(Math.sin(performance.now() / 140 + e)) * 1.2 : 0);
        if (action === 18 && working && !hasBow && huntX >= 0) {
            // Melee hunters lunge toward their prey.
            const dx = huntX * TILE + TILE / 2 - x, dy = huntY * TILE + TILE / 2 - y;
            const d = Math.hypot(dx, dy) || 1;
            const lunge = Math.max(0, Math.sin(performance.now() / 180 + e)) * 1.4;
            x += dx / d * lunge;
            y += dy / d * lunge;
        }
        const hue = frame[o + 4], sleeping = frame[o + 5], ageClass = frame[o + 6], selected = frame[o + 7];
        const r = 3.2 * (ageClass === 2 ? 0.55 : ageClass === 1 ? 0.75 : 1);

        ctx.fillStyle = "#3a8f4a";
        ctx.beginPath();
        ctx.arc(x, y + 1, r, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = "#f6d7b5";
        ctx.beginPath();
        ctx.arc(x, y - r * 0.4, r * 0.7, 0, Math.PI * 2);
        ctx.fill();
        if (view.zoom >= 3) {
            ctx.fillStyle = "#222";
            if (sleeping) {
                ctx.fillRect(x - r * 0.4, y - r * 0.4, r * 0.25, 0.25);
                ctx.fillRect(x + r * 0.15, y - r * 0.4, r * 0.25, 0.25);
            } else {
                ctx.fillRect(x - r * 0.35, y - r * 0.5, 0.45, 0.45);
                ctx.fillRect(x + r * 0.2, y - r * 0.5, 0.45, 0.45);
            }
        }
        ctx.fillStyle = `hsl(${hue}, 75%, 45%)`;
        ctx.beginPath();
        ctx.moveTo(x - r, y - r * 0.6);
        ctx.lineTo(x + r, y - r * 0.6);
        ctx.lineTo(x + r * 0.3, y - r * 2.4);
        ctx.fill();
        ctx.fillStyle = "#fff";
        ctx.beginPath();
        ctx.arc(x + r * 0.3, y - r * 2.4, r * 0.3, 0, Math.PI * 2);
        ctx.fill();

        if ((flags & 1) && !busy) {
            ctx.fillStyle = "#777";
            ctx.fillRect(x + r, y, 1.2, 2.5);
        }
        if (busy) {
            drawWorkEffect(action, x, y, r, e);
        }
        if (hasBow) {
            drawBow(x, y, r, action === 18 && working && huntX >= 0, huntX, huntY, e);
        }
        const carried = frame[o + 12];
        if (carried >= 0) {
            // The item the elf is carrying, held at its side.
            ctx.save();
            ctx.translate(x - r - 1.2, y + 1);
            ctx.scale(0.55, 0.55);
            if (carried === 1) {
                ctx.fillStyle = "#7b3fa8";
                ctx.beginPath();
                ctx.arc(0, 0, 2.2, 0, Math.PI * 2);
                ctx.fill();
            } else {
                drawPile(carried, 0, 0);
            }
            ctx.restore();
        }
        if (selected) {
            ctx.strokeStyle = "#ffcc00";
            ctx.lineWidth = 1.2;
            ctx.beginPath();
            ctx.arc(x, y - 1, r + 3, 0, Math.PI * 2);
            ctx.stroke();
        }
    }

    // Screen-space overlays stay crisp and readable at any zoom level.
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    const night = nightAlpha(frame[0]);
    if (night > 0) {
        ctx.fillStyle = `rgba(10, 18, 60, ${night})`;
        ctx.fillRect(0, 0, canvas.width, canvas.height);
    }

    const dpr = devicePixelRatio;
    ctx.textAlign = "center";
    ctx.textBaseline = "middle";

    // Village and town names, written in the elves' own words.
    for (let i = 0; i < settlementNames.length; i++) {
        const p = toScreen(settlementData[i * 3] * TILE + TILE / 2, (settlementData[i * 3 + 1] - 4) * TILE);
        const town = settlementData[i * 3 + 2] === 1;
        ctx.font = `bold ${(town ? 14 : 12) * dpr}px Georgia, serif`;
        const text = `${town ? "♜" : "⌂"} ${settlementNames[i]}`;
        const tw = ctx.measureText(text).width + 12 * dpr;
        ctx.fillStyle = "rgba(60, 30, 10, 0.7)";
        ctx.beginPath();
        ctx.roundRect(p.x - tw / 2, p.y - 10 * dpr, tw, 20 * dpr, 6 * dpr);
        ctx.fill();
        ctx.fillStyle = "#ffe9b0";
        ctx.fillText(text, p.x, p.y);
    }

    for (let e = 0; e < elfCount; e++) {
        const o = elvesStart + e * ELF_STRIDE;
        const w = elfPosition(o, alpha);
        const p = toScreen(w.x, w.y);
        if (p.x < -50 || p.y < -50 || p.x > canvas.width + 50 || p.y > canvas.height + 50) continue;
        const selected = frame[o + 7];
        const action = frame[o + 11];
        if (frame[o + 5] && view.zoom >= 2) {
            ctx.globalAlpha = Math.min(1, (view.zoom - 2) / 0.4);
            ctx.font = `${9 * dpr}px sans-serif`;
            ctx.fillStyle = "#cfe0ff";
            ctx.fillText("z z", p.x + 10 * dpr, p.y - 12 * dpr);
            ctx.globalAlpha = 1;
        } else if (action !== 0 && action !== 3) {
            const badge = (5 + 2 * Math.min(1, Math.max(0, view.zoom - 1.6) / 0.8)) * dpr;
            drawActivityBadge(action, p.x + 3.2 * scale() + badge * 0.6, p.y - 3.2 * scale() * 1.6, badge);
        }
        const nameY = p.y + 4 * scale();
        const nameFade = selected ? 1 : Math.min(1, Math.max(0, (view.zoom - 2.1) / 0.6));
        if (nameFade > 0) {
            ctx.globalAlpha = nameFade;
            const name = names[e];
            ctx.font = `${selected ? "bold " : ""}${10 * dpr}px sans-serif`;
            const tw = ctx.measureText(name).width + 6 * dpr;
            ctx.fillStyle = selected ? "rgba(0,0,0,0.75)" : "rgba(0,0,0,0.45)";
            ctx.fillRect(p.x - tw / 2, nameY, tw, 13 * dpr);
            ctx.fillStyle = selected ? "#ffcc00" : "#fff";
            ctx.fillText(name, p.x, nameY + 6.5 * dpr);
            ctx.globalAlpha = 1;
        }
        const activityFade = selected ? 1 : Math.min(1, Math.max(0, (view.zoom - 3.1) / 0.6));
        if (activityFade > 0 && activities[e]) {
            ctx.globalAlpha = activityFade;
            ctx.font = `italic ${9 * dpr}px sans-serif`;
            const tw = ctx.measureText(activities[e]).width + 6 * dpr;
            ctx.fillStyle = "rgba(20,40,70,0.7)";
            ctx.fillRect(p.x - tw / 2, nameY + 14 * dpr, tw, 12 * dpr);
            ctx.fillStyle = "#d8e8ff";
            ctx.fillText(activities[e], p.x, nameY + 20 * dpr);
            ctx.globalAlpha = 1;
        }
        if (labels[e]) {
            drawBubble(p.x, p.y - (4 + 3.2 * 2.4 * scale() / dpr) * dpr - 6 * dpr, labels[e], dpr, view.zoom);
        }
    }
}

/** Small round badge with a pictogram of what the elf is doing (screen space, s = radius). */
function drawActivityBadge(action, x, y, s) {
    ctx.save();
    ctx.translate(x, y);
    ctx.fillStyle = "rgba(255,255,255,0.92)";
    ctx.strokeStyle = "rgba(40,50,70,0.6)";
    ctx.lineWidth = s * 0.12;
    ctx.beginPath();
    ctx.arc(0, 0, s, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();
    const u = s / 10;
    ctx.lineCap = "round";
    const line = (color, width, points) => {
        ctx.strokeStyle = color;
        ctx.lineWidth = width * u;
        ctx.beginPath();
        ctx.moveTo(points[0] * u, points[1] * u);
        for (let i = 2; i < points.length; i += 2) ctx.lineTo(points[i] * u, points[i + 1] * u);
        ctx.stroke();
    };
    const dot = (color, px, py, radius) => {
        ctx.fillStyle = color;
        ctx.beginPath();
        ctx.arc(px * u, py * u, radius * u, 0, Math.PI * 2);
        ctx.fill();
    };
    switch (action) {
        case 1: // explore: compass
            line("#555", 1.2, [0, -6, 0, 6]);
            line("#c0392b", 2.4, [0, -6, 0, 0]);
            line("#555", 1.2, [-6, 0, 6, 0]);
            break;
        case 2: // looking for food: apple
            dot("#d63a2f", 0, 1.5, 5);
            line("#3a7a2a", 1.8, [0, -3, 2.5, -6]);
            break;
        case 4: // chatting: speech dots
            dot("#4a6fa5", -4, 0, 1.6); dot("#4a6fa5", 0, 0, 1.6); dot("#4a6fa5", 4, 0, 1.6);
            break;
        case 5: // gathering: star
            ctx.fillStyle = "#e5b100";
            star(0, 0, 6 * u);
            break;
        case 6: // chopping: axe
            line("#7a4b22", 2, [-4, 6, 3, -4]);
            ctx.fillStyle = "#8a96a3";
            ctx.fillRect(1 * u, -7 * u, 5 * u, 5 * u);
            break;
        case 7: // building: hammer
            line("#7a4b22", 2, [-4, 6, 2, -2]);
            ctx.fillStyle = "#666";
            ctx.fillRect(-1 * u, -6 * u, 8 * u, 4 * u);
            break;
        case 8: // baking: cookie
            dot("#c98a4b", 0, 0, 5.5);
            dot("#4a2a12", -2, -1.5, 1); dot("#4a2a12", 2, 1, 1); dot("#4a2a12", -1, 2.5, 1);
            break;
        case 9: // crafting: wrench
            line("#6b7480", 2.4, [-5, 5, 3, -3]);
            dot("#6b7480", 4, -4, 2.6);
            dot("#fff", 4.8, -4.8, 1.2);
            break;
        case 10: // storing: box
            ctx.fillStyle = "#a0703e";
            ctx.fillRect(-5 * u, -3 * u, 10 * u, 8 * u);
            line("#6b3f1d", 1, [-5, -3, 0, -6, 5, -3]);
            break;
        case 11: // picking up: down arrow
            line("#2e7d32", 2.2, [0, -6, 0, 5]);
            line("#2e7d32", 2.2, [-4, 1, 0, 5, 4, 1]);
            break;
        case 12: // giving a gift
            ctx.fillStyle = "#d62828";
            ctx.fillRect(-5 * u, -4 * u, 10 * u, 9 * u);
            ctx.fillStyle = "#ffd700";
            ctx.fillRect(-1 * u, -4 * u, 2 * u, 9 * u);
            break;
        case 13: // following parent: heart
            dot("#e74c6c", -2.4, -1.5, 3); dot("#e74c6c", 2.4, -1.5, 3);
            ctx.fillStyle = "#e74c6c";
            ctx.beginPath();
            ctx.moveTo(-5.2 * u, -0.5 * u);
            ctx.lineTo(0, 6 * u);
            ctx.lineTo(5.2 * u, -0.5 * u);
            ctx.fill();
            break;
        case 14: // farming: sprout
            line("#3a8f3a", 1.8, [0, 6, 0, -2]);
            dot("#4caf50", -3, -3, 2.6); dot("#4caf50", 3, -4, 2.6);
            line("#7a5634", 2, [-6, 6, 6, 6]);
            break;
        case 15: // feeding a reindeer: carrot
            line("#e67e22", 3.2, [-4, 5, 3, -3]);
            line("#3a8f3a", 1.4, [3, -3, 6, -6]);
            break;
        case 16: // fleeing
            line("#c0392b", 2.6, [0, -6, 0, 2]);
            dot("#c0392b", 0, 5.5, 1.4);
            break;
        case 17: // defending: shield
            ctx.fillStyle = "#4a6fa5";
            ctx.beginPath();
            ctx.moveTo(-5 * u, -5 * u);
            ctx.lineTo(5 * u, -5 * u);
            ctx.lineTo(4 * u, 2 * u);
            ctx.lineTo(0, 6 * u);
            ctx.lineTo(-4 * u, 2 * u);
            ctx.fill();
            break;
        case 18: // hunting: spear
            line("#7a4b22", 1.6, [-6, 6, 4, -4]);
            ctx.fillStyle = "#6b7480";
            ctx.beginPath();
            ctx.moveTo(6.5 * u, -6.5 * u);
            ctx.lineTo(2.5 * u, -4.5 * u);
            ctx.lineTo(4.5 * u, -2.5 * u);
            ctx.fill();
            break;
        case 19: // mining: pickaxe
            line("#7a4b22", 2, [-4, 6, 2, -2]);
            line("#6b7480", 2, [-4, -5, 1, -4, 6, 0]);
            break;
    }
    ctx.restore();
}

function drawBubble(x, y, text, dpr, zoom) {
    const size = Math.min(15, 9 + zoom) * dpr;
    ctx.font = `italic ${size}px sans-serif`;
    const w = ctx.measureText(text).width + 8 * dpr;
    const h = size + 6 * dpr;
    ctx.fillStyle = "rgba(255,255,255,0.95)";
    ctx.strokeStyle = "rgba(60,60,80,0.7)";
    ctx.lineWidth = dpr;
    ctx.beginPath();
    ctx.roundRect(x - w / 2, y - h / 2, w, h, 5 * dpr);
    ctx.moveTo(x - 3 * dpr, y + h / 2);
    ctx.lineTo(x, y + h / 2 + 4 * dpr);
    ctx.lineTo(x + 3 * dpr, y + h / 2);
    ctx.fill();
    ctx.stroke();
    ctx.fillStyle = "#223";
    ctx.fillText(text, x, y);
}

// ---------------------------------------------------------------- Charts

export function drawChart(chartCanvas, series) {
    if (!chartCanvas) return;
    const c = chartCanvas.getContext("2d");
    const dpr = window.devicePixelRatio || 1;
    const w = chartCanvas.width = chartCanvas.clientWidth * dpr;
    const h = chartCanvas.height = chartCanvas.clientHeight * dpr;
    c.clearRect(0, 0, w, h);
    const pad = 4 * dpr;

    series.forEach((s, index) => {
        const values = s.values;
        c.fillStyle = s.color;
        c.font = `${10 * dpr}px sans-serif`;
        c.textAlign = "left";
        const last = values.length ? values[values.length - 1] : 0;
        c.fillText(`${s.label}: ${Math.round(last * 100) / 100}`, pad + 2, pad + 11 * dpr * (index + 1));
        if (values.length < 2) return;
        const max = Math.max(s.max ?? 0, ...values, 1);
        c.strokeStyle = s.color;
        c.lineWidth = 1.5 * dpr;
        c.beginPath();
        values.forEach((v, i) => {
            const x = pad + (w - pad * 2) * i / (values.length - 1);
            const y = h - pad - (h - pad * 2) * v / max;
            if (i === 0) c.moveTo(x, y); else c.lineTo(x, y);
        });
        c.stroke();
    });
}

// ---------------------------------------------------------------- Persistence
// Saves go to IndexedDB (localStorage quota is too small for large worlds).
// Legacy localStorage entries are migrated automatically on first load.

const dbName = "santas-workshop";
const storeName = "saves";
let dbPromise = null;

function openDb() {
    if (!dbPromise) {
        dbPromise = new Promise((resolve, reject) => {
            const request = indexedDB.open(dbName, 1);
            request.onupgradeneeded = () => request.result.createObjectStore(storeName);
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
        dbPromise.catch(() => { dbPromise = null; });
    }
    return dbPromise;
}

function withStore(mode, action) {
    return openDb().then(db => new Promise((resolve, reject) => {
        const tx = db.transaction(storeName, mode);
        const request = action(tx.objectStore(storeName));
        tx.oncomplete = () => resolve(request.result);
        tx.onabort = tx.onerror = () => reject(tx.error);
    }));
}

export async function save(key, json) {
    try {
        await withStore("readwrite", store => store.put(json, key));
        localStorage.removeItem(key);
        return true;
    } catch {
        // Fall back to localStorage if IndexedDB is unavailable (small saves may still fit).
        try {
            localStorage.setItem(key, json);
            return true;
        } catch {
            return false;
        }
    }
}

export async function load(key) {
    try {
        const value = await withStore("readonly", store => store.get(key));
        if (value !== undefined && value !== null) {
            return value;
        }
        // Migrate a legacy localStorage entry into IndexedDB.
        const legacy = localStorage.getItem(key);
        if (legacy !== null) {
            try {
                await withStore("readwrite", store => store.put(legacy, key));
                localStorage.removeItem(key);
            } catch {
                // Keep the legacy copy if migration fails.
            }
        }
        return legacy;
    } catch {
        return localStorage.getItem(key);
    }
}

export async function remove(key) {
    try {
        await withStore("readwrite", store => store.delete(key));
    } catch {
        // Ignore: fall through to localStorage cleanup.
    }
    localStorage.removeItem(key);
}
