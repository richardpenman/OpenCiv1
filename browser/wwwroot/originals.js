// "Original graphics" on the title screen: the player picks the original game's folder, a zip of it or its files, and the
// pictures and texts among them go into this browser's storage, where main.js finds them at the next start and the game
// uses them as the desktop version does. They are read in the page only: nothing is sent anywhere.

// the files the game reads: every picture and palette, and its texts (not the programs, the sounds or saved games)
const wanted = /^([A-Z0-9_]{1,8}\.(PIC|PAL)|(BLURB[0-4]|CREDITS|ERROR|HELP|INTRO3?|KING|PRODUCE|STORY)\.TXT)$/;
const needed = ['TER257.PIC', 'SP257.PIC'];     // the map and the units: without them it is not the original game
const maximumSize = 1000000;                    // the largest is about 40 KB

const baseName = path => path.substring(Math.max(path.lastIndexOf('/'), path.lastIndexOf('\\')) + 1).toUpperCase();

// a picture or palette starts with a block of two characters, such as "E0", "X1" or "M0"
const looksRight = (name, data) => data.length > 0 && data.length <= maximumSize &&
	(name.endsWith('.TXT') || ('EMX'.includes(String.fromCharCode(data[0])) && (data[1] === 0x30 || data[1] === 0x31)));

/** The wanted files of a zip, as [name, bytes] pairs. */
export async function readZip(bytes) {
	const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
	let end = bytes.length - 22;
	while (end >= 0 && view.getUint32(end, true) !== 0x06054b50) end--;
	if (end < 0) throw new Error('this is not a zip file');
	const files = [];
	let at = view.getUint32(end + 16, true);
	for (let left = view.getUint16(end + 10, true); left > 0 && view.getUint32(at, true) === 0x02014b50; left--) {
		const method = view.getUint16(at + 10, true), packed = view.getUint32(at + 20, true), size = view.getUint32(at + 24, true);
		const nameLength = view.getUint16(at + 28, true), local = view.getUint32(at + 42, true);
		const name = baseName(new TextDecoder().decode(bytes.subarray(at + 46, at + 46 + nameLength)));
		at += 46 + nameLength + view.getUint16(at + 30, true) + view.getUint16(at + 32, true);
		if (!wanted.test(name) || size > maximumSize) continue;
		if (method !== 0 && method !== 8) throw new Error('this zip is packed in an old way the browser can not read: unpack it and choose the folder');
		const start = local + 30 + view.getUint16(local + 26, true) + view.getUint16(local + 28, true);
		const data = bytes.subarray(start, start + packed);
		files.push([name, method === 0 ? data.slice() :
			new Uint8Array(await new Response(new Blob([data]).stream().pipeThrough(new DecompressionStream('deflate-raw'))).arrayBuffer())]);
	}
	return files;
}

async function collect(chosen) {
	const found = new Map();
	for (const file of chosen) {
		const name = baseName(file.name);
		if (name.endsWith('.ZIP')) {
			for (const [inner, data] of await readZip(new Uint8Array(await file.arrayBuffer()))) found.set(inner, data);
		} else if (wanted.test(name) && file.size <= maximumSize) {
			found.set(name, new Uint8Array(await file.arrayBuffer()));
		}
	}
	for (const [name, data] of found) {
		if (!looksRight(name, data)) found.delete(name);
	}
	return found;
}

const isOriginal = path => path.startsWith('/data/') && wanted.test(path.substring(6));

// the game's settings, with classic graphics chosen again (they may have been turned off before the files were removed)
function withClassicGraphics(stored) {
	try {
		const settings = JSON.parse(new TextDecoder().decode(stored.data));
		settings.ClassicGraphics = true;
		return { path: stored.path, data: new TextEncoder().encode(JSON.stringify(settings)) };
	} catch {
		return stored;
	}
}

/** The files among what was dropped on the page, those in folders too. */
async function dropped(transfer) {
	// (all asked for at once: the list is empty after the first wait)
	const entries = [...transfer.items].filter(item => item.kind === 'file').map(item => item.webkitGetAsEntry?.() ?? item.getAsFile());
	const files = [];
	const add = async (entry, levels) => {
		if (entry instanceof File) {
			files.push(entry);
		} else if (entry?.isFile) {
			files.push(await new Promise((resolve, reject) => entry.file(resolve, reject)));
		} else if (entry?.isDirectory && levels > 0) {
			const reader = entry.createReader();
			for (;;) {      // (a reader gives at most 100 at a time)
				const some = await new Promise((resolve, reject) => reader.readEntries(resolve, reject));
				if (some.length === 0) break;
				for (const inner of some) await add(inner, levels - 1);
			}
		}
	};
	for (const entry of entries) await add(entry, 4);
	return files;
}

/** Removes the original files from the storage and puts the new ones there, all or nothing. */
function replaceStored(storage, files) {
	return new Promise((resolve, reject) => {
		const change = storage.transaction('files', 'readwrite'), store = change.objectStore('files');
		const keys = store.getAllKeys();
		keys.onsuccess = () => {
			for (const path of keys.result) {
				if (isOriginal(path)) store.delete(path);
				if (files.size > 0 && path.endsWith('/Preferences.json'))
					store.get(path).onsuccess = e => store.put(withClassicGraphics(e.target.result));
			}
			for (const [name, data] of files) store.put({ path: '/data/' + name, data });
		};
		change.oncomplete = () => resolve();
		change.onerror = change.onabort = () => reject(change.error ?? new Error('the browser\'s storage refused the files'));
	});
}

/** Sets up the button and its panel; returns a function that shows the button (on the title screen) or hides it. */
export function setUpOriginals(storageReady) {
	const button = document.getElementById('originals'), panel = document.getElementById('originals-panel');
	const message = document.getElementById('originals-message'), remove = document.getElementById('originals-remove');
	const say = text => { message.textContent = text; };

	const use = async chosen => {
		if (chosen.length === 0) return;
		say('Reading the files…');
		try {
			const files = await collect(chosen);
			const missing = needed.filter(name => !files.has(name));
			if (missing.length > 0) {
				say(`The original game's pictures are not there (${missing.join(' and ')} not found). Nothing was changed.`);
				return;
			}
			await replaceStored(await storageReady, files);
			say(`${files.size} files found. Starting again…`);
			location.reload();
		} catch (error) {
			say(`That did not work: ${error.message}. Nothing was changed.`);
		}
	};

	for (const id of ['originals-folder', 'originals-files']) {
		const picker = document.getElementById(id);
		picker.addEventListener('change', async () => { await use([...picker.files]); picker.value = ''; });
		document.getElementById(id + '-button').addEventListener('click', () => picker.click());
	}
	remove.addEventListener('click', async () => {
		try {
			await replaceStored(await storageReady, new Map());
			location.reload();
		} catch (error) {
			say(`That did not work: ${error.message}.`);
		}
	});
	document.getElementById('originals-close').addEventListener('click', () => panel.close());
	panel.addEventListener('close', () => document.getElementById('screen').focus());
	const open = async () => {
		say('');
		if (!panel.open) panel.showModal();
		const storage = await storageReady;
		const keys = storage.transaction('files').objectStore('files').getAllKeys();
		keys.onsuccess = () => { remove.hidden = !keys.result.some(isOriginal); };
	};
	button.addEventListener('click', open);
	// a folder or a zip dropped anywhere on the title screen
	window.addEventListener('dragover', e => e.preventDefault());
	window.addEventListener('drop', async e => {
		e.preventDefault();
		if (button.hidden) return;
		const files = dropped(e.dataTransfer);
		open();
		try {
			await use(await files);
		} catch (error) {
			say(`That did not work: ${error.message}. Nothing was changed.`);
		}
	});
	button.hidden = false;
	return shown => { button.hidden = !shown; };
}
