// Dice Throw: the dice fly in from outside the window, bounce off at least one edge and land on their slots.
// The flying dice are copies drawn over the page; the slots themselves are shown and hidden by Blazor.

(function () {
    const DICE_PATH = '_content/2d6-dungeon.UI/dice/';
    const soundSettingKey = 'diceSoundEffects';
    const flightShare = 0.82;       // part of a die's time spent flying, the rest is the settling hop
    const startScale = 1.7;
    const wallMargin = 0.65;        // distance from a die's centre to the wall it hits, in dice
    const spinDegrees = 720;
    const faceChangeMs = 80;
    const reducedMotionMs = 600;    // same length as the in-place roll animation

    let current = null;             // the throw in progress
    let flyingDice = [];            // images added to the page, removed by clear()
    let flyingOwner = null;         // who threw them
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
        // A slot scrolled out of the window would put the bounces outside it too.
        const images = [{
            x: Math.min(walls.Right, Math.max(walls.Left, target.x)),
            y: Math.min(walls.Bottom, Math.max(walls.Top, target.y))
        }];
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

    // The point outside the window the dice come from: one per Throw, as they leave the same hand.
    function pickStart(startEdge) {
        return {
            edge: startEdge || (Math.random() < 0.5 ? 'Bottom' : 'Right'),
            // Towards the bottom right corner, where someone at the table would throw from.
            along: 0.4 + Math.random() * 0.5
        };
    }

    function startPoint(origin, index, size) {
        const width = document.documentElement.clientWidth;
        const height = document.documentElement.clientHeight;
        const outside = size * startScale * 0.75;      // clears the corners of a spinning die
        const spread = index * size * startScale;      // side by side
        switch (origin.edge) {
            case 'Left': return { x: -outside, y: height * origin.along - spread };
            case 'Right': return { x: width + outside, y: height * origin.along - spread };
            case 'Top': return { x: width * origin.along - spread, y: -outside };
            default: return { x: width * origin.along - spread, y: height + outside };
        }
    }

    const oppositeEdge = { Left: 'Right', Right: 'Left', Top: 'Bottom', Bottom: 'Top' };

    // Every die bounces at least once, where it can be seen: not as soon as it enters, nor right on its slot.
    function pickBounces(requested, origin, start, target, size) {
        if (requested.length > 0 && requested[0] !== origin.edge) return requested;

        const walls = wallsFor(size * wallMargin);
        const visible = Object.keys(walls).filter(edge => {
            if (edge === origin.edge) return false;
            const bounce = pathPoints(start, target, [edge], walls)[1];
            const inWindow = bounce.x >= walls.Left - 1 && bounce.x <= walls.Right + 1
                && bounce.y >= walls.Top - 1 && bounce.y <= walls.Bottom + 1;
            return inWindow
                && Math.hypot(bounce.x - start.x, bounce.y - start.y) > 5 * size
                && Math.hypot(bounce.x - target.x, bounce.y - target.y) > size;
        });
        return [visible[Math.floor(Math.random() * visible.length)] || oppositeEdge[origin.edge]];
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
        return `${DICE_PATH}${color}-dice${face}.png`;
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
        const points = pathPoints(startPoint(thrown.origin, die.index, size), target, die.bounces, wallsFor(size * wallMargin));

        place(die, pointAlong(points, progress), size);
        const scale = startScale - (startScale - 1) * progress;
        die.image.style.transform = `rotate(${spinDegrees * (1 - progress)}deg) scale(${scale})`;
        if (local >= 0) tumble(die, local);

        // The sound starts at the first impact.
        if (local >= 0) {
            const lengths = segmentLengths(points);
            const total = lengths.reduce((sum, length) => sum + length, 0);
            if (progress >= lengths[0] / total) playSound(thrown);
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
            removeDice();
        }
        thrown.resolve(landed);
    }

    function start(owner, dice, options) {
        if (current) finish(current, false);
        removeDice();

        const slots = dice.map(die => document.getElementById(die.elementId));
        if (slots.length === 0 || slots.some(slot => !slot)) return Promise.resolve(true);

        flyingOwner = owner;
        slots.forEach(slot => slot.scrollIntoView({ block: 'nearest', inline: 'nearest' }));

        const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        const total = reducedMotion ? reducedMotionMs : options.durationMs;
        const stagger = reducedMotion ? 0 : options.staggerMs;
        const duration = Math.max(1, total - stagger * (dice.length - 1));
        const origin = pickStart(options.startEdge);

        return new Promise(resolve => {
            const thrown = {
                resolve,
                reducedMotion,
                owner,
                origin,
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

                    const slot = slots[i].getBoundingClientRect();
                    const target = { x: slot.left + slot.width / 2, y: slot.top + slot.height / 2 };
                    const bounces = pickBounces(options.bounces, origin, startPoint(origin, i, slot.width), target, slot.width);

                    return { ...die, image, slot: slots[i], index: i, delay: stagger * i, duration, bounces };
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

    function removeDice() {
        flyingDice.forEach(image => image.remove());
        flyingDice = [];
        flyingOwner = null;
    }

    function clear(owner) {
        if (flyingOwner === owner) removeDice();
    }

    function cancel(owner) {
        if (current?.owner === owner) finish(current, false);
    }

    window.diceThrow = { start, clear, cancel, isSoundEnabled, setSoundEnabled };
})();
