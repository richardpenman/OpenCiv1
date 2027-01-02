// OpenCiv1 in the browser: starts .NET, shows the game's frames on the canvas and queues keys and mouse events,
// which the game's host (Host/BrowserHost.cs) collects each frame with pollInput().
import { dotnet } from './_framework/dotnet.js';
import { chooseGraphics } from './start.js';

const canvas = document.getElementById('screen');
const statusText = document.getElementById('status');
let input = [];

// the wide map view (a 16:9 screen with two more columns of the map) only with ?wide=1: the original's view is the game's
const wide = new URLSearchParams(location.search).get('wide') === '1';
document.documentElement.style.setProperty('--shape', wide ? 1.76 : 1.6);

function setStatus(text) {
	statusText.textContent = text;
	statusText.style.display = text ? '' : 'none';
}

// the loading bar: .NET's files take it to 60 %, the pictures to 95 %, the start to the end; it goes when the game shows
const loadingBar = document.getElementById('loading');
function setProgress(fraction) {
	loadingBar.firstElementChild.style.width = `${Math.round(Math.min(1, Math.max(0, fraction)) * 100)}%`;
}
function hideProgress() {
	loadingBar.style.display = 'none';
}

// --- drawing: WebGL, which also moves the water of the painted map (the game marks water in each pixel's alpha byte) ---
const gl = canvas.getContext('webgl', { alpha: false, antialias: false, depth: false, preserveDrawingBuffer: false });
if (!gl) {
	hideProgress();
	setStatus('OpenCiv1 needs WebGL, which this browser has turned off or does not offer. ' +
		'Turning on hardware acceleration in the browser\'s settings usually brings it back.');
	throw new Error('WebGL is not available');
}
const water = setUpWater(gl);

// the water moves, but is still for tests (?test), unless ?water=1
const pageOptions = new URLSearchParams(location.search);
const waterMoves = !pageOptions.has('test') || pageOptions.get('water') === '1';

// the map tilted away from the eye: put aside for now (its black corners want squares beyond the game's view), so
// only with ?tilt=1, and its button hidden
let mapTilted = pageOptions.get('tilt') === '1';
const tiltButton = document.getElementById('tilt');
tiltButton.hidden = !mapTilted;
function showTiltButton() {
	tiltButton.textContent = mapTilted ? 'Flat map' : 'Tilted map';
}
showTiltButton();
tiltButton.addEventListener('click', () => {
	mapTilted = !mapTilted;
	localStorage.setItem('openciv1-tilt', mapTilted ? '1' : '0');
	showTiltButton();
	water.draw();
});

function setUpWater(gl) {
	const vertexSource = `
		attribute vec2 corner;
		varying vec2 uv;
		void main() {
			uv = vec2((corner.x + 1.0) * 0.5, (1.0 - corner.y) * 0.5);
			gl_Position = vec4(corner, 0.0, 1.0);
		}`;
	// the frame's bytes are B, G, R, A: the colour is .bgr; the alpha byte is 255 less the game's water mark (see
	// TerrainRenderer.Wet): 0 no water, 1 - 127 the sea (as much as it is water), 128 - 255 a river (the way it flows,
	// 32 apiece: right, left, down, up; and as much as it is water, 0 - 31).
	// The tilted map: the map view's pixels that are the painted map (the game's mask, see GBitmap.CopyMapMask) are
	// drawn as if the map were tilted away from the eye (unTilt maps a point of the view to the point of the map it
	// shows, both from 0 to 1 across the view); anything else in the view (a window, a menu, the black around them)
	// stays where it is. A river wavers a little and faint ripples run downstream; the sea is still but for waves of
	// foam that come in to a shore and go out again.
	const fragmentSource = `
		#ifdef GL_FRAGMENT_PRECISION_HIGH
		precision highp float;
		#else
		precision mediump float;
		#endif
		uniform sampler2D frame;
		uniform sampler2D mapMask;
		uniform vec2 size;
		uniform float time;
		uniform float moving;
		uniform float tilt;
		uniform vec4 view;
		uniform mat3 unTilt;
		uniform float lowScale;
		uniform sampler2D behind;
		uniform vec3 zoom;
		varying vec2 uv;
		float markAt(vec2 p) { return 255.0 - floor(texture2D(frame, p / size).a * 255.0 + 0.5); }
		// the mask: 255 the painted map (or something small on it), 128 a window or anything else big, 0 neither
		float isMap(vec2 p) { return step(0.75, texture2D(mapMask, p / size).r); }
		float isOther(vec2 p) { float m = texture2D(mapMask, p / size).r; return step(0.25, m) * (1.0 - step(0.75, m)); }
		// the frame's colour between its pixels, for the zoomed map
		vec3 smoothAt(vec2 p) {
			vec2 f = p - 0.5, i = floor(f), t = f - i;
			vec2 from = (i + 0.5) / size, by = 1.0 / size;
			vec3 upper = mix(texture2D(frame, from).bgr, texture2D(frame, from + vec2(by.x, 0.0)).bgr, t.x);
			vec3 lower = mix(texture2D(frame, from + vec2(0.0, by.y)).bgr, texture2D(frame, from + by).bgr, t.x);
			return mix(upper, lower, t.y);
		}
		void main() {
			vec2 q = uv * size;
			vec2 p = q;
			float tilted = 0.0;
			if ((tilt > 0.5 || zoom.z < 0.999) && q.x >= view.x && q.x < view.z && q.y >= view.y && q.y < view.w) {
				if (isOther(q) < 0.5) {
					vec2 a = (q - view.xy) / (view.zw - view.xy);
					vec2 b = a;
					if (tilt > 0.5) { vec3 s = unTilt * vec3(a, 1.0); b = s.xy / s.z; }
					if (b.x < 0.0 || b.x >= 1.0 || b.y < 0.0 || b.y >= 1.0) { gl_FragColor = vec4(0.0, 0.0, 0.0, 1.0); return; }
					tilted = tilt > 0.5 ? 1.0 - b.y : 0.0;
					b = zoom.xy + (b - 0.5) * zoom.z;
					p = view.xy + b * (view.zw - view.xy);
					// under a window: the map as it was before the window came
					if (isOther(p) > 0.5) { gl_FragColor = vec4(texture2D(behind, p / size).bgr, 1.0); return; }
					tilted *= isMap(p);
				}
			}
			vec4 texel = texture2D(frame, p / size);
			vec3 colour = zoom.z < 0.999 && p != q ? smoothAt(p) : texel.bgr;
			float mark = 255.0 - floor(texel.a * 255.0 + 0.5);
			float river = step(127.5, mark);
			float code = mark - 128.0;
			float direction = floor(code / 32.0);
			float wet = mix(mark / 127.0, mod(code, 32.0) / 31.0, river) * moving;
			// (a mark of 1: something stands over the sea, or its dark edge)
			if (wet > 0.01) {
				float t = time;
				if (river > 0.5) {
					// a river: a gentle waver, and faint ripples carried downstream
					vec2 shift = vec2(sin(p.y * 0.050 + t * 0.9), cos(p.x * 0.045 - t * 0.8)) * 0.6 * wet;
					vec4 near = texture2D(frame, (p + shift) / size);
					if (near.a < 1.0) colour = mix(colour, near.bgr, 0.85);
					vec2 flow = direction < 0.5 ? vec2(1.0, 0.0) : direction < 1.5 ? vec2(-1.0, 0.0) : direction < 2.5 ? vec2(0.0, 1.0) : vec2(0.0, -1.0);
					float along = dot(p, flow);
					float across = dot(p, vec2(-flow.y, flow.x));
					float band = sin(along * 0.42 - t * 2.5 + sin(across * 0.9 + along * 0.05) * 1.6);
					colour += vec3(0.03, 0.04, 0.045) * smoothstep(0.6, 1.0, band) * wet;
				} else {
					// the sea is still, but along a shore: waves of foam that come in and go out (the nearest dry land
					// is looked for in eight ways, ever further out)
					float shore = 99.0;
					for (int r = 1; r <= 10; r++) {
						float radius = float(r) * 1.5;
						for (int k = 0; k < 8; k++) {
							float angle = float(k) * 0.785398;
							vec2 at = p + vec2(cos(angle), sin(angle)) * radius;
							// land, not the black of the unexplored world (nor the dark of its fading edge), nor the status
							// panel or a window
							vec3 there = texture2D(frame, at / size).bgr;
							if (markAt(at) < 0.5 && isMap(at) > 0.5 && there.r + there.g + there.b > 0.45) shore = min(shore, radius);
						}
					}
					if (shore < 90.0) {
						// a wave that runs up to the shore and draws back about every six seconds, a fainter one behind it
						float phase = t * 1.05 + sin(p.x * 0.02 + p.y * 0.015) * 1.5;
						float reach = 5.0 + 4.0 * sin(phase);
						float broken = 0.7 + 0.3 * sin(p.x * 0.19 + p.y * 0.23 + t * 0.4);
						float foam = (1.0 - smoothstep(reach, reach + 3.0, shore)) * smoothstep(reach - 3.5, reach, shore) * broken;
						float behind = (1.0 - smoothstep(reach + 5.0, reach + 7.0, shore)) * smoothstep(reach + 2.5, reach + 5.0, shore) * broken * 0.45;
						float wash = (1.0 - smoothstep(0.0, reach, shore)) * 0.25 * (0.5 + 0.5 * cos(phase));
						colour = mix(colour, vec3(0.93, 0.96, 0.96), clamp(foam + behind, 0.0, 1.0) * 0.6 * wet);
						colour = mix(colour, vec3(0.55, 0.80, 0.82), wash * wet);
					}
				}
			}
			// the far side of the tilted map in a light haze
			colour = mix(colour, vec3(0.78, 0.84, 0.90), 0.22 * tilted * tilted);
			gl_FragColor = vec4(colour, 1.0);
		}`;
	function shader(type, source) {
		const s = gl.createShader(type);
		gl.shaderSource(s, source);
		gl.compileShader(s);
		if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(s));
		return s;
	}
	const program = gl.createProgram();
	gl.attachShader(program, shader(gl.VERTEX_SHADER, vertexSource));
	gl.attachShader(program, shader(gl.FRAGMENT_SHADER, fragmentSource));
	gl.linkProgram(program);
	gl.useProgram(program);
	const buffer = gl.createBuffer();
	gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
	gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]), gl.STATIC_DRAW);
	const corner = gl.getAttribLocation(program, 'corner');
	gl.enableVertexAttribArray(corner);
	gl.vertexAttribPointer(corner, 2, gl.FLOAT, false, 0, 0);
	const texture = gl.createTexture();
	gl.bindTexture(gl.TEXTURE_2D, texture);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
	// the game's mask of the painted map, one byte a pixel of its 320 (352) x 200 screen, on texture unit 1
	const maskTexture = gl.createTexture();
	gl.activeTexture(gl.TEXTURE1);
	gl.bindTexture(gl.TEXTURE_2D, maskTexture);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
	gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
	// the last frame whose map had no window over it, on texture unit 2
	const behindTexture = gl.createTexture();
	gl.activeTexture(gl.TEXTURE2);
	gl.bindTexture(gl.TEXTURE_2D, behindTexture);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
	gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
	gl.uniform1i(gl.getUniformLocation(program, 'behind'), 2);
	gl.activeTexture(gl.TEXTURE0);
	const zoomAt = gl.getUniformLocation(program, 'zoom');
	gl.uniform1i(gl.getUniformLocation(program, 'frame'), 0);
	gl.uniform1i(gl.getUniformLocation(program, 'mapMask'), 1);
	const tiltAt = gl.getUniformLocation(program, 'tilt');
	const viewAt = gl.getUniformLocation(program, 'view');
	const unTiltAt = gl.getUniformLocation(program, 'unTilt');
	const lowScaleAt = gl.getUniformLocation(program, 'lowScale');
	let mask = null, maskWidth = 0, view = [0, 0, 1, 1], unTilt = null, mapShown = false;
	const sizeAt = gl.getUniformLocation(program, 'size');
	const timeAt = gl.getUniformLocation(program, 'time');
	const movingAt = gl.getUniformLocation(program, 'moving');
	let pixels = null, width = 0, height = 0, hasWater = false;
	const started = performance.now();

	// The zoom: the part of the map view shown, by its middle (x, y, from 0 to 1 across the view) and its size (part: 1 all
	// of it, 1 / 3 the closest). shown moves smoothly to wanted; a part moves straight there, so the point the wheel turns
	// over stays under the pointer.
	const closest = 1 / 3;
	const shown = { x: 0.5, y: 0.5, part: 1 }, wanted = { x: 0.5, y: 0.5, part: 1 };
	let origin = null, focus = null, windowOpen = false, pushX = 0, pushY = 0;
	function keepInside(place) {
		const half = place.part / 2;
		place.x = Math.min(1 - half, Math.max(half, place.x));
		place.y = Math.min(1 - half, Math.max(half, place.y));
	}
	function moveZoom(milliseconds) {
		if (wanted.part < 1 && (pushX || pushY) && mapShown && !windowOpen) {
			wanted.x += pushX * wanted.part * milliseconds / 900;
			wanted.y += pushY * wanted.part * milliseconds / 900;
			keepInside(wanted);
		}
		const step = 1 - Math.exp(-milliseconds / 90);
		let moving = false;
		for (const key of ['x', 'y', 'part']) {
			const left = wanted[key] - shown[key];
			if (left === 0) continue;
			shown[key] = Math.abs(left) < 0.0004 ? wanted[key] : shown[key] + (left * step);
			moving = true;
		}
		return moving;
	}
	// the game's view of the map has moved, or another unit waits for orders: the zoomed part goes where the player looks
	function follow(originX, originY, focusX, focusY) {
		const columns = (maskWidth - 80) / 16, rows = 12;
		const moved = origin && (origin[0] !== originX || origin[1] !== originY);
		const refocused = focusX >= 0 && (!focus || focus[0] !== focusX || focus[1] !== focusY);
		if (moved) {
			// the same land stays where it is, then slides
			const across = ((((originX - origin[0]) % 80) + 120) % 80) - 40;
			shown.x -= across / columns;
			shown.y -= (originY - origin[1]) / rows;
			keepInside(shown);
			wanted.x = wanted.y = 0.5;
		}
		if (refocused || (moved && focusX >= 0)) {
			const x = (((focusX - originX) % 80 + 80) % 80 + 0.5) / columns, y = (focusY - originY + 0.5) / rows;
			// a click beside the unit moved the view: only a unit in the view is followed
			if (x < 1 && y > 0 && y < 1 && (refocused || !moved)) {
				const edge = wanted.part * 0.3;
				if (Math.abs(x - wanted.x) > edge || Math.abs(y - wanted.y) > edge) { wanted.x = x; wanted.y = y; }
			}
		}
		keepInside(wanted);
		origin = [originX, originY];
		focus = focusX >= 0 ? [focusX, focusY] : null;
	}

	// Marks in the mask (128) what is not the painted map and is big, as a window, a menu or the status panel: inside a
	// square of at least 6 x 6 such pixels, and not black (or black only within 3 pixels of something that is not, as
	// a menu's letters). Anything smaller on the map, as a unit's pennant, is taken as the map (255), to be tilted with
	// it; the unexplored black stays 0, so that the tilted map can be drawn over it.
	let other = null, starts = null, near = null;
	function markWindows() {
		const w = maskWidth, h = 200, size = 6;
		if (!other || other.length !== w * h) { other = new Uint8Array(w * h); starts = new Uint8Array(w * h); near = new Uint8Array(w * h); }
		const scale = width / w;
		for (let y = 0; y < h; y++) {
			for (let x = 0; x < w; x++) {
				const i = (y * w) + x, j = (((y * scale) * width) + (x * scale)) * 4;
				other[i] = mask[i] === 0 ? 1 : 0;
				starts[i] = (mask[i] === 0 && pixels[j] + pixels[j + 1] + pixels[j + 2] > 12) ? 1 : 0;
			}
		}
		// near: within 3 pixels of something neither the map nor black
		for (let y = 0; y < h; y++) {
			let left = 0;
			for (let x = 0; x < w + 3; x++) {
				if (x < w && starts[(y * w) + x]) left = 7;
				if (x >= 3) near[(y * w) + x - 3] = left > 0 ? 1 : 0;
				if (left > 0) left--;
			}
		}
		for (let x = 0; x < w; x++) {
			let left = 0;
			for (let y = 0; y < h + 3; y++) {
				if (y < h && near[(y * w) + x]) left = 7;
				if (y >= 3) starts[((y - 3) * w) + x] = left > 0 ? 1 : 0;
				if (left > 0) left--;
			}
		}
		near.set(starts);
		// the squares' top left corners: a run of size others to the right, then of size such runs downwards
		for (let y = 0; y < h; y++) {
			let run = 0;
			for (let x = w - 1; x >= 0; x--) { run = other[(y * w) + x] ? run + 1 : 0; starts[(y * w) + x] = run >= size ? 1 : 0; }
		}
		for (let x = 0; x < w; x++) {
			let run = 0;
			for (let y = h - 1; y >= 0; y--) { run = starts[(y * w) + x] ? run + 1 : 0; starts[(y * w) + x] = run >= size ? 1 : 0; }
		}
		// every pixel a square covers: spread each corner size - 1 to the right, then size - 1 downwards
		for (let y = 0; y < h; y++) {
			let left = 0;
			for (let x = 0; x < w; x++) {
				const i = (y * w) + x;
				if (starts[i]) left = size;
				starts[i] = left > 0 ? 1 : 0;
				if (left > 0) left--;
			}
		}
		for (let x = 0; x < w; x++) {
			let left = 0;
			for (let y = 0; y < h; y++) {
				const i = (y * w) + x;
				if (starts[i]) left = size;
				if (left > 0) { if (near[i]) mask[i] = 128; left--; }
				else if (other[i]) mask[i] = 255;
			}
		}
		// the unexplored black beside the status panel and the menu bar is near them, but no window: only what goes on
		// further into the view is one
		for (let y = 8; y < h; y++) {
			if (mask[(y * w) + 84] !== 128) for (let x = 80; x < 84; x++) if (mask[(y * w) + x] === 128) mask[(y * w) + x] = 0;
		}
		for (let x = 80; x < w; x++) {
			if (mask[(12 * w) + x] !== 128) for (let y = 8; y < 12; y++) if (mask[(y * w) + x] === 128) mask[(y * w) + x] = 0;
		}
	}
	function draw() {
		if (!pixels) return;
		gl.uniform1f(timeAt, (performance.now() - started) / 1000);
		gl.uniform1f(movingAt, waterMoves ? 1 : 0);
		gl.uniform1f(tiltAt, mapTilted && unTilt && mapShown ? 1 : 0);
		gl.uniform3f(zoomAt, shown.x, shown.y, mapShown ? shown.part : 1);
		gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
	}

	// the water moves at about 30 frames a second while there is water on the screen (and not while the tab is hidden)
	let last = 0, lastZoom = 0;
	function tick(now) {
		const zooming = moveZoom(Math.min(60, now - lastZoom));
		lastZoom = now;
		if (zooming) {
			last = now;
			draw();
		} else if (waterMoves && hasWater && now - last >= 32) {
			last = now;
			draw();
		}
		requestAnimationFrame(tick);
	}
	requestAnimationFrame(tick);

	return {
		// a new frame from the game: width * height pixels of B, G, R, A bytes (copied: WebGL takes no shared memory)
		show(source, address, frameWidth, frameHeight, mapAddress, mapWidth, originX, originY, focusX, focusY) {
			const length = frameWidth * frameHeight * 4;
			if (!pixels || width !== frameWidth || height !== frameHeight || maskWidth !== mapWidth) {
				width = frameWidth;
				height = frameHeight;
				maskWidth = mapWidth;
				pixels = new Uint8Array(length);
				mask = new Uint8Array(mapWidth * 200);
				canvas.width = width;
				canvas.height = height;
				gl.viewport(0, 0, width, height);
				gl.uniform2f(sizeAt, width, height);
				// the map view: right of the status panel (80 pixels), below the menu bar (8)
				const scale = width / mapWidth;
				view = [80 * scale, 8 * scale, mapWidth * scale, 200 * scale];
				gl.uniform4f(viewAt, view[0], view[1], view[2], view[3]);
				gl.uniform1f(lowScaleAt, scale);
				unTilt = tiltedView();
				gl.uniformMatrix3fv(unTiltAt, false, unTilt);
				setStatus('');
				hideProgress();
			}
			mask.set(source.subarray(mapAddress, mapAddress + mask.length));
			pixels.set(source.subarray(address, address + length));
			markWindows();
			gl.activeTexture(gl.TEXTURE1);
			gl.texImage2D(gl.TEXTURE_2D, 0, gl.LUMINANCE, maskWidth, 200, 0, gl.LUMINANCE, gl.UNSIGNED_BYTE, mask);
			gl.activeTexture(gl.TEXTURE0);
			// the main map is showing when there is painted map in the view and most of the rest of it is black (the
			// unexplored world), not some other screen that has a small painted map in it, as a city's
			let painted = 0, rest = 0, samples = 0;
			windowOpen = false;
			const scale = width / maskWidth;
			for (let y = 8; y < 200; y += 4) {
				for (let x = 80; x < maskWidth; x += 4) {
					samples++;
					if (mask[(y * maskWidth) + x] === 255) { painted++; continue; }
					if (mask[(y * maskWidth) + x] === 128) windowOpen = true;
					const i = (((y * scale) * width) + (x * scale)) * 4;
					if (pixels[i] + pixels[i + 1] + pixels[i + 2] > 0.05 * 255) rest++;
				}
			}
			mapShown = painted > 0 && rest < 0.5 * samples;
			hasWater = false;
			for (let i = 3; i < length; i += 64) {
				if (pixels[i] < 254) { hasWater = true; break; }
			}
			gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
			if (mapShown && !windowOpen && (shown.part < 1 || wanted.part < 1 || mapTilted)) {
				gl.activeTexture(gl.TEXTURE2);
				gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
				gl.activeTexture(gl.TEXTURE0);
			}
			if (mapShown) follow(originX, originY, focusX, focusY);
			draw();
		},
		draw,
		// zooms the map closer (factor above 1) or further off at a point of the canvas (in frame pixels); false if there is
		// no map there to zoom
		zoomAt(x, y, factor) {
			if (!mapShown || windowOpen || x < view[0] || x >= view[2] || y < view[1] || y >= view[3]) return false;
			const a = ((x - view[0]) / (view[2] - view[0])) - 0.5, b = ((y - view[1]) / (view[3] - view[1])) - 0.5;
			const part = Math.min(1, Math.max(closest, wanted.part / factor));
			wanted.x += a * (wanted.part - part);
			wanted.y += b * (wanted.part - part);
			wanted.part = part;
			keepInside(wanted);
			return true;
		},
		// moves the zoomed map with a drag of so many frame pixels
		drag(dx, dy) {
			wanted.x = shown.x - (dx / (view[2] - view[0]) * shown.part);
			wanted.y = shown.y - (dy / (view[3] - view[1]) * shown.part);
			keepInside(wanted);
			shown.x = wanted.x;
			shown.y = wanted.y;
			draw();
		},
		// the pointer at an edge of the zoomed map moves it that way (call with null when it leaves)
		pointer(x, y) {
			pushX = pushY = 0;
			if (x === null || x < view[0] || x >= view[2] || y < view[1] || y >= view[3]) return;
			const a = (x - view[0]) / (view[2] - view[0]), b = (y - view[1]) / (view[3] - view[1]);
			pushX = a < 0.04 ? -1 : a > 0.96 ? 1 : 0;
			pushY = b < 0.05 ? -1 : b > 0.95 ? 1 : 0;
		},
		zoomed: () => mapShown && !windowOpen && wanted.part < 1,
		// true if the point (in frame pixels) is on the main map with no window open: two fingers there zoom it
		onMap: (x, y) => mapShown && !windowOpen && x >= view[0] && x < view[2] && y >= view[1] && y < view[3],
		zoom: () => ({ ...shown, mapShown, windowOpen }),
		// where a point of the canvas (in frame pixels) shows the game's screen: through the tilt on the map, as it is
		// elsewhere (on a window over the map, or on no map at all)
		toScreen(x, y) {
			const zoomed = shown.part < 0.999;
			if ((!mapTilted && !zoomed) || !unTilt || !mask || !mapShown || x < view[0] || x >= view[2] || y < view[1] || y >= view[3]) return [x, y];
			const scale = width / maskWidth;
			if (mask[(Math.floor(y / scale) * maskWidth) + Math.floor(x / scale)] === 128) return [x, y];
			const a = (x - view[0]) / (view[2] - view[0]), b = (y - view[1]) / (view[3] - view[1]);
			let u = a, v = b;
			if (mapTilted) {
				const m = unTilt;     // column-major
				const sx = (m[0] * a) + (m[3] * b) + m[6], sy = (m[1] * a) + (m[4] * b) + m[7], sz = (m[2] * a) + (m[5] * b) + m[8];
				u = sx / sz;
				v = sy / sz;
			}
			u = Math.min(0.9999, Math.max(0, shown.x + ((u - 0.5) * shown.part)));
			v = Math.min(0.9999, Math.max(0, shown.y + ((v - 0.5) * shown.part)));
			return [view[0] + (u * (view[2] - view[0])), view[1] + (v * (view[3] - view[1]))];
		}
	};
}

// The tilt: the map's corners (0 to 1 across the view) seen where they would be if the map leaned away from the eye: the
// far edge a little narrower than the view (dark corners beside it), the near edge a little wider (its corners just
// out of sight), the rows closer together towards the far edge. Returns the inverse, from a point of the view to the point of the map it shows, column-major for WebGL.
function tiltedView() {
	const narrow = 0.075, spread = 0.07;
	const corners = [[narrow, 0.02], [1 - narrow, 0.02], [1 + spread, 1], [-spread, 1]];
	// the square to these four corners (Heckbert's projective mapping)
	const [[x0, y0], [x1, y1], [x2, y2], [x3, y3]] = corners;
	const dx1 = x1 - x2, dx2 = x3 - x2, dx3 = x0 - x1 + x2 - x3;
	const dy1 = y1 - y2, dy2 = y3 - y2, dy3 = y0 - y1 + y2 - y3;
	const det = (dx1 * dy2) - (dx2 * dy1);
	const g = ((dx3 * dy2) - (dx2 * dy3)) / det;
	const h = ((dx1 * dy3) - (dx3 * dy1)) / det;
	const a = x1 - x0 + (g * x1), b = x3 - x0 + (h * x3), c = x0;
	const d = y1 - y0 + (g * y1), e = y3 - y0 + (h * y3), f = y0;
	// its inverse: the adjugate of [[a, b, c], [d, e, f], [g, h, 1]] (a scale makes no difference)
	const A = e - (f * h), B = (c * h) - b, C = (b * f) - (c * e);
	const D = (f * g) - d, E = a - (c * g), F = (c * d) - (a * f);
	const G = (d * h) - (e * g), H = (b * g) - (a * h), I = (a * e) - (b * d);
	return new Float32Array([A, D, G, B, E, H, C, F, I]);
}

if (!self.crossOriginIsolated) {
	hideProgress();
	setStatus('This page needs cross-origin isolation (it reloads once to enable it). If this stays, the browser does not support it.');
}

// --- keys, in the game's codes (the same table as the desktop window) ---
const plainKeys = {
	Escape: 0x1b, Enter: 13, Backspace: 8,
	F1: 0x3b00, F2: 0x3c00, F3: 0x3d00, F4: 0x3e00, F5: 0x3f00, F6: 0x4000, F7: 0x4100, F8: 0x4200, F9: 0x4300, F10: 0x4400,
	ArrowDown: 0x5000, ArrowLeft: 0x4b00, ArrowRight: 0x4d00, ArrowUp: 0x4800,
	Home: 0x4700, End: 0x4f00, PageUp: 0x4900, PageDown: 0x5100
};
const numpadKeys = {
	Numpad2: 0x5000, Numpad4: 0x4b00, Numpad6: 0x4d00, Numpad8: 0x4800,
	Numpad7: 0x4700, Numpad1: 0x4f00, Numpad9: 0x4900, Numpad3: 0x5100
};
const shiftKeys = {
	ArrowDown: 0x5032, ArrowLeft: 0x4b34, ArrowRight: 0x4d36, ArrowUp: 0x4838,
	Home: 0x4737, End: 0x4f31, PageUp: 0x4939, PageDown: 0x5133
};
const altKeys = {
	KeyA: 0x1e00, KeyD: 0x2000, KeyE: 0x2e00, KeyF: 0x2001, KeyG: 0x2200, KeyH: 0x2300, KeyM: 0x3200,
	KeyO: 0x1800, KeyQ: 0x1000, KeyR: 0x1300, KeyV: 0x2f00, KeyW: 0x1100
};

function keyCode(e) {
	if (e.ctrlKey || e.metaKey) return null;
	if (e.altKey) return altKeys[e.code] ?? null;
	if (e.shiftKey && shiftKeys[e.key] !== undefined) return shiftKeys[e.key];
	if (!e.shiftKey && numpadKeys[e.code] !== undefined) return numpadKeys[e.code];
	if (plainKeys[e.key] !== undefined) return plainKeys[e.key];
	if (e.key.length === 1) return e.key.charCodeAt(0);
	return null;
}

window.addEventListener('keydown', e => {
	if (!document.getElementById('start').hidden) return;     // the start screen has the keys
	const code = keyCode(e);
	if (code !== null) {
		input.push('k ' + code);
		e.preventDefault();
	}
});

// --- mouse and touch, in game coordinates (320 x 200, or 352 x 200 for the wide map view) ---
function mouse(e) {
	const r = canvas.getBoundingClientRect();
	const across = wide ? 352 : 320;
	// in the frame's pixels, then through the tilt of the map (if it is tilted) to the game's screen
	const [fx, fy] = water.toScreen((e.clientX - r.left) * canvas.width / r.width, (e.clientY - r.top) * canvas.height / r.height);
	const x = Math.max(0, Math.min(across - 1, Math.floor(fx * across / canvas.width)));
	const y = Math.max(0, Math.min(199, Math.floor(fy * 200 / canvas.height)));
	const buttons = (e.buttons & 1 ? 1 : 0) | (e.buttons & 2 ? 2 : 0);
	input.push(`m ${x} ${y} ${buttons}`);
}

// a point of the page in the frame's pixels
function framePoint(clientX, clientY) {
	const r = canvas.getBoundingClientRect();
	return [(clientX - r.left) * canvas.width / r.width, (clientY - r.top) * canvas.height / r.height];
}

// zooming the map: the wheel, or two fingers; one finger moves the zoomed map, and a tap is the click
const fingers = new Map();
let pinched = false, dragged = false;
function fingersApart() {
	const [a, b] = [...fingers.values()];
	return { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, apart: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)) };
}
canvas.addEventListener('wheel', e => {
	const lines = e.deltaMode === 1 ? e.deltaY * 33 : e.deltaY;
	water.zoomAt(...framePoint(e.clientX, e.clientY), Math.exp(-Math.max(-200, Math.min(200, lines)) * 0.0025));
	e.preventDefault();
}, { passive: false });

canvas.addEventListener('pointerdown', e => {
	canvas.focus();
	canvas.setPointerCapture(e.pointerId);
	e.preventDefault();
	if (e.pointerType === 'touch') {
		const onMap = water.onMap(...framePoint(e.clientX, e.clientY));
		fingers.set(e.pointerId, { x: e.clientX, y: e.clientY, startX: e.clientX, startY: e.clientY, onMap });
		if (fingers.size === 1) { pinched = dragged = false; }
		else { pinched = true; return; }
		// on the map a finger may be about to zoom or move it: the click waits for the finger to go
		if (onMap) return;
	}
	mouse(e);
});
canvas.addEventListener('pointermove', e => {
	const finger = fingers.get(e.pointerId);
	if (!finger) {
		if (e.pointerType === 'mouse') water.pointer(...framePoint(e.clientX, e.clientY));
		mouse(e);
		return;
	}
	if (fingers.size === 2) {
		const before = fingersApart();
		finger.x = e.clientX;
		finger.y = e.clientY;
		const now = fingersApart();
		water.zoomAt(...framePoint(now.x, now.y), now.apart / before.apart);
		return;
	}
	const dx = e.clientX - finger.x, dy = e.clientY - finger.y;
	if (pinched) return;
	if (!finger.onMap) { mouse(e); return; }
	if (!dragged && Math.hypot(e.clientX - finger.startX, e.clientY - finger.startY) < 10) return;
	dragged = true;
	if (!water.zoomed()) return;
	finger.x = e.clientX;
	finger.y = e.clientY;
	const scale = canvas.width / canvas.getBoundingClientRect().width;
	water.drag(dx * scale, dy * scale);
});
function pointerGone(e) {
	const finger = fingers.get(e.pointerId);
	fingers.delete(e.pointerId);
	if (finger && (pinched || (finger.onMap && dragged))) return;
	if (finger && finger.onMap && e.type !== 'pointerup') return;
	if (finger && finger.onMap) {
		// the tap: the press now, the release a moment later (the game may look only between them)
		mouse({ clientX: e.clientX, clientY: e.clientY, buttons: 1 });
		setTimeout(() => mouse({ clientX: e.clientX, clientY: e.clientY, buttons: 0 }), 80);
		return;
	}
	mouse(e);
}
canvas.addEventListener('pointerup', pointerGone);
canvas.addEventListener('pointercancel', pointerGone);
canvas.addEventListener('pointerleave', () => water.pointer(null, null));
canvas.addEventListener('contextmenu', e => e.preventDefault());

// --- the browser's storage for saved games ---
function openStorage() {
	return new Promise((resolve, reject) => {
		const request = indexedDB.open('OpenCiv1', 1);
		request.onupgradeneeded = () => request.result.createObjectStore('files', { keyPath: 'path' });
		request.onsuccess = () => resolve(request.result);
		request.onerror = () => reject(request.error);
	});
}

function storedFiles() {
	return new Promise((resolve, reject) => {
		const request = storage.transaction('files').objectStore('files').getAll();
		request.onsuccess = () => resolve(request.result);
		request.onerror = () => reject(request.error);
	});
}

// the start screen, while everything the game needs is fetched behind it
const storageReady = openStorage();
const graphicsChosen = chooseGraphics(storageReady);

// --- start .NET ---
// page address options for tests: ?test publishes the game's state as window.openciv1State, &seed=N fixes the random seed
const options = new URLSearchParams(location.search);
let builder = dotnet.withEnvironmentVariable('OPENCIV1_DATA', '/data/');
if (wide) builder = builder.withEnvironmentVariable('OPENCIV1_WIDE', '1');
if (options.has('test')) builder = builder.withEnvironmentVariable('OPENCIV1_TEST', '1');
if (options.get('seed')) builder = builder.withEnvironmentVariable('OPENCIV1_SEED', options.get('seed'));
const runtime = await builder.withModuleConfig({ onDownloadResourceProgress: (done, total) => setProgress(0.6 * done / Math.max(1, total)) })
	.withApplicationArguments().create();
setProgress(0.6);

// the game's files: an empty data folder, and the replacement artwork listed in art/index.json,
// written into .NET's file system before the game starts
const fs = runtime.Module;
fs.FS_createPath('/', 'data', true, true);
fs.FS_createPath('/', 'CustomAssets', true, true);
const art = await (await fetch('art/index.json')).json();
let loaded = 0;
await Promise.all(art.map(async name => {
	const bytes = new Uint8Array(await (await fetch('art/' + name)).arrayBuffer());
	fs.FS_createDataFile('/CustomAssets', name, bytes, true, true, true);
	setProgress(0.6 + (0.35 * ++loaded / Math.max(1, art.length)));
}));

// (the original's files the player has just added are among the stored ones)
const graphics = await graphicsChosen;

// saved games and settings: kept in the browser's storage (IndexedDB), put back into the file system here
const storage = await storageReady;
for (const { path, data } of await storedFiles()) {
	const folder = path.substring(0, path.lastIndexOf('/'));
	fs.FS_createPath('/', folder.substring(1), true, true);
	fs.FS_createDataFile(folder, path.substring(folder.length + 1), data, true, true, true);
}
navigator.storage?.persist?.();
let storageRefused = false;
setProgress(0.95);

runtime.setModuleImports('main.js', {
	// the frame: width * height pixels of 4 bytes (B, G, R, A) at this address in .NET's memory
	present: (address, width, height, mapAddress, mapWidth, originX, originY, focusX, focusY) =>
		water.show(runtime.localHeapViewU8(), address, width, height, mapAddress, mapWidth, originX, originY, focusX, focusY),
	nextFrame: () => new Promise(resolve => requestAnimationFrame(() => resolve())),
	storeFile: (path, view) => {
		const data = view.slice();
		const change = storage.transaction('files', 'readwrite');
		change.objectStore('files').put({ path, data });
		// (told once: full, or a private window that keeps nothing)
		change.onabort = () => {
			if (!storageRefused) window.alert(`This browser did not keep your saved game (${change.error?.message ?? 'storage refused'}). It will be lost when the page is closed.`);
			storageRefused = true;
		};
	},
	pollInput: () => {
		const text = input.join('\n');
		input = [];
		return text;
	},
	setStatus: setStatus,
	graphicsChosen: () => graphics,
	showPrompt: (text, value) => window.prompt(text, value),
	showConfirm: text => window.confirm(text),
	showAlert: text => window.alert(text),
	publishState: json => { window.openciv1State = JSON.parse(json); },
	// the test suite sets window.openciv1WantScreen; the game's 320 x 200 screen comes back as base64 RGB
	screenWanted: () => window.openciv1WantScreen === true,
	publishScreen: data => { window.openciv1WantScreen = false; window.openciv1Screen = data; },
	// the test suite sets window.openciv1Command (a test command that changes the game); its answer comes back
	takeCommand: () => { const command = window.openciv1Command || ''; window.openciv1Command = null; return command; },
	publishAnswer: answer => { window.openciv1Answer = answer; }
});

window.openciv1Zoom = water.zoom;      // for tests
canvas.focus();
await runtime.runMain();
