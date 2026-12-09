// Santa's Workshop canvas renderer. C# pushes compact snapshots; this module interpolates and draws them.
// World coordinates are in "units" of TILE per tile; the view transform handles zoom and panning.

const TILE = 8;
const TERRAIN_RES = 16;
const ELF_STRIDE = 11;
const PILE_STRIDE = 4;
const BUILDING_STRIDE = 5;
const FIELD_STRIDE = 4;
const ANIMAL_STRIDE = 5;
const MIN_ZOOM = 1;
const MAX_ZOOM = 6;

const TILE_COLORS = ["#eef3f9", "#2f6b3f", "#bfe3f4", "#eef3f9", "#eef3f9", "#eef3f9", "#eef3f9"];

let canvas, ctx, terrain, dotnet;
let width = 100, height = 100;
let frame = null, frameTime = 0, frameDuration = 1000;
let labels = [], names = [];
let running = false;

const view = { zoom: 1, cx: 400, cy: 400, follow: false };
const drag = { active: false, moved: false, x: 0, y: 0 };

export function init(canvasElement, dotnetRef) {
    canvas = canvasElement;
    ctx = canvas.getContext("2d");
    dotnet = dotnetRef;
    view.cx = width * TILE / 2;
    view.cy = height * TILE / 2;

    canvas.addEventListener("wheel", e => {
        e.preventDefault();
        const factor = e.deltaY < 0 ? 1.12 : 1 / 1.12;
        zoomAt(factor, e.offsetX * devicePixelRatio, e.offsetY * devicePixelRatio);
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
    zoomAt(factor, canvas.width / 2, canvas.height / 2);
}

export function resetView() {
    view.zoom = 1;
    view.cx = width * TILE / 2;
    view.cy = height * TILE / 2;
}

export function setFollow(follow) {
    view.follow = follow;
    if (follow && view.zoom < 2.5) view.zoom = 2.5;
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

function zoomAt(factor, sx, sy) {
    const before = toWorld(sx, sy);
    view.zoom = Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, view.zoom * factor));
    const after = toWorld(sx, sy);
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
            if (type === 0 || type > 2) {
                t.fillStyle = `rgba(160, 180, 210, ${0.04 + shade / 200})`;
                t.fillRect(x * T, y * T, T, T);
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

function draw() {
    if (!running) return;
    requestAnimationFrame(draw);
    if (!ctx || !terrain) return;
    resizeCanvas();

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
        const { x, y } = elfPosition(o, alpha);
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

        if (frame[o + 8]) {
            ctx.fillStyle = "#777";
            ctx.fillRect(x + r, y, 1.2, 2.5);
        }
        if (frame[o + 9]) {
            ctx.fillStyle = "#d22";
            ctx.fillRect(x - r - 2, y, 2.2, 2.2);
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
    for (let e = 0; e < elfCount; e++) {
        const o = elvesStart + e * ELF_STRIDE;
        const w = elfPosition(o, alpha);
        const p = toScreen(w.x, w.y);
        if (p.x < -50 || p.y < -50 || p.x > canvas.width + 50 || p.y > canvas.height + 50) continue;
        const selected = frame[o + 7];
        if (frame[o + 5] && view.zoom >= 2) {
            ctx.font = `${9 * dpr}px sans-serif`;
            ctx.fillStyle = "#cfe0ff";
            ctx.fillText("z z", p.x + 10 * dpr, p.y - 12 * dpr);
        }
        if (view.zoom >= 2.5 || selected) {
            const name = names[e];
            ctx.font = `${selected ? "bold " : ""}${10 * dpr}px sans-serif`;
            const tw = ctx.measureText(name).width + 6 * dpr;
            ctx.fillStyle = selected ? "rgba(0,0,0,0.75)" : "rgba(0,0,0,0.45)";
            ctx.fillRect(p.x - tw / 2, p.y + 4 * scale() / dpr * dpr, tw, 13 * dpr);
            ctx.fillStyle = selected ? "#ffcc00" : "#fff";
            ctx.fillText(name, p.x, p.y + 4 * scale() / dpr * dpr + 6.5 * dpr);
        }
        if (labels[e]) {
            drawBubble(p.x, p.y - (4 + 3.2 * 2.4 * scale() / dpr) * dpr - 6 * dpr, labels[e], dpr, view.zoom);
        }
    }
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

export function save(key, json) {
    try {
        localStorage.setItem(key, json);
        return true;
    } catch {
        return false;
    }
}

export function load(key) {
    return localStorage.getItem(key);
}

export function remove(key) {
    localStorage.removeItem(key);
}
