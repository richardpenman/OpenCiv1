#!/usr/bin/env python3
"""OpenCiv1 test suite: plays the game and checks it, on the desktop build or in the browser.

    python3 suite.py desktop OUT_DIR [--only NAME[,NAME]] [--full] [--art DIR] [--runner PATH]
    python3 suite.py browser OUT_DIR --site SITE_DIR [--only ...] [--full]
    python3 suite.py compare OUT_DIR --site SITE_DIR [--only ...] [--full] [--art DIR] [--runner PATH]
    python3 suite.py coverage DATA_DIR RESULTS_DIR [RESULTS_DIR ...]

desktop   the game's own tests: every test plays the desktop build headless (tests/ScreenRunner in its
          serve mode) and checks the game's state: open menu, text box, year, units, cities, errors.
browser   the same tests in the WebAssembly build (a site made by browser/build-site.sh) in headless
          Chromium. A test also fails on any browser popup, console error or page error.
compare   runs each test on the desktop and then in the browser, with the same seed and the same keys,
          and compares the game's 320 x 200 screen at every step: the browser must draw what the desktop
          draws. Steps with an animation are compared but cannot fail.
coverage  which of the game's screens the runs reached: each screen is drawn from one of the original game's pictures
          (DATA_DIR's .PIC files), and every run notes the pictures its game loaded (TEST-pictures.txt). Lists, for
          each results folder (a desktop or compare run, or original.py's), the pictures none of its tests reached,
          and fails if there is one. Pictures OpenCiv1 never loads are listed apart (NOT_LOADED).

No original game files are needed or used: the game runs with an empty data folder and the
replacement artwork (--art, a folder of PNG files: by default the repository's art/; --art none for none), and the
original game's files with --data DIR (compare mode then still draws the replacement art, as the browser does).
OUT_DIR/index.html shows every step's picture with the results.

The browser needs Python with the playwright package, and Chromium from `playwright install chromium`
or the CHROMIUM environment variable. The desktop needs a built runner:
    dotnet build tests/ScreenRunner -c Debug
"""
import base64, functools, html, http.server, io, json, os, re, shutil, struct, subprocess, sys, tempfile, threading, time, traceback, zipfile, zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
RUNNER = os.path.join(ROOT, 'tests', 'ScreenRunner', 'bin', 'Debug', 'net8.0', 'ScreenRunner')

TEST_SEED = 1234
LOAD_LIMIT = 120          # seconds for the game to reach the title menu
NEW_GAME_LIMIT = 12       # seconds from "Start a New Game" to the difficulty menu (about 7 s in the browser; it was 27 s)

# the game's key codes (the same table as the desktop window and the page, browser/wwwroot/main.js)
KEYS = {'Escape': 0x1b, 'Enter': 13, 'Backspace': 8, 'Space': 32,
	'ArrowDown': 0x5000, 'ArrowLeft': 0x4b00, 'ArrowRight': 0x4d00, 'ArrowUp': 0x4800,
	'Home': 0x4700, 'End': 0x4f00, 'PageUp': 0x4900, 'PageDown': 0x5100,
	'Alt+a': 0x1e00, 'Alt+e': 0x2e00, 'Alt+d': 0x2000, 'Alt+f': 0x2001, 'Alt+g': 0x2200, 'Alt+h': 0x2300,
	'Alt+m': 0x3200, 'Alt+o': 0x1800, 'Alt+q': 0x1000, 'Alt+r': 0x1300, 'Alt+v': 0x2f00, 'Alt+w': 0x1100}
KEYS.update({f'F{i}': 0x3a00 + (i << 8) for i in range(1, 11)})


def file_label(label):
	"""A step's label as part of a file name: without the characters that Windows and GitHub's artifacts refuse."""
	return re.sub(r'[\\/:*?"<>|\r\n]', '', label)


class Failure(Exception):
	pass


# --- one game: the steps the tests use, on either build ---

def differing(rgb, ref_rgb, moving=None):
	"""How many pixels of two 320 x 200 RGB screens differ (all of them if one is missing), leaving out moving pixels."""
	if rgb is None or ref_rgb is None or len(rgb) != len(ref_rgb):
		return 320 * 200
	return sum(1 for j in range(0, len(rgb), 3) if rgb[j:j + 3] != ref_rgb[j:j + 3] and not (moving and moving[j // 3]))


def recording(game):
	"""The desktop run of a comparison: it notes which pixels of each step change by themselves."""
	game.record_moving = True
	return game


class Game:
	"""The tests' view of one game. An engine (DesktopGame, BrowserGame) gives the state, the keys and the pictures."""

	def __init__(self, out, name, reference=None):
		self.out, self.name = out, name
		self.reference = reference     # compare: the desktop run's screens, by step number
		self.record_moving = False     # compare, desktop run: also note the pixels that change by themselves
		self.steps = []                # (label, picture file, note, comparison or None)
		self.problems = []             # popups, console and page errors, found while the test runs
		self.log = []                  # the game's console lines, with the time into the test
		self.layout_problems = []      # (step label, problem) from the game's layout checks (desktop)
		self.missing = []              # pictures the game could not find (shown as blank areas)
		self.env = {}                  # environment for the game (test hooks such as OPENCIV1_TEST_TOUR; desktop only)
		self.started = time.time()

	# what an engine gives

	def state(self):
		raise NotImplementedError

	def press(self, name):
		raise NotImplementedError

	def type(self, text):
		raise NotImplementedError

	def click(self, x, y):
		"""A left click at a point of the game's 320 x 200 screen."""
		raise NotImplementedError

	def picture(self, path):
		"""Saves what the player sees (with the hi-res artwork) as a PNG."""
		raise NotImplementedError

	def screen(self):
		"""The game's own 320 x 200 screen, as RGB bytes."""
		raise NotImplementedError

	def launch(self):
		raise NotImplementedError

	def layout(self):
		"""The layout problems and missing pictures the game found since the last call, or None without layout checks."""
		return None

	def collect_layout(self, label):
		report = self.layout()
		if not report:
			return []
		for name in report.get('missing', []):
			if name not in self.missing:
				self.missing.append(name)
		problems = [p for p in report.get('problems', []) if not any(known in p for known in AS_ORIGINAL)]
		self.layout_problems += [(label, problem) for problem in problems]
		return problems

	def restart(self):
		"""Ends the game and starts it again, keeping the saved games."""
		raise NotImplementedError

	def close(self):
		with open(os.path.join(self.out, f'{self.name}-console.txt'), 'w') as f:
			f.write('\n'.join(self.log) + '\n')

	def note_pictures(self):
		"""Adds the pictures the game loaded (the screens it reached) to NAME-pictures.txt, for `suite.py coverage`."""
		try:
			pictures = self.command('pictures')
		except Exception:          # the game has ended or stopped: its pictures are not known
			return
		with open(os.path.join(self.out, f'{self.name}-pictures.txt'), 'a') as f:
			f.write('\n'.join(p for p in pictures.split(',') if p) + '\n')

	# state and waiting

	def check(self):
		if self.problems:
			raise Failure(self.problems[0])
		error = self.state().get('error')
		if error:
			raise Failure('the game stopped with an error: ' + '\n'.join(error.splitlines()[:12]))

	def wait(self, what, predicate, limit=30):
		"""Waits until predicate(state) is true; returns the seconds it took."""
		start = time.time()
		while True:
			self.check()
			state = self.state()
			if state and predicate(state):
				return time.time() - start
			if time.time() - start > limit:
				self.snap('timeout')
				raise Failure(f'{what}: not within {limit} s (menu {state.get("menu", "")[:60]!r}, text box {state.get("textBox", "")!r}, year {state.get("year")})')
			time.sleep(0.1)

	def settle(self, quiet=0.4, limit=8):
		"""Waits until the game has taken every key and is waiting for the player again: it keeps looking for a key and
		the screen stays unchanged for a moment, or it keeps looking for a key for a second (a screen that moves while
		it waits, such as the map's water). Without that signal (an older build) only the screen counts."""
		self.wait('the game to take the keys', lambda s: s.get('keys', 1) == 0, 30)
		start = time.time()
		# a click it has not taken yet: on a busy machine the picture would show the screen before it (a screen that takes
		# only keys leaves the click waiting, so this is no error)
		while self.state().get('clicks', 0) > 0 and time.time() - start < 5:
			time.sleep(0.05)
		start = time.time()
		last, since, idle_since = None, time.time(), None
		# (a game still busy, as with drawing the palace, which takes the browser half a minute on a busy machine, has
		# not shown yet what the picture is for)
		while time.time() - start < limit or (self.state().get('idleMs', 0) >= 500 and time.time() - start < 60):
			self.check()
			state = self.state()
			now = time.time()
			if state.get('changes') != last:
				last, since = state.get('changes'), now
			waiting = state.get('idleMs', 0) < 250 and state.get('keys', 1) == 0
			idle_since = (idle_since or now) if waiting else None
			if 'idleMs' not in state:
				if now - since >= 0.8:
					return
			elif waiting and now - idle_since >= 0.3 and (now - since >= quiet or now - idle_since >= 1.0):
				return      # waiting for 0.3 s at least: a game busy after taking a key stops looking for keys
			time.sleep(0.05)

	def quiet(self):
		"""True when the game waits for the player for a second (or, without that signal, its screen stays still)."""
		first = self.state()
		if 'idleMs' in first:
			end = time.time() + 1.0
			while time.time() < end:
				state = self.state()
				if state.get('idleMs', 999) >= 250 or state.get('keys', 1):
					return False
				time.sleep(0.05)
			return True
		time.sleep(1.0)
		return self.state().get('changes') == first.get('changes')

	def menu(self):
		return self.state().get('menu', '')

	def wait_menu(self, text, limit=30):
		return self.wait(f'menu {text!r}', lambda s: text.lower() in s.get('menu', '').lower(), limit)

	def menu_gone(self, text, limit=30):
		return self.wait(f'menu {text!r} to close', lambda s: text.lower() not in s.get('menu', '').lower(), limit)

	# input

	def key(self, name, times=1):
		for _ in range(times):
			self.press(name)
			time.sleep(0.05)

	def choose(self, option, limit=30):
		"""Picks the menu option whose text contains option (lines that start with a space are the options)."""
		self.wait(f'a menu with {option!r}', lambda s: option.lower() in s.get('menu', '').lower(), limit)
		options = [line for line in self.menu().split('\n') if line.startswith(' ')]
		index = next(i for i, line in enumerate(options) if option.lower() in line.lower())
		self.key('ArrowUp', len(options))
		self.key('ArrowDown', index)
		self.key('Enter')

	def choose_index(self, title, index, limit=30):
		"""Picks the option at index (from 0) in the menu whose text contains title."""
		self.wait_menu(title, limit)
		options = [line for line in self.menu().split('\n') if line.startswith(' ')]
		self.key('ArrowUp', len(options))
		self.key('ArrowDown', index)
		self.key('Enter')

	# pictures

	def snap(self, label, note='', animated=False):
		"""Saves the step's picture; when comparing, also compares the game's screen with the desktop's at this step."""
		number = len(self.steps) + 1
		file = f'{self.name}-{number:02d}-{file_label(label)}.png'
		state = self.state()
		if animated and not (state.get('menu') or state.get('dialog') or state.get('textBox') or state.get('waitingForKey') or state.get('orders')):
			# (the game asks for nothing: half a map, or an animation between two screens, that the other build may not show)
			self.passing = getattr(self, 'passing', []) + [label]
		self.picture(os.path.join(self.out, file))
		# the random numbers the game has drawn by this step: where two builds part, the first step they differ at
		with open(os.path.join(self.out, f'{self.name}-draws.txt'), 'a') as f:
			f.write(f'{number:02d} {self.state().get("draws", "?")} {label}\n')
		comparison = None
		rgb = self.screen()
		if rgb is not None:
			with open(os.path.join(self.out, f'{self.name}-{number:02d}.rgb'), 'wb') as f:
				f.write(rgb)
			if self.record_moving and not animated:
				# the blinking unit, flowing water and other small animations: the browser is not judged on these pixels
				moving = bytearray(len(rgb) // 3)
				for _ in range(6):
					time.sleep(0.3)
					later = self.screen()
					if later is not None and len(later) == len(rgb):
						for j in range(0, len(rgb), 3):
							if later[j:j + 3] != rgb[j:j + 3]:
								moving[j // 3] = 1
				if any(moving):
					with open(os.path.join(self.out, f'{self.name}-{number:02d}.moving'), 'wb') as f:
						f.write(moving)
		if self.reference is not None and label not in ('timeout', 'failed'):
			comparison = self.compare(number, label, rgb, animated)
			# the active unit blinks on the map: look again a few times and keep the closest frame
			for _ in range(8):
				if not comparison.get('pixels') or animated:
					break
				time.sleep(0.25)
				again = self.screen()
				reference = self.reference.get(self.__dict__.get('matched_reference', {}).get(number, number), (None, None, None))
				if again is not None and differing(again, reference[1], reference[2]) < comparison['pixels']:
					rgb = again
					with open(os.path.join(self.out, f'{self.name}-{number:02d}.rgb'), 'wb') as f:
						f.write(rgb)
					self.picture(os.path.join(self.out, file))
					comparison = self.compare(number, label, rgb, animated)
		problems = self.collect_layout(label)
		if problems:
			note = (note + '\n' if note else '') + '\n'.join(f'LAYOUT: {p}' for p in problems)
		self.steps.append((label, file, note, comparison))

	def animation(self, key, label, limit=8, whole=False, keep=None):
		"""Presses KEY (or calls it, a function of the game that presses keys) and records every screen the game shows,
		from when it takes the first key, while it plays the animation that follows (see
		TestProbe.RecordFrame); each different screen, in the order first shown, is a step of its own, which the browser
		must show as the desktop does. The screen before the key, whose blinking unit is at any phase, and a loop's
		repeats, such as a blinking unit's, are left out. WHOLE: the recording goes on until an animation that a key
		cuts short (the invaders' march) has played to its end, so that it stops at the same frame in a slower build;
		KEEP: only the first so many different screens are steps."""
		self.command('record start')
		if callable(key):
			key(self)
		else:
			self.key(key)
		if whole:
			self.wait('the animation to start', lambda s: s.get('animationMs', 999999) < 2000, 60)
			self.wait('the animation to end', lambda s: s.get('animationMs', 0) >= 2000 and not s.get('fading'), ANIMATION_LIMIT)
		self.settle(limit=limit)
		count = int(self.command('record stop'))
		frames, seen = [], set()
		for n in range(1, count):
			rgb = base64.b64decode(self.command(f'record frame {n}'))
			if rgb not in seen:
				seen.add(rgb)
				frames.append(rgb)
		if keep is not None:
			frames = frames[:keep]
		for k, rgb in enumerate(frames, 1):
			number = len(self.steps) + 1
			file = f'{self.name}-{number:02d}-{file_label(label)} frame {k}.png'
			write_png(os.path.join(self.out, file), 320, 200, rgb)
			with open(os.path.join(self.out, f'{self.name}-{number:02d}.rgb'), 'wb') as f:
				f.write(rgb)
			comparison = self.compare(number, f'{label} frame {k}', rgb, False) if self.reference is not None else None
			self.steps.append((f'{label} frame {k}', file, '', comparison))
		return frames

	def compare(self, number, label, rgb, animated):
		# the desktop's step of the same name (the first not compared yet): a screen one build shows once more than the
		# other (a picture taken twice while it was drawn) does not put every later step out of line
		# (a step looked at again keeps the desktop step it was matched with)
		matched = self.__dict__.setdefault('matched_reference', {})
		if number not in matched:
			used = set(matched.values())
			matches = [n for n, (ref_label, _, _) in sorted(self.reference.items()) if ref_label == label and n not in used]
			if not matches:
				return {'error': f'the desktop run has no step {label!r}', 'animated': animated}
			matched[number] = matches[0]
		ref_label, ref_rgb, moving = self.reference[matched[number]]
		number = matched[number]
		if rgb is None or ref_rgb is None or len(rgb) != len(ref_rgb):
			return {'error': 'no screen to compare', 'animated': animated}
		differ = bytearray(len(rgb) // 3)
		count = 0
		for i in range(len(differ)):
			j = i * 3
			if rgb[j:j + 3] != ref_rgb[j:j + 3] and not (moving and moving[i]):
				differ[i] = 1
				count += 1
		files = {}
		if count:
			files['desktop'] = f'{self.name}-{number:02d}-desktop.png'
			files['difference'] = f'{self.name}-{number:02d}-difference.png'
			write_png(os.path.join(self.out, files['desktop']), 320, 200, ref_rgb)
			marked = bytearray(ref_rgb)
			for i, d in enumerate(differ):
				j = i * 3
				marked[j:j + 3] = b'\xff\x00\xff' if d else bytes(v // 3 for v in ref_rgb[j:j + 3])
			write_png(os.path.join(self.out, files['difference']), 320, 200, bytes(marked))
		return {'pixels': count, 'animated': animated, **files}

	# common sequences

	def open(self):
		self.launch()
		took = self.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), LOAD_LIMIT)
		self.settle()
		self.snap('title', f'title menu after {took:.0f} s')
		return took

	def start(self, earth=False, tribe=None, difficulty='Chieftain', civilizations=None, name='Tester'):
		"""From the title menu to the first turn; returns the seconds to the difficulty menu."""
		self.choose('EARTH' if earth else 'Start a New Game')
		# with the original pictures the creation story plays first: a key skips it
		began = time.time()
		story_seen = False
		while 'difficulty level' not in self.menu().lower() and time.time() - began < 120:
			self.check()
			state = self.state()
			# only while the game waits for a key (the story): a key sent while it loads would pick the difficulty
			if not state.get('menu') and not state.get('textBox') and state.get('idleMs', 999) < 250 and time.time() - began > 3:
				if not story_seen:
					self.snap('creation story', animated=True)
					story_seen = True
				self.key('Enter')
				began = time.time()          # the time to the menu counts from the skipped story
			time.sleep(0.5)
		took = self.wait_menu('Difficulty Level', 10) + (time.time() - began)
		self.settle()
		self.snap('difficulty', f'difficulty menu after {took:.1f} s')
		self.choose(difficulty)
		self.wait_menu('Level of Competition')
		self.settle()
		self.snap('competition')
		if civilizations:
			self.choose(civilizations)
		else:
			self.key('Enter')                 # 7 civilizations are selected, although 14 are above them
		self.wait_menu('Pick your tribe')
		self.settle()
		self.snap('tribes')
		if tribe:
			self.choose(tribe)
		else:
			self.key('Enter')
		self.wait('the name text box', lambda s: s.get('textBox'), 30)
		self.settle()
		self.snap('name box', animated=True)          # the cursor blinks
		self.key('Backspace', 15)
		self.type(name)
		self.snap('name typed', animated=True)
		self.key('Enter')
		self.wait('the text box to close', lambda s: not s.get('textBox'))
		# the intro and notes until the first turn: settlers on the map, waiting for orders
		limit = time.time() + 120
		while time.time() < limit:
			state = self.state()
			if state.get('page'):
				return took          # a test hook shows its pages (see tour)
			if state.get('waitingForKey') or state.get('menu'):
				self.key('Enter')
				self.settle(limit=4)
			elif state.get('units') and not state.get('textBox') and self.quiet():
				if not self.state().get('waitingForKey'):
					break
			elif not state.get('units'):
				self.key('Enter')
				self.settle(limit=4)
		self.wait('the first turn', lambda s: s.get('units') and s.get('year') == -4000, 30)
		self.dismiss_notes()
		self.snap('first turn', animated=True)          # the active unit blinks
		if self.state().get('civilizations') != int((civilizations or '7').split()[0]):
			raise Failure(f'{civilizations or "the default"} was picked, but {self.state().get("civilizations")} civilizations play')
		return took

	def dismiss_notes(self, watch=2.0):
		"""Closes notes that wait for a key and answers questions (menus) with their first choice, also ones that
		come up within a moment (for example which technology to research)."""
		end = time.time() + watch
		while time.time() < end:
			state = self.state()
			if state.get('waitingForKey') or (state.get('menu') and not state.get('textBox')):
				self.key('Enter')
				self.settle(limit=4)
				end = time.time() + watch
			time.sleep(0.2)


class DesktopGame(Game):
	"""The desktop build, headless: tests/ScreenRunner --serve, one command per line on its stdin."""

	def __init__(self, out, name, art, runner, reference=None, data=None, replace_originals=False):
		super().__init__(out, name, reference)
		self.art, self.runner = art, runner
		self.folder = os.path.join(out, f'{name}-desktop')
		# an empty data folder (no original game files), in the output folder rather than the system's temporary one
		self.empty = os.path.join(out, f'{name}-empty-data')
		os.makedirs(self.empty, exist_ok=True)
		self.data = data or self.empty        # the data folder: by default empty, no original game files
		self.process = None
		self.keep_home = False
		self.replace_originals = replace_originals

	def launch(self):
		if self.process:
			return
		command = [self.runner, '--serve', self.folder, '--data', self.data, '--seed', str(TEST_SEED), '--game-text-box', '--check-layout']
		if self.replace_originals:
			command.append('--replace-originals')      # the replacement art even where the original files are
		if self.art:
			command += ['--art', self.art]
		if self.keep_home:
			command.append('--keep-home')
		environment = dict(os.environ)
		local_dotnet = os.path.expanduser('~/.dotnet')
		if 'DOTNET_ROOT' not in environment and os.path.isdir(local_dotnet):
			environment['DOTNET_ROOT'] = local_dotnet          # a .NET installed in the home folder
		environment.update(self.env)
		self.process = subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
			text=True, bufsize=1, env=environment)

	def command(self, line):
		self.process.stdin.write(line + '\n')
		self.process.stdin.flush()
		while True:
			answer = self.process.stdout.readline()
			if not answer:
				raise Failure(f'the desktop runner ended (at {line!r})')
			if answer.startswith('@@ '):
				answer = answer[3:].rstrip('\n')
				if answer.startswith('error:') or answer.startswith('unknown command'):
					raise Failure(f'runner: {answer} (at {line!r})')
				return answer
			self.log.append(f'{time.time() - self.started:7.1f} s  {answer.rstrip()[:300]}')
			if answer.startswith('error box:'):
				self.problems.append(answer.rstrip())

	def state(self):
		return json.loads(self.command('state'))

	def layout(self):
		return json.loads(self.command('layout')) if self.process else None

	def press(self, name):
		code = KEYS.get(name, ord(name) if len(name) == 1 else None)
		if code is None:
			raise Failure(f'unknown key {name!r}')
		self.command(f'key {code}')

	def type(self, text):
		for c in text:
			self.command(f'key {ord(c)}')
			time.sleep(0.06)

	def click(self, x, y):
		self.command(f'click {x} {y}')

	def hover(self, x, y):
		"""The pointer moves to a point of the game's 320 x 200 screen, no button pressed."""
		self.command(f'hover {x} {y}')

	move = hover

	def picture(self, path):
		self.command(f'snap {path}')

	def screen(self):
		path = os.path.join(self.folder, 'screen.rgb')
		if self.command(f'screen {path}') != 'ok':
			return None
		with open(path, 'rb') as f:
			return f.read()

	def stop(self):
		if self.process:
			self.note_pictures()
			try:
				self.command('quit')
			except Exception:
				pass
			try:
				self.process.wait(10)
			except subprocess.TimeoutExpired:
				self.process.kill()
			for stream in (self.process.stdin, self.process.stdout):
				try:
					stream.close()
				except OSError:
					pass
			self.process = None

	def restart(self):
		self.stop()
		self.keep_home = True
		self.launch()

	def give_originals(self, files):
		"""Takes the files from a zip, as the window's start screen does, and starts the game with them."""
		self.replace_originals = False     # (the comparison with the browser sets it, where these files would not show)
		path = os.path.join(self.out, f'{self.name}-originals.zip')
		with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED) as z:
			for name, data in files.items():
				z.writestr(f'CIV/{name.lower()}', data)
		self.command(f'originals {path}')
		os.remove(path)
		self.restart()

	def close(self):
		self.stop()
		shutil.rmtree(self.empty, ignore_errors=True)
		super().close()


class BrowserGame(Game):
	"""The WebAssembly build in a page of headless Chromium (with ?test: the page publishes the game's state)."""

	def __init__(self, out, name, browser, url, reference=None):
		super().__init__(out, name, reference)
		self.url = url
		self.context = browser.new_context(viewport={'width': 1280, 'height': 860})
		self.page = self.context.new_page()
		self.page.on('dialog', self._dialog)
		self.page.on('console', self._console)
		self.page.on('pageerror', lambda e: self.problems.append(f'page error: {e}'))

	def _dialog(self, dialog):
		self.problems.append(f'browser popup ({dialog.type}): {dialog.message}')
		dialog.dismiss()

	def _console(self, message):
		if 'OpenCiv1' in message.text and 'frames:' not in message.text:
			self.log.append(f'{time.time() - self.started:7.1f} s  {message.text[:300]}')
		# the data folder check gets a 404 by design: the site has no original game files
		if message.type == 'error' and 'status of 404' not in message.text:
			self.problems.append(f'console error: {message.text[:300]}')

	def launch(self):
		if self.page.url.startswith(self.url):
			return
		self.page.goto(f'{self.url}?test&seed={TEST_SEED}')
		self.wait('the game to start', lambda s: s.get('running'), LOAD_LIMIT)
		self.page.locator('#screen').click(position={'x': 2, 'y': 2})   # focus, outside the menu box

	def restart(self):
		time.sleep(3)                  # the host hands new files to the page's storage about once a second
		self.page.goto(f'{self.url}?test&seed={TEST_SEED}')      # (the same page again; without the start screen of give_originals)
		self.wait('the game to start', lambda s: s.get('running'), LOAD_LIMIT)
		self.page.locator('#screen').click(position={'x': 2, 'y': 2})

	def give_originals(self, files):
		"""The page's start screen: Classic Graphics asks for the original game's files. A zip without the game's pictures is
		refused; HD Graphics starts without them; a good zip starts the game, and so does one dropped on the page."""
		def pack(content):
			packed = io.BytesIO()
			with zipfile.ZipFile(packed, 'w', zipfile.ZIP_DEFLATED) as z:
				for inner, data in content.items():
					z.writestr(f'CIV/{inner.lower()}', data)
			return packed.getvalue()

		def choose(name, content):
			self.page.locator('#start-files').set_input_files({'name': f'{name}.zip', 'mimeType': 'application/zip', 'buffer': pack(content)})

		def drop(name, content):
			self.page.evaluate('''([name, data]) => {
				const transfer = new DataTransfer();
				transfer.items.add(new File([Uint8Array.from(atob(data), c => c.charCodeAt(0))], name));
				window.dispatchEvent(new DragEvent('drop', { dataTransfer: transfer, cancelable: true }));
			}''', [f'{name}.zip', base64.b64encode(pack(content)).decode()])

		def start_screen():
			time.sleep(3)                  # (see restart)
			self.page.goto(f'{self.url}?test&start=1&seed={TEST_SEED}')
			self.page.locator('#start-hd').wait_for(timeout=30000)

		def started(classic):
			self.page.locator('#start').wait_for(state='hidden', timeout=30000)
			self.wait('the title menu', lambda s: s.get('running') and 'Start a New Game' in s.get('menu', ''), LOAD_LIMIT)
			if self.state().get('classicGraphics') != classic:
				raise Failure(f'classic graphics are {"off" if classic else "on"} after the start screen')

		start_screen()
		self.picture_of_page('start screen')
		self.page.locator('#start-classic').click()
		choose('others', {'READ.ME': b'no pictures', 'KING.TXT': b'text'})
		self.page.locator('#start-message', has_text='not found').wait_for(timeout=10000)
		self.picture_of_page('original files refused')
		self.page.locator('#start-back').click()
		self.page.locator('#start-classic').click()
		choose('originals', files)
		started(True)
		start_screen()
		self.page.locator('#start-hd').click()
		started(False)
		start_screen()
		self.page.locator('#start-remove').click()
		self.page.locator('#start-remove').wait_for(state='hidden', timeout=10000)
		drop('originals', files)
		started(True)
		self.page.locator('#screen').click(position={'x': 2, 'y': 2})

	def picture_of_page(self, name):
		self.page.screenshot(path=os.path.join(self.out, f'{self.name}-page-{name}.png'))

	def state(self):
		return self.page.evaluate('window.openciv1State || null') or {}

	def command(self, line):
		"""A test command that changes the game (see TestProbe.RunGameCommand), as the desktop runner takes it."""
		self.page.evaluate('line => { window.openciv1Answer = null; window.openciv1Command = line; }', line)
		self.page.wait_for_function('window.openciv1Answer !== null && window.openciv1Answer !== undefined', timeout=30000)
		answer = self.page.evaluate('window.openciv1Answer')
		if answer.startswith('error:') or answer.startswith('unknown command'):
			raise Failure(f'browser: {answer} (at {line!r})')
		return answer

	def press(self, name):
		self.page.keyboard.press(name)

	def type(self, text):
		self.page.keyboard.type(text, delay=60)

	def click(self, x, y):
		box = self.page.locator('#screen').bounding_box()
		self.page.mouse.click(box['x'] + (x + 0.5) * box['width'] / 320, box['y'] + (y + 0.5) * box['height'] / 200)

	def move(self, x, y):
		box = self.page.locator('#screen').bounding_box()
		self.page.mouse.move(box['x'] + (x + 0.5) * box['width'] / 320, box['y'] + (y + 0.5) * box['height'] / 200)

	def picture(self, path):
		self.page.locator('#screen').screenshot(path=path)

	def screen(self):
		self.page.evaluate('window.openciv1Screen = null; window.openciv1WantScreen = true')
		try:
			self.page.wait_for_function('window.openciv1Screen !== null', timeout=10000)
		except Exception:
			if not self.state().get('running', True):
				return None          # the game has ended: the page no longer sends its screen
			raise
		data = self.page.evaluate('window.openciv1Screen')
		return base64.b64decode(data) if data else None

	def close(self):
		self.note_pictures()
		super().close()
		self.context.close()


def original_stand_ins():
	"""Files named as the original game's map and unit pictures and in their form, which are neither: two maps of our own
	saved games, with a palette before them (there are no original files in the repository)."""
	colours = b''.join(bytes((i >> 2, (i * 7 & 255) >> 2, 63 - (i >> 2))) for i in range(256))
	palette = b'M0' + struct.pack('<HBB', 2 + len(colours), 0, 255) + colours
	saves = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'saves')
	out = {}
	for name, save in (('TER257.PIC', 'CIVIL1.MAP'), ('SP257.PIC', 'CIVIL2.MAP')):
		with open(os.path.join(saves, save), 'rb') as f:
			out[name] = palette + f.read()
	return out


def write_png(path, width, height, rgb):
	rows = b''.join(b'\x00' + rgb[y * width * 3:(y + 1) * width * 3] for y in range(height))
	def chunk(kind, data):
		return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)
	with open(path, 'wb') as f:
		f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0))
			+ chunk(b'IDAT', zlib.compress(rows, 6)) + chunk(b'IEND', b''))


# --- the tests ---
# Each takes a fresh Game (no saved games) and raises Failure when something is wrong.

# Earth start squares (map squares of the replacement Earth map) by nationality ID, see ReplacementEarthStarts
EARTH_STARTS = {1: ('Romans', 35, 18), 2: ('Babylonians', 45, 22), 3: ('Germans', 35, 13), 4: ('Egyptians', 41, 23),
	5: ('Americans', 12, 19), 6: ('Greeks', 38, 19), 7: ('Indians', 57, 24), 9: ('Russians', 45, 13), 10: ('Zulus', 40, 41),
	11: ('French', 32, 16), 12: ('Aztecs', 5, 23), 13: ('Chinese', 66, 19), 14: ('English', 75, 41), 15: ('Mongols', 64, 15)}

# every two tribes start at least this many squares apart on the replacement Earth map
EARTH_SPACING = 3

# the tribe menu names a tribe by its adjective
MENU_NAMES = {'Zulus': 'Zulu', 'Aztecs': 'Aztec', 'French': 'French', 'Chinese': 'Chinese', 'English': 'English'}


def test_title(game):
	"""The game starts and shows the title menu, without errors (or, in the browser, popups)."""
	game.open()


def test_new_game(game):
	"""A random world: the difficulty menu comes quickly, names are typed in the game's own text box,
	and the game starts with a settler on land."""
	game.open()
	took = game.start()
	if took > NEW_GAME_LIMIT:
		raise Failure(f'the difficulty menu took {took:.1f} s (limit {NEW_GAME_LIMIT} s)')
	state = game.state()
	if state.get('leader') != 'Tester':
		raise Failure(f'the leader is {state.get("leader")!r}, not the typed name')
	on_water = [u for u in state['units'] if u['terrain'] == 'Water']
	if on_water:
		raise Failure(f'units start in the sea: {on_water}')


def check_earth_start(game, tribe):
	state = game.state()
	nationality = state.get('nationality')
	if nationality not in EARTH_STARTS:
		raise Failure(f'unexpected nationality {nationality}')
	nation, x, y = EARTH_STARTS[nationality]
	if nation != tribe:
		raise Failure(f'picked {tribe}, playing as {nation}')
	settlers = [u for u in state['units'] if u['type'] == 'Settler']
	if not settlers:
		raise Failure(f'no settlers: {state["units"]}')
	far = [u for u in settlers if max(abs(u['x'] - x), abs(u['y'] - y)) > 2]
	if far:
		raise Failure(f'{tribe} start at {[(u["x"], u["y"]) for u in far]}, expected near {(x, y)}')
	if any(u['terrain'] == 'Water' for u in settlers):
		raise Failure(f'{tribe} settlers start in the sea')


def earth_test(tribe):
	def test(game):
		game.open()
		game.start(earth=True, tribe=MENU_NAMES.get(tribe, tribe[:-1]))
		check_earth_start(game, tribe)
	test.__doc__ = f'Earth as the {tribe}: the settlers start on land at their historic home.'
	return test


def found_city(game, name):
	game.dismiss_notes()
	game.key('b')
	game.wait('the city name text box', lambda s: s.get('textBox'), 30)
	game.settle()
	game.snap('city name box', animated=True)
	game.key('Backspace', 15)
	game.type(name)
	game.key('Enter')
	game.wait('the city', lambda s: any(c['name'] == name for c in s.get('cities', [])), 30)
	game.settle()
	game.snap('city founded', animated=True)     # (the settlers' wagons roll on in the picture of a new city)
	# the note about the first project, then the new city's picture with its name and year, then the city screen
	for step in range(6):
		state = game.state()
		if state.get('waitingForKey') or state.get('menu'):
			game.key('Enter')
		else:
			game.key('Escape')
		game.settle(limit=4)
		game.snap(f'after city {step + 1}', animated=True)   # the settlers' wagons roll in


def end_turn(game):
	year = game.state().get('year')
	for _ in range(30):
		if game.state().get('year') != year:
			break
		state = game.state()
		if state.get('menu') or state.get('waitingForKey'):
			game.key('Enter')
		else:
			game.key('Space')
		game.settle(limit=3)
	game.wait('the next year', lambda s: s.get('year') != year, 60)
	game.dismiss_notes()
	game.settle()


def test_found_city(game):
	"""Building a city asks for its name in the game's text box and makes the city."""
	game.open()
	game.start()
	found_city(game, 'Testtown')
	game.snap('map with city', animated=True)


def player_view(game):
	"""What the player sees, as a picture at the scale of its height (None without the PIL package)."""
	try:
		from PIL import Image
	except ImportError:
		return None
	path = os.path.join(game.out, 'player-view.png')
	game.picture(path)
	with Image.open(path) as picture:
		view = picture.convert('RGB')
	os.remove(path)
	return view


def check_world_map(game):
	"""The world map shows the land the player has seen, not only the cities and units on it."""
	view = player_view(game)
	if view is None:
		return
	drawn = sum(view.convert('L').histogram()[1:]) / (view.height / 200) ** 2
	# the settlers see at least the 9 squares around them, of 4 x 4 pixels each; the settlers themselves take 9 pixels,
	# with a black shadow of 7
	if drawn < (9 * 16) - 7:
		raise Failure(f'the world map misses land: only {drawn:.0f} pixels are drawn')


def check_city_land(game):
	"""The map's city names stay off the land on the city screen: no long line of one light colour there."""
	view = player_view(game)
	if view is None:
		return
	scale = view.height / 200
	left = (view.width - (320 * scale)) / 2
	land = view.crop((round(left + (128 * scale)), round(24 * scale), round(left + (207 * scale)), round(103 * scale)))
	for y in range(land.height):
		run, last = 0, None
		for x in range(land.width):
			colour = land.getpixel((x, y))
			run = run + 1 if colour == last and min(colour) > 200 else 1
			last = colour
			if run >= 6 * scale:
				raise Failure(f'a city name covers the land on the city screen (a light line {run} pixels long, {y} from its top)')


def test_reports(game):
	"""Every report (F1 to F10) opens and closes."""
	game.open()
	game.start()
	for number in range(1, 11):
		game.dismiss_notes()
		game.key(f'F{number}')
		game.settle(limit=6)
		game.snap(f'F{number}')
		if number == 10:
			check_world_map(game)
		for _ in range(3):
			game.key('Escape')
			game.settle(limit=3)
		game.check()
	game.snap('after reports', animated=True)


def look(game, label, close='Escape', times=1):
	"""Takes a picture of what is open, then closes it."""
	game.settle(limit=6)
	game.snap(label)
	for _ in range(times):
		game.key(close)
		game.settle(limit=4)
	game.check()


def test_screens(game):
	"""The screens the other tests do not reach: the top menus, the palace, the city screen and its view of the city,
	the tax rate and the demographics."""
	game.open()
	game.start()
	for key, name in (('g', 'game'), ('o', 'orders'), ('a', 'advisors'), ('w', 'world'), ('e', 'civilopedia')):
		game.dismiss_notes()
		game.key(f'Alt+{key}')
		look(game, f'{name} menu')
	game.dismiss_notes()
	game.click(40, 62)                 # the bar under the small map: the palace
	look(game, 'palace', 'Enter')
	game.dismiss_notes()
	found_city(game, 'Viewtown')
	game.dismiss_notes()
	game.click(200, 112)               # the city, in the middle of the map
	game.settle(limit=6)
	game.snap('city screen')
	check_city_land(game)
	game.click(210, 110)               # View: the city from the hill, and back to its screen
	look(game, 'city view')
	look(game, 'city screen again')
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('Tax Rate')
	look(game, 'tax rate')
	game.dismiss_notes()
	game.key('Alt+w')
	game.choose('Demographics')
	look(game, 'demographics')
	game.snap('after screens', animated=True)


def test_title_screens(game):
	"""The title menu's other screens: the Hall of Fame and the steps of Customize World."""
	game.open()
	game.choose('Hall of Fame')
	look(game, 'hall of fame')
	game.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), 30)
	game.choose('Customize World')
	for step in ('land mass', 'temperature', 'climate', 'age'):
		game.settle(limit=6)
		game.snap(step)
		game.key('Enter')
	# then the story of the world's making, as for a new game: Escape only while the game waits for a key with no menu
	# shown, as a key sent while the story loads its next picture would reach the difficulty menu and choose from it
	for _ in range(30):
		game.settle(limit=20)
		if game.menu():
			break
		game.key('Escape')
	game.wait('the difficulty menu', lambda s: 'Chieftain' in s.get('menu', ''), 30)
	game.settle()
	game.snap('difficulty after customize')


def test_civilopedia(game):
	"""Every part of the Civilopedia: its list, then the first page of the list."""
	game.open()
	game.start()
	for part in ('Complete', 'Advances', 'Improvements', 'Unit Types', 'Terrain', 'Miscellaneous'):
		for _ in range(4):
			game.dismiss_notes()
			game.key('Alt+e')
			game.settle(limit=4)
			if part.lower() in game.menu().lower():
				break
			game.key('Escape')
			game.settle(limit=3)
		game.choose(part)
		game.settle(limit=6)
		game.snap(f'{part.lower()} list')
		game.click(20, 20)               # the first entry
		# with the Civilopedia's text on, as the original: the description first, then (after a key) the facts
		look(game, f'{part.lower()} page', 'Enter')
		look(game, f'{part.lower()} facts', times=2)
	game.snap('after civilopedia', animated=True)


def test_more_screens(game):
	"""The game options, the spaceships, and the city's production list and buy question."""
	game.open()
	game.start()
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('Preferences')
	look(game, 'preferences')
	game.dismiss_notes()
	game.key('Alt+w')
	game.settle(limit=4)
	if 'space' in game.menu().lower():
		game.choose('SpaceShips')
		look(game, 'spaceships')
	else:
		game.key('Escape')
	game.dismiss_notes()
	found_city(game, 'Buytown')
	game.dismiss_notes()
	game.click(200, 112)                 # the city, in the middle of the map
	game.settle(limit=6)
	game.snap('city screen')
	game.key('c')
	look(game, 'production list')
	game.key('b')
	look(game, 'buy question')
	look(game, 'city screen again')
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('View Replay')
	look(game, 'replay', times=3)
	game.snap('after more screens', animated=True)


def test_end_turn(game):
	"""After founding a city, skipping every unit ends the turn: five turns go by."""
	game.open()
	game.start()
	found_city(game, 'Turntown')
	for turn in range(5):
		end_turn(game)
		game.snap(f'turn {turn + 2}', animated=True)


def test_earth_germans_turns(game):
	"""Earth as the Germans, five turns: the computer players move their settlers without an error
	(an AI settler with no city near it crashed the game)."""
	game.open()
	game.start(earth=True, tribe='German')
	check_earth_start(game, 'Germans')
	found_city(game, 'Berlin')
	for turn in range(5):
		end_turn(game)
		game.snap(f'turn {turn + 2}', animated=True)


def test_disabled_choices(game):
	"""A choice that cannot be taken now (View Replay, SpaceShips) is still there after the selection has passed over it."""
	game.open()
	game.start()
	game.dismiss_notes()
	for menu, other, disabled in (('Alt+g', 'q', 'v'), ('Alt+w', 'd', 's')):
		game.key(menu)
		game.settle(limit=6)
		game.key(other)
		game.settle(limit=6)
		before = game.screen()
		game.key(disabled)
		game.settle(limit=6)
		game.snap(f'disabled choice {disabled} selected')
		game.key(other)
		game.settle(limit=6)
		changed = differing(game.screen(), before)
		if changed > 40:                 # (a few: a unit on the map that blinks beside the menu)
			raise Failure(f'{changed} pixels of the menu changed when the selection passed over a disabled choice')
		game.key('Escape')
		game.settle(limit=6)


def test_goto(game):
	"""The g key asks where the unit is to go: the way to the square under the pointer is shown with its turns, a square
	without a way is refused, Escape gives up, and a click sends the unit off."""
	game.open()
	game.start(earth=True, tribe='American')
	game.dismiss_notes()
	game.command('explore')
	game.key('Alt+d')                        # (twice: the whole map is drawn, then as explored)
	game.settle(limit=15)
	game.key('Alt+d')
	game.settle(limit=15)

	def square(dx, dy):
		"""The middle of the square this far from the unit's, which is in the middle of the map."""
		return (80 + 16 * (7 + dx) + 8, 8 + 16 * (6 + dy) + 8)

	def turns(want, what):
		game.wait(what, lambda s: want(s.get('goTo')), 10)

	unit = [u for u in game.state()['units'] if u['active']][0]
	game.key('g')
	turns(lambda t: t >= 0, 'the choice of a destination')
	game.move(*square(-4, -2))
	turns(lambda t: t > 2, 'the way to a square on land')
	game.snap('goto way')
	game.click(*square(5, 0))                # the sea: no way there, and the player may choose again
	turns(lambda t: t == 0, 'the refusal of a square in the sea')
	game.snap('goto no way')
	game.key('Escape')
	turns(lambda t: t == -1, 'the end of the choice')
	if [u for u in game.state()['units'] if u['active']][0] != unit:
		raise Failure('the unit moved though Escape was pressed')
	game.key('g')
	turns(lambda t: t >= 0, 'the choice of a destination')
	game.click(*square(-4, -2))
	game.wait('the unit to set off', lambda s: s['units'][0]['x'] < unit['x'], 15)
	game.settle(limit=10)
	game.snap('goto under way')


def test_goto_unexplored(game):
	"""A square that is not explored stays black after the mark of a GoTo to it has gone."""
	game.open()
	game.start(earth=True, tribe='American')
	game.dismiss_notes()
	game.key('g')
	game.wait('the choice of a destination', lambda s: s.get('goTo') >= 0, 10)
	scale = None
	for dx, dy in ((-2, 0), (0, 2), (2, -2), (-4, -2)):     # (the land around the unit is explored one square far)
		x, y = 80 + 16 * (7 + dx), 8 + 16 * (6 + dy)
		for where, marked in (((x + 8, y + 8), True), ((40, 150), False)):
			game.move(*where)
			game.settle(limit=10)
			view = player_view(game)
			if view is None:
				return
			scale = view.height / 200
			left = (view.width - (320 * scale)) / 2
			square = view.crop((round(left + x * scale), round(y * scale), round(left + (x + 16) * scale), round((y + 16) * scale)))
			if (square.getbbox() is not None) != marked:
				raise Failure('the mark on an unexplored square is not shown' if marked else 'an unexplored square shows after the mark has gone')
	game.key('Escape')


def test_unit_badges(game):
	"""What units are doing shows on the map: at work (R, I, M, F, P), fortifying (F), fortified and on sentry."""
	game.open()
	game.start(earth=True, tribe='American')
	game.dismiss_notes()
	game.key('Alt+d')
	game.settle(limit=15)
	road, irrigation, mine = 'SettlerBuildRoadOrRail', 'SettlerBuildIrrigation', 'SettlerBuildMineOrForest'
	shown = (('Settler', road), ('Settler', irrigation), ('Settler', mine), ('Settler', f'{mine},{irrigation}'), ('Settler', f'{mine},{road}'),
		('Militia', 'Fortifying'), ('Phalanx', 'Fortified'), ('Legion', 'Sentry'))
	places = [(-6 + 2 * (i % 4), -2 - 2 * (i // 4)) for i in range(len(shown))]
	units = [int(game.command(f'addunit {kind} {dx} {dy}')) for (kind, _), (dx, dy) in zip(shown, places)]
	if min(units) < 0:
		raise Failure(f'units that could not be made: {units}')
	before = game.screen()
	for unit, (_, status) in zip(units, shown):
		game.command(f'unitstatus {unit} {status}')
	game.settle(limit=10)
	game.snap('unit badges')
	if differing(game.screen(), before) < 100:
		raise Failure('nothing on the map says what the units are doing')


def test_whole_map(game):
	"""Earth in debug mode (every square shown), seen from several places: every kind of square is drawn without an
	error (a river square with no water or river next to it drew a missing picture: 'The bitmap 0 is not allocated')."""
	game.open()
	game.start(earth=True, tribe='English')
	game.dismiss_notes()
	game.key('Alt+d')
	game.settle(limit=15)
	game.snap('debug map')
	# the small map (top left, 80 x 50 at 0, 8): its corners and middle
	for x, y in ((10, 14), (40, 14), (70, 14), (10, 33), (40, 33), (70, 33), (10, 52), (40, 52), (70, 52)):
		game.click(x, y)
		game.settle(limit=15)
		game.snap(f'map at {x} {y}')


def test_save_load(game):
	"""A saved game is kept (in the browser: in its storage): after restarting the game it loads with its city."""
	game.open()
	game.start()
	found_city(game, 'Savetown')
	end_turn(game)
	save_and_load(game, 'Tester', 'Savetown')


def test_last_turn(game):
	"""Without Save Game: after restarting the game the last turn is in the load menu, and it loads."""
	game.open()
	game.start()
	found_city(game, 'Savetown')
	end_turn(game)
	end_turn(game)
	game.dismiss_notes()
	year = game.state().get('year')
	game.restart()
	game.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), LOAD_LIMIT)
	game.settle()
	game.choose('Load a Saved Game')
	game.wait_menu('Select Load File')
	game.settle()
	game.snap('load menu')
	game.choose('Last turn')
	game.wait('the loaded game', lambda s: any(c['name'] == 'Savetown' for c in s.get('cities', [])) and not s.get('menu'), 60)
	game.settle()
	game.snap('loaded', animated=True)
	if game.state().get('year') != year:
		raise Failure(f'loaded year {game.state().get("year")}, last turn {year}')


def save_in_slot(game, slot):
	"""Saves the game with Game, Save Game in a slot (from 0)."""
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('Save Game')
	game.choose_index('Select Save File', slot)
	game.menu_gone('Select Save File')
	game.settle(limit=5)
	game.key('Enter')                    # "Game has been saved. Press key to continue."
	game.settle()


def load_game(game, leader, city, label):
	"""Loads a leader's game with Game, Load Game while another one is played."""
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('Load Game')
	game.wait_menu('Select Load File')
	game.settle()
	game.snap(f'{label} menu')
	game.choose(leader)
	game.wait(f'the game of {leader}', lambda s: s.get('leader') == leader and any(c['name'] == city for c in s.get('cities', [])) and not s.get('menu'), 60)
	game.settle()
	game.snap(label, animated=True)
	game.check()


def test_load_while_playing(game):
	"""Game, Load Game: a cancelled choice and an empty file leave the game as it is; an earlier turn comes back; and
	between a game with 7 civilizations and one with 14, whose players have other colours."""
	game.open()
	game.start()
	found_city(game, 'Savetown')
	game.dismiss_notes()
	save_in_slot(game, 0)
	saved = game.state()
	end_turn(game)
	end_turn(game)
	game.dismiss_notes()
	later = game.state().get('year')
	if later == saved.get('year'):
		raise Failure('the turns did not end')
	for answer in ('Escape', 'EMPTY'):
		game.key('Alt+g')
		game.choose('Load Game')
		game.wait_menu('Select Load File')
		game.key('Escape') if answer == 'Escape' else game.choose(answer)
		game.menu_gone('Select Load File')
		game.settle()
		game.snap(f'not loaded {answer}', animated=True)
		if game.state().get('year') != later:
			raise Failure(f'the year changed though no game was loaded ({answer})')
	load_game(game, 'Tester', 'Savetown', 'loaded')
	state = game.state()
	if state.get('year') != saved.get('year') or len(state.get('units', [])) != len(saved.get('units', [])):
		raise Failure(f'loaded year {state.get("year")}, saved year {saved.get("year")}')
	end_turn(game)                       # the loaded game goes on
	game.dismiss_notes()
	if game.state().get('year') == saved.get('year'):
		raise Failure('the loaded game does not go on')
	game.restart()
	game.start(civilizations='14 Civilizations', tribe='Zulu', name='Shaka')
	found_city(game, 'Zulutown')
	game.dismiss_notes()
	save_in_slot(game, 1)
	load_game(game, 'Tester', 'Savetown', 'seven after fourteen')
	end_turn(game)
	load_game(game, 'Shaka', 'Zulutown', 'fourteen after seven')
	if game.state().get('nation') != 'Zulus':
		raise Failure(f'the nation of the loaded game is {game.state().get("nation")}')
	end_turn(game)
	game.snap('fourteen goes on', animated=True)


def save_and_load(game, leader, city):
	"""Saves the game, restarts and loads it again."""
	saved = game.state()
	game.snap('before save', animated=True)
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('Save Game')
	game.choose_index('Select Save File', 0)
	game.menu_gone('Select Save File')
	game.settle(limit=5)
	game.snap('saved')                 # "Game has been saved. Press key to continue."
	game.key('Enter')
	game.settle()
	game.restart()
	game.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), LOAD_LIMIT)
	game.settle()
	game.snap('title after restart')
	game.choose('Load a Saved Game')
	game.wait_menu('Select Load File')
	game.settle()
	game.snap('load menu')
	if leader not in game.menu():
		raise Failure('the saved game is not in the load menu after restarting')
	game.choose(leader)
	game.wait('the loaded game', lambda s: any(c['name'] == city for c in s.get('cities', [])) and not s.get('menu'), 60)
	game.settle()
	game.snap('loaded', animated=True)
	state = game.state()
	if state.get('year') != saved.get('year') or state.get('leader') != leader:
		raise Failure(f'loaded year {state.get("year")} leader {state.get("leader")!r}, saved year {saved.get("year")}')


def test_preferences(game):
	"""Fog of War in Game, Preferences: off at first, darkens the land out of sight when chosen, and is kept after a restart."""
	game.open()
	game.start()
	if game.state().get('fogOfWar'):
		raise Failure('the fog of war is on in a new installation')
	for key in ('ArrowRight', 'ArrowRight', 'ArrowLeft', 'ArrowLeft'):
		game.wait('orders', lambda s: s.get('orders'), 60)
		game.key(key)
		game.settle(limit=6)
		game.dismiss_notes()
	game.wait('orders', lambda s: s.get('orders'), 60)
	game.snap('without fog', animated=True)
	for wanted in (True, False, True):
		game.key('Alt+g')
		game.choose('Preferences')
		game.choose('Fog of War')
		game.wait(f'the fog of war {"on" if wanted else "off"}', lambda s: s.get('fogOfWar') == wanted, 20)
		game.settle(limit=5)
		game.snap(f'preferences, fog {"on" if wanted else "off"}')
		game.key('Escape')
		game.menu_gone('Fog of War')
		game.settle(limit=6)
		game.snap(f'fog {"on" if wanted else "off"}', animated=True)
	game.restart()
	game.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), LOAD_LIMIT)
	if not game.state().get('fogOfWar'):
		raise Failure('the fog of war is off again after restarting the game')


def test_classic_graphics(game):
	"""Classic Graphics in Game, Preferences: with the original game's pictures in place they are shown, and the setting
	changes to the new pictures and back in the middle of a game, and is kept after a restart."""
	game.open()
	if game.state().get('classicGraphics'):
		raise Failure('classic graphics without the original files')
	game.give_originals(original_stand_ins())
	game.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), LOAD_LIMIT)
	game.start()
	if not game.state().get('classicGraphics'):
		raise Failure('the original files are there, but not used')
	screens = [game.screen()]
	for wanted in (False, True, False):
		game.key('Alt+g')
		game.choose('Preferences')
		game.choose('Classic Graphics')
		game.wait(f'classic graphics {"on" if wanted else "off"}', lambda s: s.get('classicGraphics') == wanted and not s.get('menu'), 60)
		game.settle(limit=8)
		game.snap(f'classic graphics {"on" if wanted else "off"}', animated=True)
		screens.append(game.screen())
	different = lambda a, b: sum(x != y for x, y in zip(a[::3], b[::3])) / (len(a) / 3)
	if different(screens[0], screens[1]) < 0.02 or different(screens[1], screens[2]) < 0.02:
		raise Failure('the map looks the same with the other pictures')
	game.restart()
	game.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), LOAD_LIMIT)
	if game.state().get('classicGraphics'):
		raise Failure('the setting is lost after restarting the game')


def test_fourteen(game):
	"""A game with all 14 civilizations: a nation of the second half of the list, whole turns, the reports that list
	every civilization, the world map without a black square (a colour that is missing), and a saved game of its own form."""
	game.open()
	game.start(civilizations='14 Civilizations', tribe='Zulu', name='Shaka')
	if game.state().get('nation') != 'Zulus':
		raise Failure(f'the Zulus were picked, but the human plays the {game.state().get("nation")}')
	found_city(game, 'Zulutown')
	for _ in range(3):
		end_turn(game)
	owners = {c['player'] for c in game.state().get('cities', [])}
	if len(owners) < 8 or max(owners) < 9:
		raise Failure(f'only the players {sorted(owners)} have cities')
	game.key('F3')
	game.settle()
	for page in range(1, 4):             # 5 civilizations on a page
		game.snap(f'intelligence {page}')
		game.key('Space')
		game.settle()
	game.key('Alt+d')
	game.settle(limit=15)
	game.snap('debug map', animated=True)
	game.key('F8')
	game.settle()
	game.snap('power graph')
	game.key('Escape')
	game.wait_menu('See Replay')          # (the graph is followed by the offer of a replay)
	game.key('Escape')
	game.menu_gone('See Replay')
	game.settle()
	game.key('F10')
	game.settle()
	game.snap('world map')
	rgb = game.screen()
	black = sum(not any(rgb[((y * 4 + 1) * 320 + x * 4 + 1) * 3:][:3]) for x in range(80) for y in range(50))
	if black:
		raise Failure(f'the world map has {black} black squares')
	game.key('Escape')
	game.settle()
	game.key('Alt+d')
	game.settle(limit=15)
	save_and_load(game, 'Shaka', 'Zulutown')
	if {c['player'] for c in game.state().get('cities', [])} != owners:
		raise Failure('the loaded game has other owners of its cities')
	end_turn(game)


def test_retire(game):
	"""Retiring shows the score and the Hall of Fame (with no FAME.DTA yet) without an error."""
	game.open()
	game.start()
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('Retire')
	game.settle()
	game.snap('retire asked')
	game.choose('Yes')
	for _ in range(12):
		game.settle(limit=4)
		state = game.state()
		if not state.get('running', True) or 'Start a New Game' in state.get('menu', ''):
			break
		game.snap('after retire')
		game.key('Enter')
	game.check()


def tour(game, expected, limit_each=20, check=None):
	"""Takes a picture of every page a test hook shows (its name is in the state's 'page'), then goes on with Enter.
	A page that asks more than once (a leader's reply after the player's answer) gets a picture each time. CHECK, if
	given, is called with the game and the name of each page."""
	shown, pages, last_page, last_changes, repeat, pressed_at = 0, 0, None, None, 0, 0
	end = time.time() + 120
	while time.time() < end:
		game.check()
		state = game.state()
		page = state.get('page', '')
		waiting = state.get('idleMs', 999) < 250 and not state.get('keys')
		if page and waiting and (page != last_page or state.get('changes') != last_changes or time.time() - pressed_at > 3):
			game.settle(limit=4)
			state = game.state()
			if page != last_page:
				pages += 1
				repeat = 0
			else:
				repeat += 1
			name = page.replace('*', '').replace(',', ' ')
			if repeat < 3:
				game.snap(name if repeat == 0 else f'{name} ({repeat + 1})')
				shown += 1
				if check and repeat == 0:
					check(game, name)
			last_page, last_changes = page, state.get('changes')
			game.key('Enter')
			pressed_at = time.time()
			end = time.time() + limit_each
		elif not page and pages:
			break
		else:
			time.sleep(0.05)
	if pages < expected:
		raise Failure(f'the tour showed {pages} pages, expected {expected}')


def check_page_colour(game, name):
	"""An encyclopedia page is white: its corner, inside the frame, where nothing is written."""
	rgb = game.screen()
	corner = rgb[((186 * 320) + 306) * 3:][:3]
	if min(corner) < 200:
		raise Failure(f'the page {name} is not white: its colour is {tuple(corner)}')
	if name.startswith('TechnologyAdvance'):
		# the picture touches neither the frame above it nor the text below it
		for where, y in (('above', 10), ('below', 74)):
			if min(rgb[((y * 320) + 20) * 3:((y * 320) + 110) * 3]) < 200:
				raise Failure(f'the page {name} has no room {where} its picture')


def test_tour_encyclopedia(game):
	"""Every page of the encyclopedia (technologies, improvements and wonders, units, terrain, concepts)."""
	game.env['OPENCIV1_TEST_TOUR'] = '1'
	game.open()
	game.start()
	game.dismiss_notes()
	game.key('Alt+e')
	game.choose('Complete')
	tour(game, 67 + 45 + 28 + 12 + 21, check=check_page_colour)


# what leaders say in a meeting (KING.TXT topics shown in the meeting's dialog)
LEADER_TOPICS = ['*EXCHANGE', '*CANCEL', '*TRIBUTE', '*TAKECIV', '*PROVOKE', '*REJECT', '*RID', '*PEACE', '*TREATY',
	'*GIVECIV', '*GIVECASH', '*GROVEL', '*MOBILIZE', '*ATTITUDE', '*THREAT', '*GIVEMORE', '*NOCONTACT', '*MERCENARY',
	'*UNFORTUNATE', '*ATWAR', '*HELPME', '*CRUSADE', '*GAPE']


def walk_turn(game, label, limit=30):
	"""Ends the turn, taking a picture of every screen that waits for the player on the way, until the map waits for
	orders in the next year (see walk_screens). Returns the texts of the screens shown."""
	seen = walk_screens(game, label, limit=limit)
	game.dismiss_notes()
	game.settle()
	return seen


def test_events(game):
	"""The screens that come with events in a turn: a technology found (its page, then the next research), a
	revolution and the choice of government, a barbarian attack on the player's unit, and the disband question."""
	game.open()
	game.start()
	# a technology is found while a city's science is counted: a city first
	found_city(game, 'Eventtown')
	game.dismiss_notes()
	if game.command('research 0') != 'ok':
		raise Failure('the research command did not take')
	if not walk_turn(game, 'discovery'):
		raise Failure('no screen came with the new technology')
	game.dismiss_notes()
	game.key('Alt+g')
	game.choose('Revolution')
	game.settle(limit=6)
	game.snap('revolution')
	game.choose_index('Overthrow', 1)           # the second choice: Start the revolution!
	game.settle(limit=6)
	game.snap('revolution started', animated=True)
	# anarchy, then the new government is chosen at the start of a later turn
	for turn in range(6):
		if any('monarchy' in text.lower() or 'despotism' in text.lower() for text in walk_turn(game, f'revolution turn {turn + 1}')):
			break
	# the player's legion (the unit to move after the turn ends) attacks a barbarian east of it: the battle and its outcome
	game.dismiss_notes()
	if game.command('addunit Legion 0 0') == '-1':
		raise Failure('the legion was not placed')
	walk_turn(game, 'legion ready')
	if game.command('addunit Legion 1 0 0') == '-1':
		raise Failure('the barbarian was not placed')
	if not any(unit.get('player') == 0 for unit in game.state().get('near', [])):
		raise Failure('the barbarian is not near the legion')
	game.settle(limit=6)
	game.snap('barbarian next to the militia', animated=True)
	state = game.state()
	units = len(state.get('units', []))
	# the active unit attacks the barbarian next to it, in whichever direction that is
	barbarian = next(u for u in state.get('near', []) if u.get('player') == 0)
	attacker = min((u for u in state.get('units', []) if u.get('type') == state.get('active')),
		key=lambda u: max(abs(u['x'] - barbarian['x']), abs(u['y'] - barbarian['y'])), default=None)
	if attacker is None or max(abs(attacker['x'] - barbarian['x']), abs(attacker['y'] - barbarian['y'])) != 1:
		raise Failure(f"the barbarian is not next to the active unit: {barbarian}, {state.get('active')}, {state.get('units')}")
	# the fight, frame by frame
	game.animation(STEP_KEYS[(barbarian['x'] - attacker['x'], barbarian['y'] - attacker['y'])], 'battle')
	game.snap('battle over', animated=True)
	game.check()
	if len(game.state().get('units', [])) == units and any(unit.get('player') == 0 for unit in game.state().get('near', [])):
		raise Failure('the legion and the barbarian are both still there: there was no battle')
	game.dismiss_notes()
	game.key('Alt+o')
	game.wait('the orders menu', lambda s: s.get('menu'), 10)
	game.settle(limit=4)
	if 'disband' in game.menu().lower():
		# the city, left without a defender, falls to the barbarians: their march, frame by frame
		game.animation(lambda g: g.choose('Disband'), 'disband')
		state = wait_for_input(game)
		if state.get('menu') or state.get('waitingForKey'):
			game.snap('city captured', animated=True)
			game.key('Enter')
			game.settle(limit=4)
	else:
		game.key('Escape')
	game.snap('after events', animated=True)


def emissary(game, label, text, answer, turns=1, kind=None):
	"""Ends turns until an emissary comes who says text, and gives him that answer (from 0; None: it is no question).
	Returns the coins and treaties before and after the answer."""
	for _ in range(turns):
		if kind:
			game.command(f'visit {kind}')
		walk_screens(game, f'{label} before', done=lambda s: 'emissary' in s.get('menu', '').lower())
		if 'emissary' not in game.menu().lower():
			continue
		game.snap(f'{label} emissary', animated=True)
		game.choose_index('emissary', 0)
		game.settle(limit=8)
		for _ in range(3):                    # his greeting, then what he came for
			if text in ' '.join(game.menu().split()):
				break
			game.snap(f'{label} greeting', animated=True)
			game.key('Enter')
			game.settle(limit=8)
		game.wait(f'the emissary to say {text!r}', lambda s: text in ' '.join(s.get('menu', '').split()), 10)
		game.snap(label, animated=True)
		before = game.command('visit state').split()
		if answer is None:
			game.key('Enter')
		else:
			game.choose_index(text.split()[0], answer)
		game.settle(limit=8)
		after = game.command('visit state').split()
		walk_screens(game, f'{label} after')  # the map is back, and the turns go on
		game.dismiss_notes()
		return before, after
	raise Failure(f'no emissary came: {label}')


def test_emissaries(game):
	"""The emissaries that come between the turns: a threatened leader pays for help, one asks to join a war, and one
	boasts of a discovery."""
	game.open()
	game.start()
	found_city(game, 'Courttown')
	game.dismiss_notes()
	if game.command('visit help') != 'ok':
		raise Failure('the visit could not be prepared')
	before, after = emissary(game, 'help', 'Stand with us', 1)
	paid = min(max(int(before[1]) // 100, 1), 10) * 50
	# (the turn goes on after the answer: a few coins of tax or upkeep may come on top)
	if abs(int(after[0]) - int(before[0]) - paid) > 20 or abs(int(after[1]) - int(before[1]) + paid) > 20:
		raise Failure(f'the leader did not pay {paid} coins for the help: {before} {after}')
	if after[2:] != ['True', 'False']:
		raise Failure(f'no treaty with the leader who was helped, or still one with the enemy: {after}')
	game.command('visit war')
	before, after = emissary(game, 'war', 'Fight with us', 0)
	if after[2:] != before[2:]:
		raise Failure(f'a treaty changed though the war was declined: {before} {after}')
	emissary(game, 'boast', 'Leave your spies at home', None, turns=8, kind='boast')


STEP_KEYS = {(0, -1): 'ArrowUp', (0, 1): 'ArrowDown', (-1, 0): 'ArrowLeft', (1, 0): 'ArrowRight',
	(-1, -1): 'Home', (1, -1): 'PageUp', (-1, 1): 'End', (1, 1): 'PageDown'}


def test_animations(game):
	"""A unit's move, frame by frame: the settlers step onto the first square around them that they can enter."""
	game.open()
	game.start()
	game.dismiss_notes()
	for key in ('ArrowRight', 'ArrowDown', 'ArrowLeft', 'ArrowUp', 'PageDown', 'End', 'Home', 'PageUp'):
		before = [(u['x'], u['y']) for u in game.state().get('units', [])]
		game.animation(key, f'settlers {key}')
		if [(u['x'], u['y']) for u in game.state().get('units', [])] != before:
			return
		game.dismiss_notes()
	raise Failure('the settlers could move nowhere')


def walk_screens(game, label, done=None, limit=30):
	"""Ends the turn and takes a picture of every screen on the way, until the map waits for orders in another year
	(or done(state)). A screen is answered with Enter, or if that changes nothing, Space, then 4 and 1 (a section of
	the palace and its kind, which a gift from the citizens asks for), then Escape: for screens that are no menu (a
	city's view of a new wonder, the palace) and events that may end the game. Returns the texts of the screens that came (a menu's, a dialog's, or 'a screen')."""
	year = game.state().get('year')
	seen = []
	for _ in range(limit):
		game.settle(limit=8)
		state = wait_for_input(game)     # (not the map caught between a report and the screen after it)
		if (done and done(state)) or (state.get('orders') and state.get('year') != year) or not state.get('running', True):
			break
		if state.get('orders'):
			game.key('Space')            # the turn goes on: the next unit, or the end of the turn
			continue
		seen.append(state.get('menu') or state.get('dialog') or 'a screen')
		game.snap(f'{label} {len(seen)}', animated=True)
		before = game.screen()
		for key in ('Enter', 'Space', '4', '1', 'Escape'):
			game.key(key)
			game.settle(limit=6)
			# (a second key pressed before the game has taken the first would close the next screen unseen: the next key
			# only once the game has read this one and has looked for another in vain for 3 s, however busy the machine)
			start = idle = time.time()
			while True:
				state = game.state()
				answered = game.screen() != before or state.get('orders') or not state.get('running', True)
				now = time.time()
				if state.get('keys', 0) or state.get('idleMs', 0) >= 500:
					idle = now
				if answered or now - idle >= 3 or now - start >= 60:
					break
				time.sleep(0.2)
			if answered:
				break
		if game.state().get('running', True):
			game.check()
	return seen


def test_city_events(game):
	"""The screens of a city's events: a wonder built (and the palace the citizens give), a caravan asked to help
	build a wonder, civil disorder, famine and the population reports, and barbarians taking a city."""
	game.open()
	game.start()
	found_city(game, 'Wondertown')
	game.dismiss_notes()
	if game.command('produce -25') != 'ok':          # the Pyramids, with all their shields
		raise Failure('the produce command did not take')
	walk_screens(game, 'wonder built')
	city = next(c for c in game.state().get('cities', []) if c.get('name') == 'Wondertown')
	if city.get('shields', 0) >= 999:                # the game keeps the wonder as production; its shields are spent
		raise Failure(f'the wonder was not built: {city}')
	# a caravan next to the city, which builds another wonder (the Colossus): it enters the city and is asked to help
	game.command('produce -26')
	if game.command('addunit Caravan 1 0') == '-1':
		raise Failure('the caravan was not placed')
	walk_screens(game, 'caravan ready')
	state = game.state()
	city = next(c for c in state.get('cities', []) if c.get('name') == 'Wondertown')
	caravan = next((u for u in state.get('units', []) if u.get('type') == 'Caravan'), None)
	if caravan is None:
		raise Failure('the caravan is gone')
	step = (max(-1, min(1, city['x'] - caravan['x'])), max(-1, min(1, city['y'] - caravan['y'])))
	if step == (0, 0) or max(abs(city['x'] - caravan['x']), abs(city['y'] - caravan['y'])) > 1:
		raise Failure(f'the caravan is not next to the city: {caravan}, {city}')
	game.key(STEP_KEYS[step])
	game.settle(limit=8)
	game.snap('caravan in the city')
	if 'wonder' not in game.menu().lower():
		raise Failure('the caravan was not asked to help build the wonder')
	game.key('Enter')
	game.dismiss_notes()
	# a city far too big for its happiness: civil disorder
	game.command('citysize 12')
	walk_screens(game, 'disorder')
	game.command('citysize 1')           # the disorder and famine are over: the settlers' city must feed and support them
	barbarians_take(game, 'Outpost')


def barbarians_take(game, name, dx=4):
	"""Founds a second city NAME (barbarians never attack a player's only city) DX squares east of the human's first
	unit, with nothing to defend it, and barbarian armour next to it, which takes it."""
	if game.command(f'addunit Settler {dx} 0') == '-1':
		raise Failure('the settlers were not placed')
	walk_screens(game, f'{name}: settlers ready')
	for _ in range(6):
		if game.state().get('active') == 'Settler':
			break
		game.key('s')                    # the other units wait on sentry
		game.settle(limit=6)
	if game.state().get('active') != 'Settler':
		raise Failure(f"the settlers never came up for orders: {game.state().get('active')}, {game.state().get('units')}")
	found_city(game, name)
	for _ in range(2):
		if game.command(f'addunit Armor {dx + 1} 0 0') == '-1':
			raise Failure('the barbarian was not placed')
	years = 0
	for _ in range(6):
		walk_screens(game, f'{name}: barbarian turn {years + 1}', lambda s: 'Start a New Game' in s.get('menu', ''))
		years += 1
		if 'Start a New Game' in game.menu() or not any(c.get('name') == name and c.get('player') == 1 for c in game.state().get('cities', [])):
			break
	game.settle(limit=8)
	game.snap(f'{name}: after the barbarians', animated=True)
	if any(c.get('name') == name and c.get('player') == 1 for c in game.state().get('cities', [])):
		raise Failure(f'the barbarians did not take {name}')


def test_later_city_screens(game):
	"""Screens of a city in a later age, each chosen by what the player knows: a celebration before Industrialization
	and after it, civil disorder after University, a discovery after Electricity, the view of the city after Combustion,
	and the palace's gardens and paths at each level."""
	game.open()
	game.start()
	found_city(game, 'Laterton')
	game.dismiss_notes()
	# 2 happy citizens of 4 and none unhappy: 'We love the leader' day
	for line in ('citysize 4', 'cityworkers 2', 'rates 0 0'):
		game.command(line)
	walk_screens(game, 'celebration')
	if game.command('know University,Industrialization,Electricity,Combustion,Invention') != 'ok':
		raise Failure('the know command did not take')
	game.command('research 51')          # Theory of Gravity, discovered when the turn ends
	# too many citizens, all working: civil disorder
	for line in ('citysize 12', 'cityworkers', 'rates 4 6'):
		game.command(line)
	walk_screens(game, 'later disorder')
	# a calm turn: the celebration, which disorder does not end, is called off
	for line in ('citysize 4', 'cityworkers', 'rates 4 6'):
		game.command(line)
	walk_screens(game, 'calm')
	for line in ('citysize 4', 'cityworkers 2', 'rates 0 0'):
		game.command(line)
	walk_screens(game, 'later celebration')
	game.dismiss_notes()
	game.click(200, 112)                 # the city, in the middle of the map
	game.settle(limit=6)
	game.snap('later city screen')
	look(game, 'later city screen again')
	for level in (1, 2, 3):
		game.dismiss_notes()
		game.command(f'palace 9:{level},10:{level},11:{level}')
		game.click(40, 62)               # the bar under the small map: the palace
		look(game, f'palace gardens {level}', 'Enter')


def test_later_war_screens(game):
	"""Screens of a later age's wars and races: the human's armour taking a city after Gunpowder and after the
	Automobile (the invaders' picture follows what the captor knows), a spaceship part built, a nuclear attack, and
	another civilization's spaceship reaching Alpha Centauri first."""
	game.open()
	game.start()
	found_city(game, 'Homeland')
	game.dismiss_notes()
	others = []
	for _ in range(8):                   # (not every civilization founds its first city in the first turn)
		others = sorted({c['player'] for c in game.state().get('cities', [])} - {0, 1})
		if len(others) >= 3:
			break
		end_turn(game)
	if len(others) < 3:
		raise Failure(f'fewer than three other civilizations have a city: {others}')
	game.command('know Gunpowder')
	capture_city(game, others[0], 'gunpowder: ')
	game.command('know Automobile')
	capture_city(game, others[1], 'automobile: ')
	game.dismiss_notes()
	if game.command('produce -23') != 'ok':      # an SS Structural, with all its shields
		raise Failure('the produce command did not take')
	walk_screens(game, 'spaceship part')
	# a nuclear missile next to a third civilization's city, into it
	game.dismiss_notes()
	others = [others[2]]
	game.command('citysize 12')          # (the shields to support the missile beside the wars' armour)
	if game.command(f'addnear Nuclear {others[0]}') == '-1':
		raise Failure('the nuclear missile was not placed')
	walk_screens(game, 'missile ready')
	for _ in range(20):                  # (the armour of the wars waits too)
		if game.state().get('active') == 'Nuclear':
			break
		game.key('s')
		game.settle(limit=6)
	state = game.state()
	if state.get('active') != 'Nuclear':
		raise Failure(f"the missile never came up for orders: {state.get('active')}")
	city = next(c for c in state.get('cities', []) if c['player'] == others[0])
	missile = min((u for u in state.get('units', []) if u.get('type') == 'Nuclear'),
		key=lambda u: abs(u['x'] - city['x']) + abs(u['y'] - city['y']))
	game.key(STEP_KEYS[(max(-1, min(1, city['x'] - missile['x'])), max(-1, min(1, city['y'] - missile['y'])))])
	answer_screens(game, 'nuclear attack')
	game.snap('after the attack', animated=True)
	# another civilization's spaceship arrives: the game is lost
	if game.command('endgame rivalspace') != 'ok':
		raise Failure('no rival to win the space race')
	game.key('Space')
	# the spaceship's journey, a long animation that takes no keys, pictured on the way at set times (as the space
	# victory's), then the end of the game, to the question whether to play on after the Hall of Fame (as in the original)
	picture_long_animation(game, 'rival in space animation')
	shown = walk_screens(game, 'rival in space', lambda s: 'play on' in s.get('menu', '').lower(), limit=40)
	if 'play on' not in game.state().get('menu', '').lower():
		raise Failure(f'the end of the game never asked whether to play on, after {len(shown)} screens')
	game.snap('play on asked', animated=True)


def test_creation_story(game):
	"""The story of creation before a new game, page by page, left to play by itself (with the original pictures
	only: without them the game goes straight to the difficulty menu)."""
	game.open()
	game.choose('Start a New Game')
	began, pages, last = time.time(), 0, None
	while 'difficulty level' not in game.menu().lower() and time.time() - began < 200:
		game.check()
		time.sleep(4)
		pages += 1
		game.snap(f'creation story {pages}', animated=True)
		screen = game.screen()
		if screen == last:
			game.key('Enter')            # the last page waits for the player
		last = screen
	if 'difficulty level' not in game.menu().lower():
		raise Failure('the story never ended at the difficulty menu')


ANIMATION_LIMIT = 400     # seconds a march may take (31 s in a quick build, over two minutes in a very busy browser)


def wait_for_input(game, limit=30, still=2.0):
	"""Waits until the game asks the player for something (a menu, a key after a picture, orders on the map) or its
	screen has stopped changing: an animation that a key would cut short (as the invaders') plays to its end first, so
	a slower build answers the same screens."""
	start = time.time()
	last, since = None, time.time()
	while True:
		game.check()
		state = game.state()
		now = time.time()
		# (a fade, slow in a loaded browser, is no stop, nor an animation still for a while: the invaders gone off the screen)
		busy = state.get('fading') or state.get('animationMs', 999999) < 2000     # (a frame every 0.14 s, slower in a busy browser)
		if state.get('changes') != last or busy:
			last, since = state.get('changes'), now
		polling = state.get('idleMs', 0) < 500
		# (a menu is known before it is drawn: its picture stands still for a moment first, or is one that always moves)
		drawn = polling and (now - since >= 0.6 or now - start >= 6)
		if not state.get('running', True) or (not busy and (state.get('orders') or (drawn and (state.get('menu') or state.get('waitingForKey'))))):
			return state
		# (the limit does not cut an animation short, as the invaders' march of about 31 s: an Enter that came just as it
		# ended on its own would wait in the keyboard and close the captured city's screen at once, in a fast build only)
		# (a screen still for a while is a wait only if the game looks for keys: not a slow build working out what follows)
		if (now - since >= still and polling) or (now - start >= limit and not busy) or now - start >= ANIMATION_LIMIT:
			return state
		time.sleep(0.1)


def picture_long_animation(game, label, pictures=3, limit=300):
	"""A long animation that takes no keys (the spaceship's journey, the ruins of a lost civilization): pictures of it
	5, 25 and 45 s in, then a wait until it asks for something. (Only pictures that both builds reach: the browser,
	slower, plays it for longer, and a picture at 65 s would be one more than the desktop's.)"""
	start = time.time()
	for step in range(pictures):
		time.sleep(5 if step == 0 else 20)
		state = game.state()
		if state.get('menu') or state.get('waitingForKey') or not state.get('running', True):
			return
		game.snap(f'{label} {step + 1}', animated=True)
	while time.time() - start < limit:
		game.check()
		state = game.state()
		if state.get('menu') or state.get('waitingForKey') or not state.get('running', True):
			return
		time.sleep(0.5)


def answer_screens(game, label, limit=12):
	"""Takes a picture of each screen until the map waits for orders again, each answered with Enter."""
	shown = 0
	for _ in range(limit):
		game.settle(limit=8)
		state = wait_for_input(game)
		# (the map's orders flag can still be set as a report comes up over the map: the report is answered first)
		if state.get('orders') and not state.get('menu') and not state.get('waitingForKey'):
			break
		shown += 1
		game.snap(f'{label} {shown}', animated=True)
		game.key('Enter')
		game.check()
	return shown


def test_conquest(game):
	"""The screens of a war: armour next to another civilization's only city attacks it, takes it, and the
	civilization is destroyed."""
	game.open()
	game.start()
	found_city(game, 'Homeland')
	game.dismiss_notes()
	counts = {}
	for c in game.state().get('cities', []):
		counts[c['player']] = counts.get(c['player'], 0) + 1
	targets = [p for p, n in sorted(counts.items()) if n == 1 and p not in (0, 1)]
	if not targets:
		raise Failure(f'no civilization with one city: {counts}')
	capture_city(game, targets[0])
	game.settle(limit=8)
	game.snap('after the war', animated=True)
	if any(c['player'] == targets[0] for c in game.state().get('cities', [])):
		raise Failure('the city was not taken')


def capture_city(game, target, label=''):
	"""Armour next to civilization TARGET's first city attacks it, a turn at a time, until the city is taken."""
	city = next(c for c in game.state().get('cities', []) if c['player'] == target)
	taken = lambda: not any(c['player'] == target and (c['x'], c['y']) == (city['x'], city['y']) for c in game.state().get('cities', []))
	for attack in range(6):
		if taken():
			break
		if game.command(f'addnear Armor {target}') == '-1':
			raise Failure('the armour was not placed')
		walk_screens(game, f'{label}turn {attack + 1}')     # the armour gets its orders in the next turn
		distance = lambda u: max(abs(u['x'] - city['x']), abs(u['y'] - city['y']))
		for _ in range(8):
			armour = [u for u in wait_for_input(game).get('units', []) if u.get('type') == 'Armor' and u.get('active') and distance(u) == 1]
			if armour:                   # (not the armour that took the city before)
				break
			game.key('s')                # the other units wait on sentry
			game.settle(limit=6)
		if not armour:
			answer_screens(game, f'{label}before attack {attack + 1}')
			continue
		unit = min(armour, key=lambda u: abs(u['x'] - city['x']) + abs(u['y'] - city['y']))
		step = (max(-1, min(1, city['x'] - unit['x'])), max(-1, min(1, city['y'] - unit['y'])))
		game.key(STEP_KEYS[step])
		answer_screens(game, f'{label}attack {attack + 1}')
	if not taken():
		raise Failure(f"{city['name']} was not taken")


def enter_city_with(game, kind, target, label):
	"""Places a human unit of KIND next to TARGET's first city, waits for it to get orders and moves it in; returns
	the menu text that came (empty if none)."""
	if game.command(f'addnear {kind} {target}') == '-1':
		raise Failure(f'the {kind} was not placed')
	walk_screens(game, f'{label} turn')
	for _ in range(6):
		if game.state().get('active') == kind:
			break
		game.key('s')
		game.settle(limit=6)
	if game.state().get('active') != kind:
		raise Failure(f"the {kind} never came up for orders: {game.state().get('active')}")
	city = next(c for c in game.state().get('cities', []) if c['player'] == target)
	unit = min((u for u in game.state().get('units', []) if u.get('type') == kind),
		key=lambda u: abs(u['x'] - city['x']) + abs(u['y'] - city['y']))
	game.key(STEP_KEYS[(max(-1, min(1, city['x'] - unit['x'])), max(-1, min(1, city['y'] - unit['y'])))])
	game.settle(limit=8)
	game.snap(label, animated=True)
	return game.menu()


def make_save(game, unit, label, before=(), after=()):
	"""Not a test: makes a saved game for the original comparison (see original.py): a human UNIT next to another
	civilization's first city, with the test commands BEFORE run first ({other} is that civilization) and AFTER run just
	before saving. The save is in the human's turn with the unit waiting for orders; the step into the city is printed."""
	game.open()
	game.start()
	found_city(game, 'Envoytown')
	game.dismiss_notes()
	others = sorted({c['player'] for c in game.state().get('cities', [])} - {0, 1})
	if not others:
		raise Failure('no other civilization has a city')
	for line in before:
		game.command(line.format(other=others[0]))
	if game.command(f'addnear {unit} {others[0]}') == '-1':
		raise Failure(f'the {unit} was not placed')
	walk_screens(game, 'save turn')
	for _ in range(6):
		if game.state().get('active') == unit:
			break
		game.key('s')
		game.settle(limit=6)
	if game.state().get('active') != unit:
		raise Failure(f"the {unit} never came up for orders: {game.state().get('active')}")
	for line in after:
		game.command(line.format(other=others[0]))
	game.settle(limit=6)
	city = next(c for c in game.state().get('cities', []) if c['player'] == others[0])
	placed = min((u for u in game.state().get('units', []) if u.get('type') == unit),
		key=lambda u: abs(u['x'] - city['x']) + abs(u['y'] - city['y']))
	step = STEP_KEYS[(max(-1, min(1, city['x'] - placed['x'])), max(-1, min(1, city['y'] - placed['y'])))]
	save_game(game, label)
	home = next(c for c in game.state().get('cities', []) if c['name'] == 'Envoytown')
	print(f"SAVE: {unit} at {placed['x']},{placed['y']}, {city['name']} at {city['x']},{city['y']}: step {step}; "
		f"{home['name']} at {home['x']},{home['y']}", flush=True)


def save_game(game, label):
	"""Saves the game in the first save slot, after a snapshot under LABEL."""
	game.snap(label, animated=True)
	game.key('Alt+g')
	game.choose('Save Game')
	game.choose_index('Select Save File', 0)
	game.menu_gone('Select Save File')
	game.settle(limit=5)
	game.key('Enter')
	game.settle()


def make_diplomat_save(game):
	"""The diplomat scenario's save (saves/CIVIL3): a diplomat next to a city with no palace, and coins to incite it."""
	make_save(game, 'Diplomat', 'diplomat waiting', before=['nopalace {other}'], after=['nopalace {other}'])


def make_conquest_save(game):
	"""The conquest scenario's save (saves/CIVIL4): an armour next to another civilization's city, which no unit
	defends (taken without a battle, so nothing depends on chance)."""
	make_save(game, 'Armor', 'armour waiting', after=['nounits {other}'])


def conqueror_setup(game, label):
	"""The world down to the human and one rival, late enough that a destroyed civilization does not rise again,
	with armour next to the rival's only city, which no unit defends: returns the key of the step into it."""
	game.open()
	game.start()
	found_city(game, 'Envoytown')
	game.dismiss_notes()
	others = sorted({c['player'] for c in game.state().get('cities', [])} - {0, 1})
	if not others:
		raise Failure('no other civilization has a city')
	for line in (f'lastrival {others[0]}', 'turn 400', f'nounits {others[0]}'):
		if game.command(line) != 'ok':
			raise Failure(f'{line} did not take')
	if game.command(f'addnear Armor {others[0]}') == '-1':
		raise Failure('the armour was not placed')
	walk_screens(game, f'{label} turn')
	for _ in range(6):
		if game.state().get('active') == 'Armor':
			break
		game.key('s')
		game.settle(limit=6)
	if game.state().get('active') != 'Armor':
		raise Failure(f"the armour never came up for orders: {game.state().get('active')}")
	game.command(f'nounits {others[0]}')
	game.settle(limit=6)
	city = next(c for c in game.state().get('cities', []) if c['player'] == others[0])
	armour = min((u for u in game.state().get('units', []) if u.get('type') == 'Armor'),
		key=lambda u: abs(u['x'] - city['x']) + abs(u['y'] - city['y']))
	return STEP_KEYS[(max(-1, min(1, city['x'] - armour['x'])), max(-1, min(1, city['y'] - armour['y'])))]


def test_conqueror(game):
	"""The last rival's last city taken: the world conquered, and in the conqueror's replay the civilization the
	human destroyed (its leader before the gallery of those destroyed, SLAM1 and SLAM2), then the score and the Hall
	of Fame."""
	step = conqueror_setup(game, 'conquest')
	game.key(step)
	# each screen once it waits for a key (so the browser, slower, takes the same pictures): the capture, the reports,
	# the palace, the newspaper, "The entire world hails" before the gallery, the graph, the score, the Hall of Fame
	# (the scene of the civilization destroyed is compared frame by frame with the original, see original.py)
	shown = walk_screens(game, 'conquest', lambda s: 'Start a New Game' in s.get('menu', ''), limit=40)
	if len(shown) < 6:
		raise Failure(f'only {len(shown)} screens came with the conquest')


def make_conqueror_save(game):
	"""The conqueror scenario's save (saves/CIVIL17): see conqueror_setup."""
	step = conqueror_setup(game, 'conquest')
	save_game(game, 'armour waiting')
	print(f'SAVE: step {step}', flush=True)


LATER_AGE = 'know University,Industrialization,Electricity,Combustion,Invention'


def make_later_disorder_save(game):
	"""The later disorder scenario's save (saves/CIVIL18): as the disorder's (CIVIL12), with University known (the
	rioters of a later age)."""
	make_save(game, 'Armor', 'city about to riot', after=[LATER_AGE, 'citysize 8', 'cityworkers'])


def make_later_celebration_save(game):
	"""The later celebration scenario's save (saves/CIVIL19): as the celebration's (CIVIL13), with Industrialization
	known (the celebration of a later age)."""
	make_save(game, 'Armor', 'city about to celebrate', after=[LATER_AGE, 'citysize 4', 'cityworkers 2', 'rates 0 0'])


def make_gunpowder_conquest_save(game):
	"""The conquest scenario's save with Gunpowder known (saves/CIVIL20): the invaders of that age take the city."""
	make_save(game, 'Armor', 'armour waiting', after=['know Gunpowder', 'nounits {other}'])


def make_automobile_conquest_save(game):
	"""The conquest scenario's save with the Automobile known (saves/CIVIL21): the invaders of that age."""
	make_save(game, 'Armor', 'armour waiting', after=['know Gunpowder,Automobile', 'nounits {other}'])


def make_nuclear_save(game):
	"""The nuclear scenario's save (saves/CIVIL22): a nuclear missile next to another civilization's city (the
	human's city big enough to support it)."""
	make_save(game, 'Nuclear', 'missile ready', before=['citysize 12'])


def make_rival_space_save(game):
	"""The rival space scenario's save (saves/CIVIL23): another civilization's spaceship arrives when this turn ends,
	and the game is lost."""
	make_save(game, 'Armor', 'rival launched', after=['endgame rivalspace'])


def make_later_city_save(game):
	"""The later city scenario's save (saves/CIVIL24): the human knows Combustion and the rest of a later age (the view
	of the city), the city has 8 citizens, and the palace's parts are at each level: the building's (parts 1-7, the
	ones a player can build) from 1 to 4, and the gardens (parts 9-11) at 1, 2 and 3."""
	make_save(game, 'Armor', 'later city', after=[LATER_AGE, 'citysize 8',
		'palace 1:1,2:2,3:3,4:4,5:3,6:2,7:1,9:1,10:2,11:3'])


def make_caravan_save(game):
	"""The caravan scenario's save (saves/CIVIL5): a caravan from the human's city next to another civilization's city."""
	make_save(game, 'Caravan', 'caravan waiting')


def make_space_save(game):
	"""The space scenario's save (saves/CIVIL6): the human's spaceship arrives when this turn ends."""
	make_save(game, 'Armor', 'spaceship launched', after=['endgame space'])


def make_defeat_save(game):
	"""The defeat scenario's save (saves/CIVIL7): the human has no city and no unit left, so loses when a turn starts."""
	game.open()
	game.start()
	found_city(game, 'Lasttown')
	game.dismiss_notes()
	game.command('nocities 1')
	game.command('nounits 1')
	game.settle(limit=6)
	game.snap('nothing left', animated=True)
	game.key('Alt+g')
	game.choose('Save Game')
	game.choose_index('Select Save File', 0)
	game.menu_gone('Select Save File')
	game.settle(limit=5)
	game.key('Enter')
	game.settle()
	print(f"SAVE: cities {[c for c in game.state().get('cities', []) if c['player'] == 1]}", flush=True)


def make_disaster_save(game):
	"""The disaster scenario's save (saves/CIVIL10): turn 60 (disasters come after turn 50), pottery known (a city without a
	granary may starve), and two human cities (a player's only city has none), the second, Outpost, with 8 citizens. The
	end of turn's draw is fixed by the scenario (in the original, a patched copy of CIV.EXE): a famine in Outpost."""
	game.open()
	game.start()
	found_city(game, 'Envoytown')
	game.dismiss_notes()
	game.command('research 42')
	if game.command('addunit Settler 4 0') == '-1':
		raise Failure('the settlers were not placed')
	walk_screens(game, 'pottery')
	for _ in range(6):
		if game.state().get('active') == 'Settler':
			break
		game.key('s')
		game.settle(limit=6)
	if game.state().get('active') != 'Settler':
		raise Failure(f"the settlers never came up for orders: {game.state().get('active')}")
	found_city(game, 'Outpost')
	game.dismiss_notes()
	outpost = next(c for c in game.state().get('cities', []) if c['name'] == 'Outpost')
	game.command(f"citysize 8 {outpost['id']}")
	game.command('turn 60')
	game.settle(limit=6)
	game.snap('ready', animated=True)
	game.key('Alt+g')
	game.choose('Save Game')
	game.choose_index('Select Save File', 0)
	game.menu_gone('Select Save File')
	game.settle(limit=5)
	game.key('Enter')
	game.settle()
	print(f"SAVE: active {game.state().get('active')}, cities {[c for c in game.state().get('cities', []) if c['player'] == 1]}", flush=True)


def make_wonder_save(game):
	"""The wonder scenario's save (saves/CIVIL8): the human's city finishes the Pyramids when this turn ends."""
	make_save(game, 'Armor', 'pyramids nearly built', after=['produce -25'])


def make_palace_save(game):
	"""The palace scenario's save (saves/CIVIL9): the human's city has 12 citizens, and when the turn ends they give a
	palace section."""
	make_save(game, 'Armor', 'city too big', after=['citysize 12'])


def make_disorder_save(game):
	"""The disorder scenario's save (saves/CIVIL12): the human's city has 8 citizens, each working a square, no
	entertainer: more unhappy than happy, so when the turn ends it falls into disorder."""
	make_save(game, 'Armor', 'city about to riot', after=['citysize 8', 'cityworkers'])


def make_celebration_save(game):
	"""The celebration scenario's save (saves/CIVIL13): the human's city has 4 citizens, 2 working squares and 2
	entertaining, and all trade goes to luxuries: 2 happy citizens and none unhappy, so when the turn ends it celebrates
	'We love the leader' day."""
	make_save(game, 'Armor', 'city about to celebrate', after=['citysize 4', 'cityworkers 2', 'rates 0 0'])


def make_discovery_save(game):
	"""The discovery scenario's save (saves/CIVIL15): the human knows Electricity (the later scientists' picture) and
	all but has Theory of Gravity: it is discovered when the turn ends."""
	make_save(game, 'Armor', 'about to discover', after=['know Electricity', 'research 51'])


def make_spaceship_save(game):
	"""The spaceship scenario's save (saves/CIVIL16): the human's city has all the shields of an SS Structural, built
	when the turn ends (the spaceship's screen)."""
	make_save(game, 'Armor', 'about to build a spaceship part', after=['produce -23'])


def make_ship_save(game):
	"""The ship scenario's save (saves/CIVIL14): a trireme on the water near the human's city, waiting for orders, with
	water to sail to; the step there is printed."""
	game.open()
	game.start()
	found_city(game, 'Envoytown')
	game.dismiss_notes()
	placed = game.command('addship Trireme')
	if placed == 'no':
		raise Failure('no water near the city for a ship')
	x, y, tx, ty = (int(n) for n in placed.split())
	walk_screens(game, 'save turn')
	for _ in range(6):
		if game.state().get('active') == 'Trireme':
			break
		game.key('s')
		game.settle(limit=6)
	if game.state().get('active') != 'Trireme':
		raise Failure(f"the trireme never came up for orders: {game.state().get('active')}")
	dx = tx - x if abs(tx - x) <= 1 else (1 if tx < x else -1)    # (across the map's edge)
	save_game(game, 'trireme waiting')
	print(f'SAVE: trireme at {x},{y}: step {STEP_KEYS[(dx, ty - y)]} to {tx},{ty}', flush=True)


def make_battle_save(game):
	"""The battle scenario's save (saves/CIVIL11): an armour with a barbarian legion next to it, to attack."""
	make_save(game, 'Armor', 'armour and barbarian', after=['addunit Legion 0 1 0'])
	state = game.state()
	armour = next(u for u in state.get('units', []) if u.get('type') == 'Armor')
	print(f"SAVE: armour {armour}, near {state.get('near')}", flush=True)


def test_diplomat(game):
	"""A diplomat's choices on entering another civilization's city, and a caravan's (a trade route)."""
	game.open()
	game.start()
	found_city(game, 'Envoytown')
	game.dismiss_notes()
	others = sorted({c['player'] for c in game.state().get('cities', [])} - {0, 1})
	if not others:
		raise Failure('no other civilization has a city')
	menu = enter_city_with(game, 'Diplomat', others[0], 'diplomat at the gates')
	if 'embassy' not in menu.lower():
		raise Failure(f'the diplomat was not given his choices: {menu!r}')
	game.key('Enter')                  # establish an embassy
	answer_screens(game, 'embassy')
	menu = enter_city_with(game, 'Diplomat', others[0], 'second diplomat at the gates')
	game.choose('Investigate') if 'Investigate' in menu else game.key('Enter')
	answer_screens(game, 'investigation')
	menu = enter_city_with(game, 'Caravan', others[-1], 'caravan at the gates')
	if 'trade' not in menu.lower():
		raise Failure(f'the caravan was not offered a trade route: {menu!r}')
	game.key('Enter')
	answer_screens(game, 'trade route')
	# a city that is no capital is incited to revolt: the price, then "Civil War in ..." and the city changes hands
	game.command(f'nopalace {others[0]}')
	menu = enter_city_with(game, 'Diplomat', others[0], 'third diplomat at the gates')
	if 'Incite' not in menu:
		raise Failure(f'the diplomat was not offered to incite a revolt: {menu!r}')
	target = next(c for c in game.state().get('cities', []) if c['player'] == others[0])
	game.choose('Incite')
	game.settle(limit=6)
	game.snap('revolt price', animated=True)
	if 'revolt' not in game.menu().lower():
		raise Failure(f'no price for the revolt came: {game.menu()!r}')
	game.choose('Incite revolt')
	answer_screens(game, 'revolt')
	if any(c['player'] == others[0] and (c['x'], c['y']) == (target['x'], target['y']) for c in game.state().get('cities', [])):
		raise Failure(f"the incited city {target['name']} did not change hands")
	# a city of the player's that goes over to the barbarians: "... declare independence in ..."
	game.command('independence 1')
	seen = walk_screens(game, 'independence')
	if not any('independence' in text.lower() for text in seen):
		raise Failure(f'no city declared independence: {seen}')
	game.snap('after the envoys', animated=True)


def test_disasters(game):
	"""The domestic advisor's report of a disaster: a famine (once pottery is known), and riots in a city too big."""
	game.open()
	game.start()
	found_city(game, 'Stormtown')
	game.dismiss_notes()
	game.command('research 42')                       # pottery: a city without a granary may starve
	walk_screens(game, 'pottery')
	game.command('citysize 6')
	game.command('disaster 4')                        # famine
	walk_screens(game, 'famine')
	city = next(c for c in game.state().get('cities', []) if c.get('name') == 'Stormtown')
	if city.get('size', 0) >= 6:
		raise Failure(f'the famine did not strike: {city}')
	game.command('citysize 12')
	game.command('disaster 7')                        # civil unrest in a city with more unhappy than happy citizens
	walk_screens(game, 'unrest')
	game.snap('after the disasters', animated=True)


# layout problems the original has too (seen in the comparison with it): kept, as the original's
AS_ORIGINAL = [
	"text off the screen: 'Prob. of Success' at 242,",   # the spaceship's screen: cut off at the right edge (original.py spaceship-part)
]


def ending_test(ending):
	"""The screens of the end of a game: the spaceship arriving at Alpha Centauri, the planet conquered, or the player defeated (the
	news, the replay, the score, the Hall of Fame), each answered until the game goes back to its title."""
	def test(game):
		game.open()
		game.start()
		found_city(game, 'Lasttown')
		game.dismiss_notes()
		if game.command(f'endgame {ending}') != 'ok':
			raise Failure('the endgame command did not take')
		game.key('Space')
		# the spaceship's journey and the ruins of a lost civilization are long animations that take no keys (as in the
		# original): pictures of them on the way
		picture_long_animation(game, 'animation')
		if ending == 'defeat':
			follow_defeat(game, 'defeat')
			return
		shown = walk_screens(game, 'ending', lambda s: 'Start a New Game' in s.get('menu', ''), limit=40)
		if len(shown) < 2:
			raise Failure(f'only {len(shown)} screens came with the end of the game')
		if game.state().get('running', True):
			game.settle(limit=8)
			game.snap('after the game', animated=True)
	return test


def new_screen(screen, last, share=0.1):
	"""True if screen (RGB bytes) differs from last in at least share of its pixels: another screen, not a frame of
	the same one's animation (a stormy sky, cycling colours)."""
	if last is None or screen is None or len(screen) != len(last):
		return screen != last
	differ = sum(1 for i in range(0, len(screen), 3) if screen[i:i + 3] != last[i:i + 3])
	return differ >= share * len(screen) // 3


def follow_defeat(game, label, done=None, period=10):
	"""The ruins of a lost civilization, its lines of text on timers, then the end of the game (as in the original): a
	picture every 10 seconds when the screen has changed (so the browser, slower, takes the same pictures), the screens
	before it answered with Enter; until the game ends, or done(state) (pictured, not answered)."""
	last, previous, shown, still = None, None, 0, 0
	for step in range(400 // period):
		state = game.state()
		if not state.get('running', True):
			break
		if done and done(state):
			game.settle(limit=6)
			shown += 1
			game.snap(f'{label} {shown}', animated=True)
			return
		screen = game.screen()
		still = 0 if new_screen(screen, previous) else still + 1     # (a sky that moves is still the same screen)
		previous = screen
		if new_screen(screen, last):
			shown += 1
			game.snap(f'{label} {shown}', animated=True)
			last = screen
		if period < 10 and still * period >= 6 and not state.get('menu'):
			for key in ('4', '1'):       # a screen that takes no Enter: the palace the citizens give (a section, its kind)
				game.key(key)
				time.sleep(2)
			still = 0
		elif state.get('menu') or state.get('waitingForKey') or state.get('orders'):
			game.key('Enter')        # the screens before it (a note, the research question, the end of the turn)
			time.sleep(3)            # (not settle: an animation on the way takes no keys, as in the original)
		else:
			time.sleep(period)
	if game.state().get('running', True):
		raise Failure('the game did not end after the defeat')


# the governments a leader's picture can show (GovernmentTypeEnum numbers: Despotism, Monarchy, Republic, Communism), each
# before Invention and after it (Communism has one picture), as (government, invention)
LEADER_BACKDROPS = [(1, 0), (1, 1), (2, 0), (2, 1), (4, 0), (4, 1), (3, 0)]


def test_tour_leaders(game):
	"""Every leader text in a meeting, with each leader in turn and each mood (the human plays the Romans), and a
	leader under each government, before and after Invention (the picture behind the leader), with all four attendants."""
	nations = [n for n in sorted(EARTH_STARTS) if n & 7 not in (0, 1)]
	meetings = [f'{nations[i % len(nations)]},{i % 3},1,{topic}' for i, topic in enumerate(LEADER_TOPICS)]
	meetings += [f'{n},0,1,*ATTITUDE' for n in nations]          # every leader at least once with a short text
	meetings += [f'{nations[i]},0,1,,{government},{invention},7' for i, (government, invention) in enumerate(LEADER_BACKDROPS)]
	game.env['OPENCIV1_TEST_MEET'] = '|'.join(meetings)
	game.open()
	game.start(tribe='Roman')
	tour(game, len(meetings))


def test_tour_leaders_rome(game):
	"""The two leaders the Roman tour cannot meet, as the Babylonians: the Romans' own and the Russians' (who share
	the Romans' place among the civilizations)."""
	meetings = ['1,0,1,*ATTITUDE', '9,1,1,*ATTITUDE']
	game.env['OPENCIV1_TEST_MEET'] = '|'.join(meetings)
	game.open()
	game.start(tribe='Babylonian')
	tour(game, len(meetings))


TESTS = {
	'title': test_title,
	'new-game': test_new_game,
	'earth-romans': earth_test('Romans'),
	'earth-germans': earth_test('Germans'),
	'earth-french': earth_test('French'),
	'earth-english': earth_test('English'),
	'found-city': test_found_city,
	'reports': test_reports,
	'screens': test_screens,
	'title-screens': test_title_screens,
	'civilopedia': test_civilopedia,
	'more-screens': test_more_screens,
	'end-turn': test_end_turn,
	'whole-map': test_whole_map,
	'disabled-choices': test_disabled_choices,
	'goto': test_goto,
	'goto-unexplored': test_goto_unexplored,
	'unit-badges': test_unit_badges,
	'save-load': test_save_load,
	'last-turn': test_last_turn,
	'load-while-playing': test_load_while_playing,
	'preferences': test_preferences,
	'classic-graphics': test_classic_graphics,
	'retire': test_retire,
	'fourteen': test_fourteen,
	'animations': test_animations,
}
FULL_ONLY = {'earth-germans-turns': test_earth_germans_turns}
# tours use test hooks set through the game's environment: desktop only
DESKTOP_ONLY = {'tour-encyclopedia': test_tour_encyclopedia, 'tour-leaders': test_tour_leaders, 'tour-leaders-rome': test_tour_leaders_rome,
	'creation-story': test_creation_story,

	'make-diplomat-save': make_diplomat_save, 'make-conquest-save': make_conquest_save, 'make-conqueror-save': make_conqueror_save,
	'make-later-disorder-save': make_later_disorder_save, 'make-later-celebration-save': make_later_celebration_save,
	'make-gunpowder-conquest-save': make_gunpowder_conquest_save, 'make-automobile-conquest-save': make_automobile_conquest_save,
	'make-nuclear-save': make_nuclear_save, 'make-rival-space-save': make_rival_space_save,
	'make-later-city-save': make_later_city_save,
	'make-caravan-save': make_caravan_save, 'make-space-save': make_space_save,
	'make-defeat-save': make_defeat_save, 'make-wonder-save': make_wonder_save, 'make-disaster-save': make_disaster_save, 'make-palace-save': make_palace_save,
	'make-battle-save': make_battle_save, 'make-disorder-save': make_disorder_save,
	'make-celebration-save': make_celebration_save, 'make-ship-save': make_ship_save,
	'make-discovery-save': make_discovery_save, 'make-spaceship-save': make_spaceship_save}
# the events of a game, brought about with test commands (TestProbe.RunGameCommand), which both builds take
TESTS.update({'events': test_events, 'emissaries': test_emissaries, 'city-events': test_city_events, 'conquest': test_conquest, 'conqueror': test_conqueror, 'diplomat': test_diplomat,
	'disasters': test_disasters, 'later-city-screens': test_later_city_screens, 'later-war-screens': test_later_war_screens,
	'space-victory': ending_test('space'), 'conquest-victory': ending_test('conquest'), 'defeat': ending_test('defeat')})
for _nation in ('Babylonians', 'Egyptians', 'Americans', 'Greeks', 'Indians', 'Russians', 'Zulus', 'French', 'Aztecs', 'Chinese', 'English', 'Mongols'):
	FULL_ONLY[f'earth-{_nation.lower()}'] = earth_test(_nation)


# --- the site, for the browser: a local server with the cross-origin isolation headers WebAssembly threads need ---

class Handler(http.server.SimpleHTTPRequestHandler):
	protocol_version = 'HTTP/1.1'
	extensions_map = {**http.server.SimpleHTTPRequestHandler.extensions_map,
		'.wasm': 'application/wasm', '.js': 'text/javascript', '.mjs': 'text/javascript', '.dat': 'application/octet-stream'}

	def end_headers(self):
		self.send_header('Cross-Origin-Opener-Policy', 'same-origin')
		self.send_header('Cross-Origin-Embedder-Policy', 'require-corp')
		self.send_header('Cache-Control', 'no-cache')
		super().end_headers()

	def log_message(self, *args):
		pass


class Server(http.server.ThreadingHTTPServer):
	request_queue_size = 128    # (the page opens many connections at once: with the usual 5 a busy machine drops some)

	def handle_error(self, request, client_address):
		pass                     # a reloading page drops its open requests: not worth a traceback


def serve(site):
	server = Server(('127.0.0.1', 0), functools.partial(Handler, directory=site))
	threading.Thread(target=server.serve_forever, daemon=True).start()
	return server, f'http://127.0.0.1:{server.server_address[1]}/'


# --- running and the report ---

TEST_LIMIT = 2400     # seconds a test may take before the watchdog stops it (the longest take 25 minutes in a very busy browser)


def descendants():
	"""The processes started by this one, and theirs (Linux; elsewhere none): (pid, command line)."""
	parents = {}
	try:
		for entry in os.listdir('/proc'):
			if entry.isdigit():
				try:
					with open(f'/proc/{entry}/stat') as f:
						parents[int(entry)] = int(f.read().rsplit(')', 1)[1].split()[1])
				except (OSError, ValueError, IndexError):
					pass
	except OSError:
		return []
	found, mine = [], {os.getpid()}
	changed = True
	while changed:
		changed = False
		for pid, parent in parents.items():
			if parent in mine and pid not in mine:
				mine.add(pid)
				changed = True
	for pid in mine - {os.getpid()}:
		try:
			with open(f'/proc/{pid}/cmdline', 'rb') as f:
				found.append((pid, f.read().replace(b'\0', b' ').decode(errors='replace')))
		except OSError:
			pass
	return found


def stop_hung_test(stopped):
	"""The watchdog: stops the desktop runner and the browser's page processes, so the call the test is stuck in fails."""
	stopped.append(True)
	for pid, command in descendants():
		if 'ScreenRunner' in command or '--type=renderer' in command:
			try:
				os.kill(pid, 9)
			except OSError:
				pass


def run(make_game, name, test):
	game = make_game(name)
	ok, message = True, ''
	stopped = []
	watchdog = threading.Timer(TEST_LIMIT, stop_hung_test, [stopped])
	watchdog.daemon = True
	watchdog.start()
	try:
		test(game)
		game.check()
		game.collect_layout('end')
		if game.layout_problems:
			raise Failure(f'{len(game.layout_problems)} layout problems:\n' + '\n'.join(f'at {step!r}: {problem}' for step, problem in game.layout_problems))
	except Failure as e:
		ok, message = False, str(e)
	except Exception:
		ok, message = False, traceback.format_exc(limit=3)
	watchdog.cancel()
	if stopped:
		ok, message = False, f'stopped after {TEST_LIMIT} s: the test hung (last log lines below)\n' + '\n'.join(getattr(game, 'log', [])[-15:]) + '\n' + message
	if not ok:
		try:
			game.snap('failed')
		except Exception:
			pass
	seconds = time.time() - game.started
	game.close()
	return game, ok, message, seconds


def compare_failures(steps):
	failures = []
	for label, file, note, comparison in steps:
		if comparison and not comparison.get('animated') and (comparison.get('error') or comparison.get('pixels')):
			failures.append(f'{label}: {comparison.get("error") or str(comparison["pixels"]) + " pixels differ from the desktop"}')
	return failures


def report(out, mode, results, total):
	rows = []
	for name, test, ok, message, seconds, steps, missing in results:
		pictures = []
		for label, file, note, comparison in steps:
			extra = ''
			if comparison:
				if comparison.get('error'):
					extra = f'<br><b>{html.escape(comparison["error"])}</b>'
				elif comparison.get('pixels'):
					kind = 'animated, not checked' if comparison.get('animated') else 'DIFFERENT'
					extra = (f'<br><b>{comparison["pixels"]} pixels differ ({kind})</b> · <a href="{html.escape(comparison["desktop"])}">desktop</a>'
						f' · <a href="{html.escape(comparison["difference"])}">difference</a>')
				else:
					extra = '<br>same as the desktop'
			pictures.append(f'<figure><img src="{html.escape(file)}" loading="lazy" alt="{html.escape(label)}"><figcaption>{html.escape(label)}'
				f'{"<br>" + html.escape(note) if note else ""}{extra}</figcaption></figure>')
		rows.append(f'<section class="{"pass" if ok else "fail"}"><h2>{"PASSED" if ok else "FAILED"} · {html.escape(name)} '
			f'<small>{seconds:.0f} s</small></h2><p>{html.escape(test.__doc__ or "")}</p>'
			f'{"<pre>" + html.escape(message) + "</pre>" if message else ""}'
			f'{"<p>Pictures not made yet (shown blank): " + html.escape(", ".join(missing)) + "</p>" if missing else ""}'
			f'<p><a href="{html.escape(name)}-console.txt">game console</a></p>'
			f'<div class="shots">{"".join(pictures)}</div></section>')
	passed = sum(1 for r in results if r[2])
	title = {'desktop': 'OpenCiv1 tests (desktop)', 'browser': 'OpenCiv1 tests (browser)', 'compare': 'OpenCiv1: browser compared with desktop'}[mode]
	with open(os.path.join(out, 'index.html'), 'w') as f:
		f.write(f'''<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>{title}</title>
<style>body{{font:15px/1.4 system-ui,sans-serif;margin:24px;background:#f6f6f4;color:#222}}
section{{background:#fff;border-left:6px solid #2a7;padding:8px 16px;margin:16px 0}} section.fail{{border-color:#c33}}
h2{{font-size:17px;margin:6px 0}} small{{color:#777;font-weight:normal}} pre{{white-space:pre-wrap;background:#fee;padding:8px}}
.shots{{display:flex;flex-wrap:wrap;gap:8px}} figure{{margin:0;width:320px}} img{{width:320px;image-rendering:pixelated;border:1px solid #ccc}}
figcaption{{font-size:12px;color:#555;white-space:pre-wrap}}</style></head><body><h1>{title}</h1>
<p>{passed} of {len(results)} passed in {total:.0f} s.</p>{"".join(rows)}</body></html>''')


# the original game's pictures that OpenCiv1 never loads, so no test can reach them
NOT_LOADED = {
	'ADSCREEN.PIC': "the original's advertisement for other games, shown as it quits: left out on purpose",
	'BIRTH0.PIC': "the starry sky behind the original's opening credits (named beside them in CIV.EXE): the credits are left out on purpose",
	'SPRITES.PIC': 'named in CIV.EXE beside the VGA terrain pictures, apparently for its other graphics modes (EGA, Tandy)',
	'KINK00.PIC': "the original's EGA mode only: its conqueror's replay loads it in place of KING00",
	'KINK03.PIC': "the original's EGA mode only: its conqueror's replay loads it in place of KING03",
	'SLAG2.PIC': "the original's EGA mode only: its conqueror's replay loads it in place of SLAM2 (the leaders' faces)"}


def coverage(data, folders):
	"""Prints which of DATA's pictures each results folder's tests reached; True if each reached them all."""
	pictures = sorted(f.upper() for f in os.listdir(data) if f.upper().endswith('.PIC'))
	complete = True
	for folder in folders:
		reached = {}
		for where, _, files in os.walk(folder):
			for file in files:
				if file.endswith('-pictures.txt'):
					test = os.path.relpath(os.path.join(where, file[:-len('-pictures.txt')]), folder)
					for line in open(os.path.join(where, file)):
						if line.strip():
							reached.setdefault(line.strip().upper(), set()).add(test)
		wanted = [p for p in pictures if p not in NOT_LOADED]
		missing = [p for p in wanted if p not in reached]
		print(f'{folder}: {len(wanted) - len(missing)} of {len(wanted)} screens reached')
		for picture in missing:
			print(f'  not reached: {picture}')
		complete = complete and not missing
	print(f'never loaded by OpenCiv1 ({len(NOT_LOADED)}):')
	for picture, reason in NOT_LOADED.items():
		print(f'  {picture}: {reason}')
	return complete


def main():
	args = sys.argv[1:]
	if len(args) >= 3 and args[0] == 'coverage':
		sys.exit(0 if coverage(os.path.expanduser(args[1]), args[2:]) else 1)
	if len(args) < 2 or args[0] not in ('desktop', 'browser', 'compare'):
		print(__doc__)
		sys.exit(2)
	mode, out = args[0], os.path.abspath(args[1])
	option = lambda name: args[args.index(name) + 1] if name in args else None
	everything = dict(TESTS, **FULL_ONLY, **(DESKTOP_ONLY if mode == 'desktop' else {}))
	tests = dict(TESTS, **(DESKTOP_ONLY if mode == 'desktop' else {}))
	if '--full' in args:
		tests = everything
	if option('--only'):
		wanted = option('--only').split(',')
		unknown = [w for w in wanted if w not in everything]
		if unknown:
			print(f'unknown tests: {unknown}; the tests are: {", ".join(everything)}')
			sys.exit(2)
		tests = {name: everything[name] for name in wanted}
	art = option('--art') or os.path.join(ROOT, 'art')      # the replacement pictures; '--art none' for none
	art = None if art == 'none' else os.path.abspath(art)
	runner = option('--runner') or RUNNER
	data = option('--data')          # the game's data folder (such as the original game's files); empty if not given
	data = os.path.abspath(os.path.expanduser(data)) if data else None
	site = option('--site')
	if mode != 'desktop' and not site:
		print('the browser needs --site SITE_DIR (made by browser/build-site.sh)')
		sys.exit(2)
	if mode != 'browser' and not os.path.exists(runner):
		print(f'no runner at {runner}: dotnet build tests/ScreenRunner -c Debug')
		sys.exit(2)
	if mode == 'compare' and not option('--art'):
		art = os.path.join(os.path.abspath(site), 'art')      # the same pictures as the site
	os.makedirs(out, exist_ok=True)

	results = []
	began = time.time()
	playwright = browser = server = None
	if mode != 'desktop':
		from playwright.sync_api import sync_playwright
		server, url = serve(os.path.abspath(site))
		playwright = sync_playwright().start()
		launch = {'executable_path': os.environ['CHROMIUM']} if os.environ.get('CHROMIUM') else {}
		browser = playwright.chromium.launch(**launch)
	try:
		for name, test in tests.items():
			if mode == 'desktop':
				game, ok, message, seconds = run(lambda n: DesktopGame(out, n, art, runner, data=data), name, test)
			elif mode == 'browser':
				game, ok, message, seconds = run(lambda n: BrowserGame(out, n, browser, url), name, test)
			else:
				# the desktop first, into a folder of its own; its screens are the reference for the browser
				desktop_out = os.path.join(out, 'desktop')
				os.makedirs(desktop_out, exist_ok=True)
				reference_game, ok, message, _ = run(lambda n: recording(DesktopGame(desktop_out, n, art, runner, data=data, replace_originals=True)), name, test)
				reference = {}
				for number, (label, file, note, comparison) in enumerate(reference_game.steps, 1):
					path = os.path.join(desktop_out, f'{name}-{number:02d}.rgb')
					moving = path[:-4] + '.moving'
					reference[number] = (label, open(path, 'rb').read() if os.path.exists(path) else None,
						open(moving, 'rb').read() if os.path.exists(moving) else None)
				game, ok_browser, message_browser, seconds = run(lambda n: BrowserGame(out, n, browser, url, reference), name, test)
				failures = compare_failures(game.steps)
				if not ok:
					message = f'on the desktop: {message}'
				elif not ok_browser:
					ok, message = False, f'in the browser: {message_browser}'
				elif failures:
					ok, message = False, 'the browser draws differently from the desktop:\n' + '\n'.join(failures)
				# every screen that asked for something must have come in both
				passing = getattr(reference_game, 'passing', []) + getattr(game, 'passing', [])
				shown = [[label for label, _, _, _ in g.steps if label not in passing] for g in (reference_game, game)]
				if sorted(shown[0]) != sorted(shown[1]):
					ok = False
					only = [[label for label in shown[i] if label not in shown[1 - i]] for i in (0, 1)]
					message = (message + '\n' if message else '') + (f'the desktop took {len(reference_game.steps)} steps, the browser {len(game.steps)}: '
						f'only on the desktop {only[0]}, only in the browser {only[1]}')
				elif len(reference_game.steps) != len(game.steps):
					taken = [[label for label, _, _, _ in g.steps] for g in (reference_game, game)]
					extra = [label for i in (0, 1) for label in taken[i] if taken[i].count(label) != taken[1 - i].count(label)]
					print(f'  {name}: between two screens, not in both builds: {sorted(set(extra))}', flush=True)
			results.append((name, test, ok, message, seconds, game.steps, game.missing))
			print(f'{"PASSED" if ok else "FAILED"} {name} ({seconds:.0f} s){": " + message.splitlines()[0] if message else ""}', flush=True)
			report(out, mode, results, time.time() - began)
	finally:
		if browser:
			browser.close()
			playwright.stop()
		if server:
			server.shutdown()
	failed = sum(1 for r in results if not r[2])
	print(f'{len(results) - failed} of {len(results)} passed; report: {os.path.join(out, "index.html")}')
	sys.exit(1 if failed else 0)


if __name__ == '__main__':
	main()
