// A browser as small as canvasTools.js needs it: one map canvas, events, frames and a
// drawing context that records the rectangles it fills.
class Element {
  constructor(tag, classes = []) {
    this.tag = tag;
    this.classes = classes;
    this.isConnected = true;
  }

  // Selector lists of tags, classes and [contenteditable], as the script uses them.
  matches(selectors) {
    return selectors.split(',').some(selector => {
      if (selector.startsWith('[contenteditable]')) return this.contentEditable === true;
      const [tag, ...classes] = selector.trim().split('.');
      return tag === this.tag && classes.every(name => this.classes.includes(name));
    });
  }
}

class Canvas extends Element {
  constructor(cssWidth, cssHeight, classes) {
    super('canvas', classes);
    this.cssWidth = cssWidth;
    this.cssHeight = cssHeight;
    this.width = 300;
    this.height = 150;
    this.style = {};
    this.rectangles = [];
    this.paints = 0;
    this.captured = [];
  }

  getBoundingClientRect() {
    return { left: 0, top: 0, width: this.cssWidth, height: this.cssHeight };
  }

  getClientRects() {
    return this.cssWidth > 0 ? [this.getBoundingClientRect()] : [];
  }

  setPointerCapture(id) {
    this.captured.push(id);
  }

  getContext() {
    const canvas = this;
    const gradient = { addColorStop() {} };
    return this.context ??= new Proxy({}, {
      get(target, name) {
        if (name in target) return target[name];
        if (name === 'createRadialGradient') return () => gradient;
        if (name === 'fillRect') {
          return (x, y, width, height) => {
            // The background covers the whole map and starts every repaint.
            if (x === 0 && y === 0 && width === canvas.cssWidth && height === canvas.cssHeight) {
              canvas.rectangles = [];
              canvas.paints++;
            }
            canvas.rectangles.push({ x, y, width, height, color: target.fillStyle });
          };
        }
        if (name === 'setTransform') return scale => { canvas.scale = scale; };
        return () => {};
      }
    });
  }
}

const listeners = {};
const listen = (type, listener) => (listeners[type] ??= []).push(listener);

let map = null;
const observed = [];
const frames = [];

var window = { devicePixelRatio: 2, addEventListener: listen };
var document = {
  readyState: 'complete',
  addEventListener: listen,
  getElementById: id => (id === 'dotCanvas' ? map : null),
  querySelector: selector => (map && map.matches(selector) ? map : null)
};
var requestAnimationFrame = callback => frames.push(callback);
var console = { log() {}, error() {} };

class ResizeObserver {
  constructor(callback) {
    this.callback = callback;
  }

  observe(target) {
    observed.push({ observer: this, target });
  }
}

// ---- What a test does to the browser ----

function showCanvas(width, height, playMap = true) {
  if (map) map.isConnected = false;
  map = new Canvas(width, height, playMap ? ['map-canvas'] : []);
}

function runFrames() {
  frames.splice(0).forEach(callback => callback());
}

// The size of the canvas changes, as when the window is resized or a hidden tab is shown.
function sizeCanvas(width, height) {
  map.cssWidth = width;
  map.cssHeight = height;
  observed.filter(o => o.target === map).forEach(o => o.observer.callback([{ target: map }]));
}

function dispatch(type, event) {
  (listeners[type] ?? []).forEach(listener => listener(event));
  runFrames();
}

function pointer(type, pointerId, x, y, pointerType = 'touch', isPrimary = pointerId === 1) {
  dispatch(type, { pointerId, clientX: x, clientY: y, pointerType, isPrimary, target: map });
}

// An arrow key typed in the last element of the path; returns whether the page kept its meaning.
function pressKey(key, ...path) {
  let prevented = false;
  const elements = path.map(tag => new Element(tag));
  dispatch('keydown', { key, composedPath: () => [...elements, {}], preventDefault: () => { prevented = true; } });
  return !prevented;
}

// The top left corner of the walls of each room painted since the last background.
function walls() {
  const round = value => Math.round(value * 100) / 100;
  return map.rectangles.filter(r => r.color === MapTheme.WALL_OUTER)
    .map(r => [r.x, r.y, r.width, r.height].map(round).join()).join(';');
}

// Every rectangle of the shapes painted since the last background, which comes first.
function shapes() {
  return JSON.stringify(map.rectangles.slice(1));
}

function viewport() {
  return `${map.map.offsetX},${map.map.offsetY}`;
}
