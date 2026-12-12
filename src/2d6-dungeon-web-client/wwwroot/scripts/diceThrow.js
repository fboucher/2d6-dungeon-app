// Dice Throw: the dice fly in from a corner of the window, bounce off edges and land on their slots.
// The flying dice are copies drawn over the page; the slots themselves are shown and hidden by Blazor.

(function () {
    const soundSettingKey = 'diceSoundEffects';
    const flightShare = 0.82;       // part of a die's time spent flying, the rest is the settling hop
    const startScale = 1.7;
    const spinDegrees = 720;
    const faceChangeMs = 80;
    const reducedMotionMs = 600;    // same length as the in-place roll animation

    let current = null;             // the throw in progress
    let flyingDice = [];            // images added to the page, removed by clear()
    let audioContext = null;
    const sounds = new Map();

    // ---- Sound ----

    // Browsers only allow audio once the player has interacted with the page.
    function unlockAudio() {
        const Context = window.AudioContext || window.webkitAudioContext;
        if (!Context) return;
        audioContext = audioContext || new Context();
        if (audioContext.state === 'suspended') audioContext.resume();
    }
    document.addEventListener('pointerdown', unlockAudio, true);
    document.addEventListener('keydown', unlockAudio, true);

    function isSoundEnabled() {
        try {
            return localStorage.getItem(soundSettingKey) !== 'off';
        } catch {
            return true;
        }
    }

    function setSoundEnabled(enabled) {
        try {
            localStorage.setItem(soundSettingKey, enabled ? 'on' : 'off');
        } catch {
            // Storage unavailable: the choice cannot be remembered.
        }
    }

    function loadSound(url) {
        if (!url || !audioContext || !isSoundEnabled()) return null;
        if (!sounds.has(url)) {
            sounds.set(url, fetch(url)
                .then(response => response.ok ? response.arrayBuffer() : Promise.reject(response.status))
                .then(data => audioContext.decodeAudioData(data))
                .catch(() => { sounds.delete(url); return null; }));
        }
        return sounds.get(url);
    }

    function playSound(thrown) {
        if (thrown.soundPlayed) return;
        thrown.soundPlayed = true;
        thrown.sound?.then(buffer => {
            if (!buffer || thrown.cancelled) return;
            thrown.source = audioContext.createBufferSource();
            thrown.source.buffer = buffer;
            thrown.source.connect(audioContext.destination);
            thrown.source.start();
        });
    }

    // ---- Flight path ----

    function wallsFor(margin) {
        const width = document.documentElement.clientWidth;
        const height = document.documentElement.clientHeight;
        return { Left: margin, Right: width - margin, Top: margin, Bottom: height - margin };
    }

    function axisOf(edge) {
        return edge === 'Left' || edge === 'Right' ? 'x' : 'y';
    }

    function mirror(point, edge, walls) {
        const axis = axisOf(edge);
        return { ...point, [axis]: 2 * walls[edge] - point[axis] };
    }

    // Reflects the target through each wall, then aims at those images in turn,
    // so every bounce leaves the wall at the angle it arrived.
    function pathPoints(start, target, bounces, walls) {
        const images = [target];
        for (let i = bounces.length - 1; i >= 0; i--) {
            images.unshift(mirror(images[0], bounces[i], walls));
        }

        const points = [start];
        let from = start;
        bounces.forEach((edge, i) => {
            const axis = axisOf(edge);
            const span = images[i][axis] - from[axis];
            const t = span === 0 ? 0.5 : Math.min(1, Math.max(0, (walls[edge] - from[axis]) / span));
            from = {
                x: from.x + (images[i].x - from.x) * t,
                y: from.y + (images[i].y - from.y) * t
            };
            points.push(from);
        });
        points.push(target);
        return points;
    }

    function segmentLengths(points) {
        return points.slice(1).map((p, i) => Math.hypot(p.x - points[i].x, p.y - points[i].y));
    }

    function pointAlong(points, progress) {
        const lengths = segmentLengths(points);
        let distance = progress * lengths.reduce((sum, length) => sum + length, 0);
        for (let i = 0; i < lengths.length; i++) {
            if (distance <= lengths[i] || i === lengths.length - 1) {
                const t = lengths[i] === 0 ? 1 : Math.min(1, distance / lengths[i]);
                return {
                    x: points[i].x + (points[i + 1].x - points[i].x) * t,
                    y: points[i].y + (points[i + 1].y - points[i].y) * t
                };
            }
            distance -= lengths[i];
        }
    }

    // ---- Animation ----

    function faceUrl(color, face) {
        return `dice/${color}-dice${face}.png`;
    }

    function showFace(die, face) {
        const url = faceUrl(die.color, face);
        if (die.image.getAttribute('src') !== url) die.image.src = url;
    }

    function tumble(die, elapsed) {
        const step = Math.floor(elapsed / faceChangeMs);
        if (step !== die.step) {
            die.step = step;
            showFace(die, Math.floor(Math.random() * 6) + 1);
        }
    }

    function place(die, centre, size) {
        die.image.style.width = die.image.style.height = `${size}px`;
        die.image.style.left = `${centre.x - size / 2}px`;
        die.image.style.top = `${centre.y - size / 2}px`;
    }

    // Returns false when the slot is no longer on screen.
    function drawDie(thrown, die, elapsed) {
        const slot = die.slot.getBoundingClientRect();   // read every frame: the page may scroll
        if (!die.slot.isConnected || slot.width === 0) return false;

        const size = slot.width;
        const target = { x: slot.left + size / 2, y: slot.top + size / 2 };
        const local = elapsed - die.delay;
        const u = Math.min(1, Math.max(0, local / die.duration));

        die.image.style.visibility = local < 0 ? 'hidden' : 'visible';

        if (thrown.reducedMotion) {
            place(die, target, size);
            if (u < 1) tumble(die, local); else showFace(die, die.face);
            return true;
        }

        if (u >= flightShare) {
            const hop = (u - flightShare) / (1 - flightShare);
            place(die, { x: target.x, y: target.y - Math.sin(Math.PI * hop) * size * 0.35 }, size);
            die.image.style.transform = 'none';
            showFace(die, die.face);
            return true;
        }

        const flown = u / flightShare;
        const progress = 1 - Math.pow(1 - flown, 1.5);   // slows down as it arrives
        const walls = wallsFor(size * 0.65);
        const inset = size * startScale / 2;
        const corner = wallsFor(inset);
        const start = {
            x: thrown.startCorner.endsWith('Left') ? corner.Left : corner.Right,
            y: thrown.startCorner.startsWith('Top') ? corner.Top : corner.Bottom
        };
        const points = pathPoints(start, target, die.bounces, walls);

        place(die, pointAlong(points, progress), size);
        const scale = startScale - (startScale - 1) * progress;
        die.image.style.transform = `rotate(${spinDegrees * (1 - progress)}deg) scale(${scale})`;
        if (local >= 0) tumble(die, local);

        // The sound starts at the first impact.
        if (local >= 0) {
            const lengths = segmentLengths(points);
            const total = lengths.reduce((sum, length) => sum + length, 0);
            const firstImpact = die.bounces.length === 0 ? 0 : lengths[0] / total;
            if (progress >= firstImpact) playSound(thrown);
        }
        return true;
    }

    function finish(thrown, landed) {
        if (current !== thrown) return;
        current = null;
        cancelAnimationFrame(thrown.frame);
        clearTimeout(thrown.timeout);
        if (landed) {
            playSound(thrown);
            thrown.dice.forEach(die => {
                drawDie(thrown, die, die.delay + die.duration);
                die.image.classList.remove('dice-rolling');
            });
        } else {
            thrown.cancelled = true;
            thrown.source?.stop();
            clear();
        }
        thrown.resolve(landed);
    }

    function start(dice, options) {
        cancel();
        clear();

        const slots = dice.map(die => document.getElementById(die.elementId));
        if (slots.some(slot => !slot)) return Promise.resolve(true);

        const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        const total = reducedMotion ? reducedMotionMs : options.durationMs;
        const stagger = reducedMotion ? 0 : options.staggerMs;
        const duration = Math.max(1, total - stagger * (dice.length - 1));

        return new Promise(resolve => {
            const thrown = {
                resolve,
                reducedMotion,
                startCorner: options.startCorner,
                sound: loadSound(options.soundUrl),
                dice: dice.map((die, i) => {
                    for (let face = 1; face <= 6; face++) new Image().src = faceUrl(die.color, face);

                    const image = document.createElement('img');
                    image.className = reducedMotion ? 'dice-thrown dice-rolling' : 'dice-thrown';
                    image.alt = '';
                    image.src = faceUrl(die.color, die.face);
                    image.style.visibility = 'hidden';
                    document.body.appendChild(image);
                    flyingDice.push(image);

                    return { ...die, image, slot: slots[i], delay: stagger * i, duration };
                })
            };
            current = thrown;
            if (reducedMotion) playSound(thrown);

            const startedAt = performance.now();
            const step = now => {
                const elapsed = Math.max(0, now - startedAt);
                const onScreen = thrown.dice.every(die => drawDie(thrown, die, elapsed));
                if (!onScreen || elapsed >= total) {
                    finish(thrown, true);
                } else {
                    thrown.frame = requestAnimationFrame(step);
                }
            };
            thrown.frame = requestAnimationFrame(step);

            // Animation frames pause in background tabs; don't leave the caller waiting.
            thrown.timeout = setTimeout(() => finish(thrown, true), total + 500);
        });
    }

    function clear() {
        flyingDice.forEach(image => image.remove());
        flyingDice = [];
    }

    function cancel() {
        if (current) finish(current, false);
    }

    window.diceThrow = { start, clear, cancel, isSoundEnabled, setSoundEnabled };
})();
