
var canvas;
var context;

// Size of a grid square in pixels; a pinch zooms a map between the two limits. cubeSize is that of
// the map being painted.
const DEFAULT_CUBE_SIZE = 30;
const MIN_CUBE_SIZE = 15;
const MAX_CUBE_SIZE = 60;
let cubeSize = DEFAULT_CUBE_SIZE;

// Width and height of the map where the window has room for it (see canvas.map-canvas in app.css).
const FULL_MAP_SIZE = 800;

// Each map has its own viewport (canvas.map): offsets in grid squares and a zoom. A new canvas
// starts at the origin, whatever was done with the one before.
const PAN_STEP = 2; // Move 2 squares at a time

// Door lock state colors - configurable for different themes
const DoorColors = {
  LOCKED: '#8B2500',    // Dark rust red for locked doors
  UNLOCKED: '#2E5A2E',  // Forest green for unlocked doors
  SYMBOL: '#1a1a1a',    // Near-black for door symbols
  WALL: '#1a1a1a',      // Near-black for wall sections around doors
  DAMAGED: '#7C3AED'    // Purple for damaged locks/doors
};

// Map visual theme colors
const MapTheme = {
  PARCHMENT_LIGHT: '#E8DCC4',
  PARCHMENT_DARK: '#C4B59A',
  PARCHMENT_SHADOW: '#A89878',
  STONE_LIGHT: '#D4C8B8',
  STONE_MID: '#B8A898',
  STONE_DARK: '#8A7A6A',
  WALL_OUTER: '#2A2420',
  WALL_INNER: '#4A4038',
  WALL_HIGHLIGHT: '#6A5A4A',
  GRID_DOT: '#8B7355',
  CURRENT_ROOM_GLOW: 'rgba(255, 200, 100, 0.15)',
  TORCH_GLOW: 'rgba(255, 180, 80, 0.08)',
  STONE_UNIQUE_LIGHT: '#ECD5B0',
  STONE_UNIQUE_MID: '#CBAE85',
  STONE_UNIQUE_DARK: '#9E8665'
};

// ============================================
// MAP DRAWING LIFECYCLE
// A canvas keeps what was drawn on it since the last onResize, so the browser can repaint it
// after a resize, a pan or a zoom without asking .NET. It also keeps the extent of the current
// room with its doors (here) and the last size it was seen at, to keep that room on screen.
// ============================================

// A map is repainted when its size changes, also when its hidden tab is shown again.
const mapSizes = new ResizeObserver(entries => entries.forEach(entry => redrawMap(entry.target)));

// A change of the pixel ratio (browser zoom, another screen) does not always change the CSS size.
window.addEventListener('resize', () => redrawMap(document.getElementById('dotCanvas')), false);

// Starts an empty map on the canvas of the current page.
function onResize() {
  const target = document.getElementById('dotCanvas');
  if (!target) return;

  if (!target.map) {
    target.map = { cubeSize: DEFAULT_CUBE_SIZE, offsetX: 0, offsetY: 0 };
    mapSizes.observe(target);
  }
  target.map.shapes = [];
  redrawMap(target);
}

function redrawMap(target) {
  if (!target?.map || !target.isConnected) return;

  canvas = target;
  context = canvas.getContext('2d');
  cubeSize = canvas.map.cubeSize;

  resizeCanvas();
  // A map on a hidden tab has no size; the last size it was seen at stays.
  const { width, height } = canvas.getBoundingClientRect();
  if (width && height) {
    showRequestedRoom();
    keepRoomThroughShrink(width, height);
    canvas.map.seen = { width, height };
  }
  drawParchmentBackground();
  canvas.map.shapes.forEach(([paint, args]) => paint(...args));
}

// Matches the drawing resolution to the size CSS gives the canvas; the style is left to CSS.
function resizeCanvas() {
  const dpr = window.devicePixelRatio || 1;
  const rect = canvas.getBoundingClientRect();

  canvas.width = Math.round(rect.width * dpr);
  canvas.height = Math.round(rect.height * dpr);

  // Scale the context to ensure correct drawing operations
  context.setTransform(dpr, 0, 0, dpr, 0, 0);
}

// Called from .NET: a shape is drawn now, and again every time the map is repainted.
function DrawRoom(...args) {
  const [left, top, width, height, youAreHere] = args;
  if (youAreHere && canvas?.map) {
    canvas.map.here = { left, top, right: left + width, bottom: top + height };
  }
  addShape(paintRoom, args);
}

function DrawDoor(...args) {
  const [x, y, , , , , youAreHere] = args;
  const here = canvas?.map?.here;
  if (youAreHere && here) {
    // A door takes the square next to its wall.
    here.left = Math.min(here.left, x);
    here.top = Math.min(here.top, y);
    here.right = Math.max(here.right, x + 1);
    here.bottom = Math.max(here.bottom, y + 1);
  }
  addShape(paintDoor, args);
}

function addShape(paint, args) {
  canvas?.map?.shapes.push([paint, args]);
  paint(...args);
}

// Parchment-style background with subtle texture
function drawParchmentBackground() {
  const rect = canvas.getBoundingClientRect();
  const width = rect.width;
  const height = rect.height;

  // Base parchment gradient
  const gradient = context.createRadialGradient(
    width / 2, height / 2, 0,
    width / 2, height / 2, Math.max(width, height) * 0.7
  );
  gradient.addColorStop(0, MapTheme.PARCHMENT_LIGHT);
  gradient.addColorStop(0.7, MapTheme.PARCHMENT_DARK);
  gradient.addColorStop(1, MapTheme.PARCHMENT_SHADOW);
  
  context.fillStyle = gradient;
  context.fillRect(0, 0, width, height);

  // Add subtle noise texture
  drawParchmentNoise(width, height);
  
  // Draw refined grid dots
  drawGridDots(width, height);
}

// Procedural parchment texture
function drawParchmentNoise(width, height) {
  // Use a seeded random for consistency
  const seed = 12345;
  let rng = seed;
  const seededRandom = () => {
    rng = (rng * 1103515245 + 12345) & 0x7fffffff;
    return rng / 0x7fffffff;
  };

  // Subtle speckles
  for (let i = 0; i < 800; i++) {
    const x = seededRandom() * width;
    const y = seededRandom() * height;
    const alpha = seededRandom() * 0.08;
    const size = seededRandom() * 2 + 0.5;
    
    context.fillStyle = `rgba(100, 80, 60, ${alpha})`;
    context.beginPath();
    context.arc(x, y, size, 0, Math.PI * 2);
    context.fill();
  }

  // Age marks / slight stains
  for (let i = 0; i < 15; i++) {
    const x = seededRandom() * width;
    const y = seededRandom() * height;
    const radius = seededRandom() * 40 + 20;
    
    const stainGradient = context.createRadialGradient(x, y, 0, x, y, radius);
    stainGradient.addColorStop(0, `rgba(120, 100, 80, ${seededRandom() * 0.04})`);
    stainGradient.addColorStop(1, 'rgba(120, 100, 80, 0)');
    
    context.fillStyle = stainGradient;
    context.beginPath();
    context.arc(x, y, radius, 0, Math.PI * 2);
    context.fill();
  }
}

// Enhanced grid dots
function drawGridDots(width, height) {
  const cw = cubeSize;
  const ch = cubeSize;

  // While a finger drags the map the offset is between two squares; the dots follow the rooms.
  const { offsetX, offsetY } = canvas.map;
  const startX = (Math.floor(offsetX) - offsetX) * cw;
  const startY = (Math.floor(offsetY) - offsetY) * ch;

  for (let x = startX; x < width; x += cw) {
    for (let y = startY; y < height; y += ch) {
      // Subtle cross-hair style dots
      context.fillStyle = MapTheme.GRID_DOT;
      context.globalAlpha = 0.4;
      
      // Center dot
      context.beginPath();
      context.arc(x, y, 1.5, 0, Math.PI * 2);
      context.fill();
      
      context.globalAlpha = 1;
    }
  }
}

GetFloorColor = function(youAreHere, isUnique=false){
  if (isUnique) {
    if (youAreHere == true) {
      return MapTheme.STONE_UNIQUE_LIGHT;
    }
    return MapTheme.STONE_UNIQUE_MID;
  }
  if(youAreHere == true){
    return MapTheme.STONE_LIGHT;
  }
  return MapTheme.STONE_MID;
}

function paintRoom(posX, posY, width, height, youAreHere=false, isUnique=false){
  if (!width || !height || width <= 0 || height <= 0 || isNaN(width) || isNaN(height)) {
    return;
  }
  // Apply viewport offset
  const pixelX = (posX - canvas.map.offsetX) * cubeSize;
  const pixelY = (posY - canvas.map.offsetY) * cubeSize;
  const pixelWidth = width * cubeSize;
  const pixelHeight = height * cubeSize;

  // Wall thickness for 3D effect
  const wallThickness = 4;
  const shadowOffset = 3;

  // Draw outer shadow (gives depth)
  context.fillStyle = 'rgba(0, 0, 0, 0.3)';
  context.fillRect(
    pixelX + shadowOffset, 
    pixelY + shadowOffset, 
    pixelWidth, 
    pixelHeight
  );

  // Draw wall base (dark outer wall)
  context.fillStyle = MapTheme.WALL_OUTER;
  context.fillRect(pixelX, pixelY, pixelWidth, pixelHeight);

  // Draw wall highlight (top and left edges for beveled effect)
  context.fillStyle = MapTheme.WALL_HIGHLIGHT;
  context.fillRect(pixelX, pixelY, pixelWidth, wallThickness - 1);
  context.fillRect(pixelX, pixelY, wallThickness - 1, pixelHeight);

  // Draw wall inner edge
  context.fillStyle = MapTheme.WALL_INNER;
  context.fillRect(
    pixelX + wallThickness - 2, 
    pixelY + wallThickness - 2, 
    pixelWidth - (wallThickness - 2), 
    2
  );
  context.fillRect(
    pixelX + wallThickness - 2, 
    pixelY + wallThickness - 2, 
    2, 
    pixelHeight - (wallThickness - 2)
  );

  // Draw floor
  const floorX = pixelX + wallThickness;
  const floorY = pixelY + wallThickness;
  const floorWidth = pixelWidth - (wallThickness * 2);
  const floorHeight = pixelHeight - (wallThickness * 2);

  // Floor base color
  context.fillStyle = GetFloorColor(youAreHere, isUnique);
  context.fillRect(floorX, floorY, floorWidth, floorHeight);

  // Draw stone tile pattern, seeded by the place of the floor on the map so it moves with the room
  const textureSeed = Math.floor((posX * cubeSize + wallThickness) * 100 + posY * cubeSize + wallThickness);
  drawStoneTiles(floorX, floorY, floorWidth, floorHeight, youAreHere, isUnique, cubeSize, textureSeed);

  // Current room glow effect
  if (youAreHere) {
    drawRoomGlow(floorX, floorY, floorWidth, floorHeight);
  }
}

// Draw stone tile pattern on floor
function drawStoneTiles(x, y, width, height, youAreHere, isUnique=false,
                        tileSize=DEFAULT_CUBE_SIZE, seed=Math.floor(x * 100 + y)) {
  if (width <= 0 || height <= 0 || isNaN(width) || isNaN(height)) {
    return;
  }
  
  if (isUnique) {
    context.strokeStyle = youAreHere ? MapTheme.STONE_UNIQUE_MID : MapTheme.STONE_UNIQUE_DARK;
  } else {
    context.strokeStyle = youAreHere ? MapTheme.STONE_MID : MapTheme.STONE_DARK;
  }
  context.lineWidth = 1;
  context.globalAlpha = 0.4;

  // Draw horizontal tile lines
  for (let ty = y + tileSize; ty < y + height; ty += tileSize) {
    context.beginPath();
    context.moveTo(x, ty);
    context.lineTo(x + width, ty);
    context.stroke();
  }

  // Draw vertical tile lines with offset for brick pattern
  for (let row = 0; row < Math.ceil(height / tileSize); row++) {
    const rowY = y + (row * tileSize);
    const offset = (row % 2) * (tileSize / 2);
    
    for (let tx = x + offset + tileSize; tx < x + width; tx += tileSize) {
      const lineTop = rowY;
      const lineBottom = Math.min(rowY + tileSize, y + height);
      
      context.beginPath();
      context.moveTo(tx, lineTop);
      context.lineTo(tx, lineBottom);
      context.stroke();
    }
  }

  // Add subtle stone texture variation
  let rng = seed;
  const seededRandom = () => {
    rng = (rng * 1103515245 + 12345) & 0x7fffffff;
    return rng / 0x7fffffff;
  };

  context.globalAlpha = 0.15;
  for (let i = 0; i < Math.floor(width * height / 400); i++) {
    const sx = x + seededRandom() * width;
    const sy = y + seededRandom() * height;
    const sSize = seededRandom() * 3 + 1;
    
    context.fillStyle = seededRandom() > 0.5 ? MapTheme.STONE_DARK : MapTheme.STONE_LIGHT;
    context.beginPath();
    context.arc(sx, sy, sSize, 0, Math.PI * 2);
    context.fill();
  }

  context.globalAlpha = 1;
  context.lineWidth = 1;
}

// Glow effect for current room
function drawRoomGlow(x, y, width, height) {
  if (!width || !height || width <= 0 || height <= 0 || isNaN(width) || isNaN(height)) {
    return;
  }
  
  const centerX = x + width / 2;
  const centerY = y + height / 2;
  const maxRadius = Math.max(width, height) * 0.8;

  if (isNaN(centerX) || isNaN(centerY) || isNaN(maxRadius) || maxRadius <= 0) {
    return;
  }

  try {
    const glowGradient = context.createRadialGradient(
      centerX, centerY, 0,
      centerX, centerY, maxRadius
    );
    glowGradient.addColorStop(0, MapTheme.CURRENT_ROOM_GLOW);
    glowGradient.addColorStop(0.5, MapTheme.TORCH_GLOW);
    glowGradient.addColorStop(1, 'rgba(255, 180, 80, 0)');

    context.fillStyle = glowGradient;
    context.fillRect(x, y, width, height);
  } catch (e) {
    console.error("Failed to draw room glow:", e);
  }
}

function paintDoor(posX, posY, orientation, isMain=false, doorType='archway', isLocked=false, youAreHere= false, isDamaged=false) {
  // Use lock state colors
  let doorColor = isLocked ? DoorColors.LOCKED : DoorColors.UNLOCKED;
  if (isDamaged) {
    doorColor = DoorColors.DAMAGED;
  }

  // Door dimensions
  let doorWidth = cubeSize;
  let doorHeight = cubeSize;
  
  // Apply viewport offset
  const pixelX = (posX - canvas.map.offsetX) * cubeSize;
  const pixelY = (posY - canvas.map.offsetY) * cubeSize;

  // Draw floor under door, extending slightly to clear adjacent wall lines
  let floorColor = GetFloorColor(youAreHere);
  context.fillStyle = floorColor;
  if (orientation === 'H') {
    context.fillRect(pixelX + 2, pixelY - 4, doorWidth - 4, doorHeight + 8);
  } else {
    context.fillRect(pixelX - 4, pixelY + 2, doorWidth + 8, doorHeight - 4);
  }

  // Draw subtle door frame shadow
  context.fillStyle = 'rgba(0, 0, 0, 0.2)';
  if (orientation === 'H') {
    context.fillRect(pixelX + 4, pixelY, doorWidth - 8, 2);
    context.fillRect(pixelX + 4, pixelY + doorHeight - 2, doorWidth - 8, 2);
  } else {
    context.fillRect(pixelX, pixelY + 4, 2, doorHeight - 8);
    context.fillRect(pixelX + doorWidth - 2, pixelY + 4, 2, doorHeight - 8);
  }

  // Draw wall continuation lines (thicker, more visible)
  context.strokeStyle = MapTheme.WALL_OUTER;
  context.lineWidth = 3;
  context.beginPath();
  
  if (orientation === 'H') {
    // Vertical wall lines on left and right
    context.moveTo(pixelX + 1, pixelY);
    context.lineTo(pixelX + 1, pixelY + doorHeight);
    context.moveTo(pixelX + doorWidth - 1, pixelY);
    context.lineTo(pixelX + doorWidth - 1, pixelY + doorHeight);
  } else {
    // Horizontal wall lines on top and bottom
    context.moveTo(pixelX, pixelY + 1);
    context.lineTo(pixelX + doorWidth, pixelY + 1);
    context.moveTo(pixelX, pixelY + doorHeight - 1);
    context.lineTo(pixelX + doorWidth, pixelY + doorHeight - 1);
  }
  
  context.stroke();
  context.lineWidth = 2;

  // Draw the door symbol
  DrawDoorType(pixelX, pixelY, doorWidth, doorHeight, orientation, doorType, doorColor, isMain);
}

// Door type constants
const DoorTypes = {
  ARCHWAY: 'archway',
  WOODEN: 'wooden',
  METAL: 'metal',
  REINFORCED: 'reinforced',
  CURTAIN: 'curtain',
  PORTCULLIS: 'portcullis',
  STONE_SLAB: 'stone_slab'
};

// Main function to draw door type symbol
function DrawDoorType(posX, posY, width, height, orientation, doorType, doorColor, isMain=false) {
  const centerX = posX + width / 2;
  const centerY = posY + height / 2;
  
  // Use the door color for the symbol
  context.strokeStyle = doorColor;
  context.fillStyle = doorColor;
  context.lineWidth = 2;

  // Main entrance gets special treatment
  if (isMain) {
    DrawMainEntrance(centerX, centerY, width, height, orientation);
    context.lineWidth = 1;
    return;
  }
  
  switch (doorType) {
    case DoorTypes.ARCHWAY:
      DrawArchway(centerX, centerY, width, height, orientation);
      break;
    case DoorTypes.WOODEN:
      DrawWoodenDoor(centerX, centerY, width, height, orientation);
      break;
    case DoorTypes.METAL:
      DrawMetalDoor(centerX, centerY, width, height, orientation);
      break;
    case DoorTypes.REINFORCED:
      DrawReinforcedDoor(centerX, centerY, width, height, orientation);
      break;
    case DoorTypes.CURTAIN:
      DrawCurtain(centerX, centerY, width, height, orientation);
      break;
    case DoorTypes.PORTCULLIS:
      DrawPortcullis(centerX, centerY, width, height, orientation);
      break;
    case DoorTypes.STONE_SLAB:
      DrawStoneSlab(centerX, centerY, width, height, orientation);
      break;
    default:
      DrawArchway(centerX, centerY, width, height, orientation);
      break;
  }
  
  context.lineWidth = 1;
}

// Main entrance: special dungeon entrance marker
function DrawMainEntrance(centerX, centerY, width, height, orientation) {
  const size = Math.min(width, height) * 0.35;
  
  // Draw a decorative arch shape
  context.strokeStyle = '#5A4A3A';
  context.lineWidth = 3;
  
  context.beginPath();
  if (orientation === 'H') {
    // Arch shape for horizontal doorway
    context.moveTo(centerX - size, centerY + size * 0.5);
    context.lineTo(centerX - size, centerY - size * 0.3);
    context.quadraticCurveTo(centerX, centerY - size, centerX + size, centerY - size * 0.3);
    context.lineTo(centerX + size, centerY + size * 0.5);
  } else {
    // Rotated arch for vertical doorway
    context.moveTo(centerX + size * 0.5, centerY - size);
    context.lineTo(centerX - size * 0.3, centerY - size);
    context.quadraticCurveTo(centerX - size, centerY, centerX - size * 0.3, centerY + size);
    context.lineTo(centerX + size * 0.5, centerY + size);
  }
  context.stroke();

  // Add a small "exit" indicator arrow
  context.fillStyle = '#5A4A3A';
  context.beginPath();
  if (orientation === 'H') {
    context.moveTo(centerX, centerY + size * 0.8);
    context.lineTo(centerX - size * 0.3, centerY + size * 0.4);
    context.lineTo(centerX + size * 0.3, centerY + size * 0.4);
  } else {
    context.moveTo(centerX + size * 0.8, centerY);
    context.lineTo(centerX + size * 0.4, centerY - size * 0.3);
    context.lineTo(centerX + size * 0.4, centerY + size * 0.3);
  }
  context.closePath();
  context.fill();
}

// Archway: Open doorway pattern -|  |- (showing the door is open)
function DrawArchway(centerX, centerY, width, height, orientation) {
  context.beginPath();
  
  if (orientation === 'H') {
    // Horizontal door - draw -|  |- pattern horizontally
    // Left side: horizontal line with vertical cap
    const leftX = centerX - width * 0.3;
    const rightX = centerX + width * 0.3;
    const lineLength = width * 0.15;
    const capHeight = height * 0.25;
    
    // Left horizontal line
    context.moveTo(leftX - lineLength, centerY);
    context.lineTo(leftX, centerY);
    // Left vertical cap
    context.moveTo(leftX, centerY - capHeight);
    context.lineTo(leftX, centerY + capHeight);
    
    // Right horizontal line
    context.moveTo(rightX, centerY);
    context.lineTo(rightX + lineLength, centerY);
    // Right vertical cap
    context.moveTo(rightX, centerY - capHeight);
    context.lineTo(rightX, centerY + capHeight);
  } else {
    // Vertical door - draw pattern vertically
    const topY = centerY - height * 0.3;
    const bottomY = centerY + height * 0.3;
    const lineLength = height * 0.15;
    const capWidth = width * 0.25;
    
    // Top vertical line with horizontal cap
    context.moveTo(centerX, topY - lineLength);
    context.lineTo(centerX, topY);
    // Top horizontal cap
    context.moveTo(centerX - capWidth, topY);
    context.lineTo(centerX + capWidth, topY);
    
    // Bottom vertical line with horizontal cap
    context.moveTo(centerX, bottomY);
    context.lineTo(centerX, bottomY + lineLength);
    // Bottom horizontal cap
    context.moveTo(centerX - capWidth, bottomY);
    context.lineTo(centerX + capWidth, bottomY);
  }
  
  context.stroke();
}

// Wooden door: Rectangle outline
function DrawWoodenDoor(centerX, centerY, width, height, orientation) {
  const rectWidth = orientation === 'H' ? width * 0.5 : width * 0.35;
  const rectHeight = orientation === 'H' ? height * 0.35 : height * 0.5;
  
  context.strokeRect(centerX - rectWidth / 2, centerY - rectHeight / 2, rectWidth, rectHeight);
}

// Metal door: Filled black rectangle
function DrawMetalDoor(centerX, centerY, width, height, orientation) {
  const rectWidth = orientation === 'H' ? width * 0.5 : width * 0.35;
  const rectHeight = orientation === 'H' ? height * 0.35 : height * 0.5;
  
  context.fillRect(centerX - rectWidth / 2, centerY - rectHeight / 2, rectWidth, rectHeight);
}

// Reinforced door: Rectangle with cross pattern
function DrawReinforcedDoor(centerX, centerY, width, height, orientation) {
  const rectWidth = orientation === 'H' ? width * 0.5 : width * 0.35;
  const rectHeight = orientation === 'H' ? height * 0.35 : height * 0.5;
  
  const x = centerX - rectWidth / 2;
  const y = centerY - rectHeight / 2;
  
  context.strokeRect(x, y, rectWidth, rectHeight);
  
  // Draw cross inside
  context.beginPath();
  context.moveTo(x, y);
  context.lineTo(x + rectWidth, y + rectHeight);
  context.moveTo(x + rectWidth, y);
  context.lineTo(x, y + rectHeight);
  context.stroke();
}

// Curtain: Wavy lines
function DrawCurtain(centerX, centerY, width, height, orientation) {
  context.beginPath();
  
  if (orientation === 'H') {
    // Draw two wavy vertical lines
    const startY = centerY - height * 0.35;
    const endY = centerY + height * 0.35;
    const waveWidth = width * 0.08;
    
    // Left wavy line
    const leftX = centerX - width * 0.15;
    context.moveTo(leftX, startY);
    for (let y = startY; y <= endY; y += 3) {
      const offset = Math.sin((y - startY) * 0.4) * waveWidth;
      context.lineTo(leftX + offset, y);
    }
    
    // Right wavy line
    const rightX = centerX + width * 0.15;
    context.moveTo(rightX, startY);
    for (let y = startY; y <= endY; y += 3) {
      const offset = Math.sin((y - startY) * 0.4) * waveWidth;
      context.lineTo(rightX + offset, y);
    }
  } else {
    // Draw two wavy horizontal lines
    const startX = centerX - width * 0.35;
    const endX = centerX + width * 0.35;
    const waveHeight = height * 0.08;
    
    // Top wavy line
    const topY = centerY - height * 0.15;
    context.moveTo(startX, topY);
    for (let x = startX; x <= endX; x += 3) {
      const offset = Math.sin((x - startX) * 0.4) * waveHeight;
      context.lineTo(x, topY + offset);
    }
    
    // Bottom wavy line
    const bottomY = centerY + height * 0.15;
    context.moveTo(startX, bottomY);
    for (let x = startX; x <= endX; x += 3) {
      const offset = Math.sin((x - startX) * 0.4) * waveHeight;
      context.lineTo(x, bottomY + offset);
    }
  }
  
  context.stroke();
}

// Portcullis: Line with circles
function DrawPortcullis(centerX, centerY, width, height, orientation) {
  const circleRadius = Math.min(width, height) * 0.08;
  
  if (orientation === 'H') {
    // Vertical line
    context.beginPath();
    context.moveTo(centerX, centerY - height * 0.35);
    context.lineTo(centerX, centerY + height * 0.35);
    // Draw both circles in the same path
    context.moveTo(centerX - width * 0.15 + circleRadius, centerY);
    context.arc(centerX - width * 0.15, centerY, circleRadius, 0, Math.PI * 2);
    context.moveTo(centerX + width * 0.15 + circleRadius, centerY);
    context.arc(centerX + width * 0.15, centerY, circleRadius, 0, Math.PI * 2);
    context.stroke();
  } else {
    // Horizontal line
    context.beginPath();
    context.moveTo(centerX - width * 0.35, centerY);
    context.lineTo(centerX + width * 0.35, centerY);
    // Draw both circles in the same path
    context.moveTo(centerX + circleRadius, centerY - height * 0.15);
    context.arc(centerX, centerY - height * 0.15, circleRadius, 0, Math.PI * 2);
    context.moveTo(centerX + circleRadius, centerY + height * 0.15);
    context.arc(centerX, centerY + height * 0.15, circleRadius, 0, Math.PI * 2);
    context.stroke();
  }
}

// Stone Slab: Rectangle with smaller filled rectangle inside
function DrawStoneSlab(centerX, centerY, width, height, orientation) {
  const outerWidth = orientation === 'H' ? width * 0.5 : width * 0.35;
  const outerHeight = orientation === 'H' ? height * 0.35 : height * 0.5;
  const innerWidth = outerWidth * 0.5;
  const innerHeight = outerHeight * 0.5;
  
  // Outer rectangle
  context.strokeRect(centerX - outerWidth / 2, centerY - outerHeight / 2, outerWidth, outerHeight);
  
  // Inner filled rectangle
  context.fillRect(centerX - innerWidth / 2, centerY - innerHeight / 2, innerWidth, innerHeight);
}

// ============================================
// VIEWPORT PANNING CONTROLS
// ============================================

// The map on the current page, once onResize has started it.
function currentMap() {
  const target = document.getElementById('dotCanvas');
  return target?.map ? target : null;
}

// Touch, keyboard and buttons all move the viewport here, which repaints the map.
function setViewport(target, x, y) {
  target.map.offsetX = x;
  target.map.offsetY = y;
  requestRedraw();
}

// A drag reports more moves than the screen shows frames.
let redrawRequested = false;
function requestRedraw() {
  if (redrawRequested) return;

  redrawRequested = true;
  requestAnimationFrame(() => {
    redrawRequested = false;
    redrawMap(document.getElementById('dotCanvas'));
  });
}

// Pan the viewport by a number of grid squares
function panViewport(direction) {
  const target = currentMap();
  if (!target) return;

  const { offsetX, offsetY } = target.map;
  switch (direction) {
    case 'left':
      setViewport(target, offsetX - PAN_STEP, offsetY);
      break;
    case 'right':
      setViewport(target, offsetX + PAN_STEP, offsetY);
      break;
    case 'up':
      setViewport(target, offsetX, offsetY - PAN_STEP);
      break;
    case 'down':
      setViewport(target, offsetX, offsetY + PAN_STEP);
      break;
  }
}

// The offset that puts a grid position in the middle of the map
function offsetCentredOn(target, gridX, gridY) {
  const rect = target.getBoundingClientRect();
  const viewportGridWidth = Math.floor(rect.width / target.map.cubeSize);
  const viewportGridHeight = Math.floor(rect.height / target.map.cubeSize);

  return {
    x: gridX - Math.floor(viewportGridWidth / 2),
    y: gridY - Math.floor(viewportGridHeight / 2)
  };
}

// Center the viewport on a specific grid position
function centerViewportOn(gridX, gridY) {
  const target = currentMap();
  if (!target) return;

  const offset = offsetCentredOn(target, gridX, gridY);
  setViewport(target, offset.x, offset.y);
}

// Whether an area of grid squares is entirely on the map at this size, as it is panned and zoomed.
function isOnMap(area, width, height) {
  const { offsetX, offsetY } = canvas.map;
  // Half a pixel of slack: CSS sizes are not always whole numbers.
  return (area.left - offsetX) * cubeSize >= -0.5
    && (area.top - offsetY) * cubeSize >= -0.5
    && (area.right - offsetX) * cubeSize <= width + 0.5
    && (area.bottom - offsetY) * cubeSize <= height + 0.5;
}

// Asks for a room to be on screen the next time the map is visible.
function keepRoomInView(gridX, gridY, width, height) {
  if (!canvas?.map) return;

  canvas.map.room = { gridX, gridY, width, height };
  redrawMap(canvas);
}

// A map at its full size is left where it is; a smaller one may not reach the room.
function showRequestedRoom() {
  const room = canvas.map.room;
  if (!room) return;

  delete canvas.map.room;
  const rect = canvas.getBoundingClientRect();
  if (rect.width >= FULL_MAP_SIZE && rect.height >= FULL_MAP_SIZE) return;

  // The doors take one more square on each side of the room.
  const withDoors = {
    left: room.gridX - 1,
    top: room.gridY - 1,
    right: room.gridX + room.width + 1,
    bottom: room.gridY + room.height + 1
  };
  if (isOnMap(withDoors, rect.width, rect.height)) return;

  const offset = offsetCentredOn(canvas,
    room.gridX + Math.floor(room.width / 2), room.gridY + Math.floor(room.height / 2));
  canvas.map.offsetX = offset.x;
  canvas.map.offsetY = offset.y;
}

// When the map gets smaller, a current room that was entirely on it stays so: the view moves as
// little as needed, and zooms out if the room no longer fits. A view that was already moved off
// the room is left alone.
function keepRoomThroughShrink(width, height) {
  const { here, seen } = canvas.map;
  if (!here || !seen) return;
  if (!isOnMap(here, seen.width, seen.height) || isOnMap(here, width, height)) return;

  const fit = Math.floor(Math.min(width / (here.right - here.left), height / (here.bottom - here.top)));
  if (fit < cubeSize) {
    cubeSize = canvas.map.cubeSize = Math.max(MIN_CUBE_SIZE, fit);
  }
  // On each axis, an offset between these two puts the whole room on the map.
  const { offsetX, offsetY } = canvas.map;
  canvas.map.offsetX = Math.min(here.left, Math.max(offsetX, Math.ceil(here.right - width / cubeSize)));
  canvas.map.offsetY = Math.min(here.top, Math.max(offsetY, Math.ceil(here.bottom - height / cubeSize)));
}

// Get current viewport offset (for UI display)
function getViewportOffset() {
  const map = currentMap()?.map;
  return { x: map?.offsetX ?? 0, y: map?.offsetY ?? 0 };
}

// Get viewport dimensions in grid squares
function getViewportGridSize() {
  const rect = canvas.getBoundingClientRect();
  return {
    width: Math.floor(rect.width / cubeSize),
    height: Math.floor(rect.height / cubeSize)
  };
}

// Reset viewport to origin, at the default zoom
function resetViewport() {
  const target = currentMap();
  if (!target) return;

  target.map.cubeSize = DEFAULT_CUBE_SIZE;
  setViewport(target, 0, 0);
}

const KeyDirections = { ArrowLeft: 'left', ArrowRight: 'right', ArrowUp: 'up', ArrowDown: 'down' };

// Controls that use the arrow keys themselves.
const ARROW_KEY_OWNERS = [
  'input', 'textarea', 'select', '[contenteditable]:not([contenteditable="false"])',
  'fluent-text-field', 'fluent-text-area', 'fluent-number-field', 'fluent-search', 'fluent-select',
  'fluent-combobox', 'fluent-listbox', 'fluent-option', 'fluent-slider', 'fluent-radio-group',
  'fluent-radio', 'fluent-menu', 'fluent-menu-item', 'fluent-tree-view', 'fluent-dialog'
].join(',');

// Keyboard event handler for panning
function setupKeyboardPanning() {
  document.addEventListener('keydown', function(e) {
    const direction = KeyDirections[e.key];
    // Without a map on screen the arrow keys keep their usual meaning.
    if (!direction || !document.querySelector('canvas.map-canvas')?.getClientRects().length) {
      return;
    }

    // The event of a Fluent field starts inside its shadow root, so the whole path is checked.
    const path = e.composedPath().filter(node => node instanceof Element);
    if (path.some(element => element.matches(ARROW_KEY_OWNERS))) {
      return;
    }
    // A tab uses left and right to change tabs.
    if ((direction === 'left' || direction === 'right') && path.some(element => element.matches('fluent-tab'))) {
      return;
    }

    e.preventDefault();
    panViewport(direction);
  });
}

// Initialize keyboard panning when DOM is ready
if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', setupKeyboardPanning);
} else {
  setupKeyboardPanning();
}

// ============================================
// TOUCH - one finger drags the map, two fingers also zoom it
// ============================================

// The fingers on the map, by pointer ID. A mouse does not drag the map.
const mapTouches = new Map();
let mapGesture = null;

// The point between the first two fingers, from the corner of the map, and their distance.
function touchedPoint(target) {
  const [first, second = first] = [...mapTouches.values()];
  const rect = target.getBoundingClientRect();
  return {
    x: (first.x + second.x) / 2 - rect.left,
    y: (first.y + second.y) / 2 - rect.top,
    spread: Math.hypot(second.x - first.x, second.y - first.y)
  };
}

// A gesture remembers the place on the map under the fingers; it starts again when their number changes.
function startMapGesture(target) {
  const point = touchedPoint(target);
  const size = target.map.cubeSize;
  mapGesture = {
    target,
    size,
    spread: point.spread,
    gridX: target.map.offsetX + point.x / size,
    gridY: target.map.offsetY + point.y / size
  };
}

// The listeners are on the document: Blazor creates and removes the canvases.
document.addEventListener('pointerdown', e => {
  if (e.pointerType === 'mouse' || !e.target.matches?.('canvas.map-canvas') || !e.target.map) return;

  // A first finger ends whatever a lost pointer left behind.
  if (e.isPrimary) mapTouches.clear();

  mapTouches.set(e.pointerId, { x: e.clientX, y: e.clientY });
  e.target.setPointerCapture(e.pointerId);
  startMapGesture(e.target);
});

document.addEventListener('pointermove', e => {
  if (!mapTouches.has(e.pointerId)) return;

  mapTouches.set(e.pointerId, { x: e.clientX, y: e.clientY });
  const { target, size, spread, gridX, gridY } = mapGesture;
  const point = touchedPoint(target);

  if (spread > 0 && point.spread > 0) {
    const zoomed = Math.round(size * point.spread / spread);
    target.map.cubeSize = Math.min(MAX_CUBE_SIZE, Math.max(MIN_CUBE_SIZE, zoomed));
  }
  setViewport(target, gridX - point.x / target.map.cubeSize, gridY - point.y / target.map.cubeSize);
});

function endMapTouch(e) {
  if (!mapTouches.delete(e.pointerId)) return;

  if (mapTouches.size > 0) {
    startMapGesture(mapGesture.target);
  } else {
    // The map comes to rest on whole squares, as with the buttons.
    const { target } = mapGesture;
    setViewport(target, Math.round(target.map.offsetX), Math.round(target.map.offsetY));
  }
}

document.addEventListener('pointerup', endMapTouch);
document.addEventListener('pointercancel', endMapTouch);

// ============================================
// LEGEND PANEL - Draw door icons for legend
// ============================================
function drawLegendDoor(canvasId, doorType) {
  const legendCanvas = document.getElementById(canvasId);
  if (!legendCanvas) return;

  const size = legendCanvas.width;
  const ctx = legendCanvas.getContext('2d');

  // Clear canvas
  ctx.clearRect(0, 0, size, size);

  // Save original context
  const savedContext = context;
  context = ctx;

  // Draw parchment background cell
  ctx.fillStyle = MapTheme.STONE_LIGHT;
  ctx.fillRect(0, 0, size, size);

  // Draw wall frame (like a single grid cell)
  ctx.strokeStyle = MapTheme.WALL_OUTER;
  ctx.lineWidth = 3;
  ctx.strokeRect(1, 1, size - 2, size - 2);

  // Draw door symbol in the center
  // DrawDoorType expects top-left (posX, posY); it computes center internally
  const doorColor = DoorColors.UNLOCKED;

  DrawDoorType(0, 0, size, size, 'H', doorType, doorColor, false);

  // Restore original context
  context = savedContext;
}

function drawLegendRoom(canvasId, isUnique=false) {
  const legendCanvas = document.getElementById(canvasId);
  if (!legendCanvas) return;

  const size = legendCanvas.width;
  const ctx = legendCanvas.getContext('2d');

  // Clear canvas
  ctx.clearRect(0, 0, size, size);

  // Save original context
  const savedContext = context;
  context = ctx;

  // Draw room floor color base on uniqueness
  ctx.fillStyle = isUnique ? MapTheme.STONE_UNIQUE_MID : MapTheme.STONE_MID;
  ctx.fillRect(0, 0, size, size);

  // Draw tile pattern
  drawStoneTiles(0, 0, size, size, false, isUnique);

  // Draw wall frame around it
  ctx.strokeStyle = MapTheme.WALL_OUTER;
  ctx.lineWidth = 3;
  ctx.strokeRect(1, 1, size - 2, size - 2);

  // Restore original context
  context = savedContext;
}

// Explicitly expose drawLegendDoor and drawLegendRoom on window for Blazor JS interop
window.drawLegendDoor = drawLegendDoor;
window.drawLegendRoom = drawLegendRoom;


