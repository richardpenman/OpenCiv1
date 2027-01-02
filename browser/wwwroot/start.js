// The start screen: HD Graphics or Classic Graphics, each starting the game so. Classic Graphics without the original game's
// files asks for the player's copy first: its folder, a zip of it or its files. The pictures and texts among them go into this
// browser's storage, where main.js finds them and the game uses them as the desktop version does. They are read in the page
// only: nothing is sent anywhere.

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
			for (const path of keys.result) if (isOriginal(path)) store.delete(path);
			for (const [name, data] of files) store.put({ path: '/data/' + name, data });
		};
		change.oncomplete = () => resolve();
		change.onerror = change.onabort = () => reject(change.error ?? new Error('the browser\'s storage refused the files'));
	});
}

/** What is stored: whether the original's files are there, and whether the game last had classic graphics. */
function stored(storage) {
	return new Promise((resolve, reject) => {
		const store = storage.transaction('files').objectStore('files'), keys = store.getAllKeys();
		keys.onerror = () => reject(keys.error);
		keys.onsuccess = () => {
			const original = needed.every(name => keys.result.includes('/data/' + name));
			const settings = keys.result.find(path => path.endsWith('/Preferences.json'));
			if (!settings) return resolve({ original, classic: original });
			store.get(settings).onsuccess = e => {
				let classic = true;
				try { classic = JSON.parse(new TextDecoder().decode(e.target.result.data)).ClassicGraphics !== false; } catch { /* (as without settings) */ }
				resolve({ original, classic: original && classic });
			};
		};
	});
}

/**
 * Shows the start screen; gives 'hd' or 'classic' once the player has chosen. Without the screen: ?graphics=hd or
 * ?graphics=classic (if its files are there), and the tests (?test, unless &start=1), which get '' and the stored setting.
 */
export async function chooseGraphics(storageReady) {
	const options = new URLSearchParams(location.search), asked = options.get('graphics');
	if (options.has('test') && options.get('start') !== '1') return '';
	if (asked === 'hd') return asked;

	const element = id => document.getElementById('start' + id);
	const screen = element(''), modes = element('-modes'), add = element('-add'), message = element('-message'), remove = element('-remove');
	const say = text => { message.textContent = text; };
	let storage, last;

	const showModes = async () => {
		const now = await stored(storage);
		last = now.classic ? element('-classic') : element('-hd');
		for (const button of modes.querySelectorAll('.mode')) button.classList.toggle('chosen', button === last);
		remove.hidden = !now.original;
		add.hidden = true;
		modes.hidden = false;
		last.focus();
		return now;
	};
	const showAdd = () => {
		say('');
		modes.hidden = true;
		add.hidden = false;
		element('-folder-button').focus();
	};

	screen.hidden = false;
	storage = await storageReady;
	const first = await showModes();
	if (asked === 'classic') {
		if (first.original) {
			screen.hidden = true;
			return asked;
		}
		showAdd();
	}

	return new Promise(resolve => {
		const start = graphics => {
			screen.hidden = true;
			window.removeEventListener('dragover', over);
			window.removeEventListener('drop', drop);
			document.getElementById('screen').focus();
			resolve(graphics);
		};
		// (one at a time; files is a promise, as those of a dropped folder are still being listed)
		let busy = false;
		const use = async files => {
			if (busy) return;
			busy = true;
			try {
				const chosen = await files;
				if (chosen.length === 0) return;
				say('Reading the files…');
				const found = await collect(chosen);
				const missing = needed.filter(name => !found.has(name));
				if (missing.length > 0) {
					say(`These are not the original game's files (${missing.join(' and ')} not found). Choose another copy, or go back.`);
					return;
				}
				await replaceStored(storage, found);
				start('classic');
			} catch (error) {
				say(`That did not work: ${error.message}.`);
			} finally {
				busy = false;
			}
		};
		const over = e => e.preventDefault();
		const drop = e => {
			e.preventDefault();
			const files = dropped(e.dataTransfer);
			if (add.hidden) showAdd();
			use(files);
		};

		element('-hd').addEventListener('click', () => start('hd'));
		element('-classic').addEventListener('click', async () => {
			if ((await stored(storage)).original) start('classic');
			else showAdd();
		});
		element('-back').addEventListener('click', showModes);
		remove.addEventListener('click', async () => {
			await replaceStored(storage, new Map());
			showModes();
		});
		for (const id of ['-folder', '-files']) {
			const picker = element(id);
			element(id + '-button').addEventListener('click', () => picker.click());
			picker.addEventListener('change', async () => { await use([...picker.files]); picker.value = ''; });
		}
		// Enter takes the last choice, wherever the page's focus went
		screen.addEventListener('keydown', e => { if (e.key === 'Escape' && !add.hidden) showModes(); });
		document.addEventListener('keydown', e => {
			if (e.key === 'Enter' && !screen.hidden && !modes.hidden && !e.target.closest('button')) last.click();
		});
		window.addEventListener('dragover', over);
		window.addEventListener('drop', drop);
	});
}
