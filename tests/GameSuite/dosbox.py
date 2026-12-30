"""Runs the original game (CIV.EXE) in DOSBox-X on a hidden X screen (Xvfb), types keys into it and reads its screen.

Needs: dosbox-x, Xvfb, libX11 and libXtst (no Python packages). The original game files are copied to a scratch folder
first, so the originals are never changed. What it reads stays on this computer: the original's pictures are not ours to
share.
"""

import ctypes
import ctypes.util
import os
import shutil
import signal
import subprocess
import time

X11 = ctypes.cdll.LoadLibrary(ctypes.util.find_library('X11') or 'libX11.so.6')
XTST = ctypes.cdll.LoadLibrary(ctypes.util.find_library('Xtst') or 'libXtst.so.6')


def end_with_the_suite():
	"""In a program just started: Linux ends it when the suite ends, also when the suite is killed (DOSBox-X would run on
	and take a whole processor)."""
	ctypes.CDLL(None).prctl(1, signal.SIGKILL)      # PR_SET_PDEATHSIG


class XImage(ctypes.Structure):
	_fields_ = [('width', ctypes.c_int), ('height', ctypes.c_int), ('xoffset', ctypes.c_int), ('format', ctypes.c_int),
		('data', ctypes.POINTER(ctypes.c_ubyte)), ('byte_order', ctypes.c_int), ('bitmap_unit', ctypes.c_int),
		('bitmap_bit_order', ctypes.c_int), ('bitmap_pad', ctypes.c_int), ('depth', ctypes.c_int),
		('bytes_per_line', ctypes.c_int), ('bits_per_pixel', ctypes.c_int)]


X11.XOpenDisplay.restype = ctypes.c_void_p
X11.XOpenDisplay.argtypes = [ctypes.c_char_p]
X11.XDefaultRootWindow.restype = ctypes.c_ulong
X11.XDefaultRootWindow.argtypes = [ctypes.c_void_p]
X11.XGetImage.restype = ctypes.POINTER(XImage)
X11.XGetImage.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_int, ctypes.c_int, ctypes.c_uint, ctypes.c_uint,
	ctypes.c_ulong, ctypes.c_int]
X11.XDestroyImage.argtypes = [ctypes.POINTER(XImage)]
X11.XKeysymToKeycode.restype = ctypes.c_ubyte
X11.XKeysymToKeycode.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
X11.XStringToKeysym.restype = ctypes.c_ulong
X11.XStringToKeysym.argtypes = [ctypes.c_char_p]
X11.XFlush.argtypes = [ctypes.c_void_p]
X11.XCloseDisplay.argtypes = [ctypes.c_void_p]
XTST.XTestFakeKeyEvent.argtypes = [ctypes.c_void_p, ctypes.c_uint, ctypes.c_int, ctypes.c_ulong]
XTST.XTestFakeButtonEvent.argtypes = [ctypes.c_void_p, ctypes.c_uint, ctypes.c_int, ctypes.c_ulong]
XTST.XTestFakeMotionEvent.argtypes = [ctypes.c_void_p, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_ulong]

# the suite's key names (as in suite.KEYS) to X key names
X_KEYS = {'Enter': 'Return', 'Escape': 'Escape', 'Space': 'space', 'Up': 'Up', 'Down': 'Down', 'Left': 'Left',
	'Right': 'Right', 'Home': 'Home', 'End': 'End', 'PageUp': 'Prior', 'PageDown': 'Next', 'Tab': 'Tab',
	'Backspace': 'BackSpace', 'Alt': 'Alt_L', 'Shift': 'Shift_L', 'Ctrl': 'Control_L',
	'F1': 'F1', 'F2': 'F2', 'F3': 'F3', 'F4': 'F4', 'F5': 'F5', 'F6': 'F6', 'F7': 'F7', 'F8': 'F8', 'F9': 'F9', 'F10': 'F10'}

WIDTH, HEIGHT, SCALE = 320, 200, 2


class OriginalGame:
	def __init__(self, data, work, display=':77', cycles='max'):
		self.data, self.work, self.display_name, self.cycles = data, work, display, cycles
		self.xvfb = self.dosbox = self.display = None

	def open(self, command='CIV'):
		game = os.path.join(self.work, 'civ')
		shutil.rmtree(game, ignore_errors=True)
		shutil.copytree(self.data, game)
		config = os.path.join(self.work, 'dosbox.conf')
		with open(config, 'w') as f:
			f.write(f"""[sdl]
fullscreen=false
windowresolution={WIDTH * SCALE}x{HEIGHT * SCALE}
output=surface
autolock=false
showmenu=false
[render]
aspect=false
scaler=normal2x
frameskip=0
[cpu]
cycles={self.cycles}
[mixer]
nosound=true
[speaker]
pcspeaker=false
[sblaster]
sbtype=none
[log]
logfile=
[autoexec]
mount c "{game}"
c:
{command}
""")
		self.xvfb = subprocess.Popen(['Xvfb', self.display_name, '-screen', '0', f'{WIDTH * SCALE}x{HEIGHT * SCALE}x24', '-nolisten', 'tcp'],
			stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, preexec_fn=end_with_the_suite)
		for _ in range(50):
			self.display = X11.XOpenDisplay(self.display_name.encode())
			if self.display:
				break
			time.sleep(0.1)
		if not self.display:
			raise RuntimeError('Xvfb did not start')
		environment = dict(os.environ, DISPLAY=self.display_name, SDL_AUDIODRIVER='dummy')
		self.dosbox = subprocess.Popen(['dosbox-x', '-conf', config, '-fastlaunch', '-nomenu', '-nogui'],
			env=environment, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, cwd=self.work,
			preexec_fn=end_with_the_suite)
		time.sleep(2)

	def close(self):
		# the display first: Xlib ends the whole program when its X server goes away under it
		if self.display:
			X11.XCloseDisplay(self.display)
			self.display = None
		for process in (self.dosbox, self.xvfb):
			if process and process.poll() is None:
				process.terminate()
				try:
					process.wait(5)
				except subprocess.TimeoutExpired:
					process.kill()

	def running(self):
		return self.dosbox is not None and self.dosbox.poll() is None

	def keycodes(self, name):
		parts = name.split('+') if len(name) > 1 else [name]
		codes = []
		for part in parts:
			symbol = X_KEYS.get(part, part)
			keysym = X11.XStringToKeysym(symbol.encode())
			codes.append(X11.XKeysymToKeycode(self.display, keysym))
		return codes

	def press(self, name):
		"""Holds a key down, without waiting (see release)."""
		for code in self.keycodes(name):
			XTST.XTestFakeKeyEvent(self.display, code, True, 0)
		X11.XFlush(self.display)

	def release(self, name):
		for code in reversed(self.keycodes(name)):
			XTST.XTestFakeKeyEvent(self.display, code, False, 0)
		X11.XFlush(self.display)

	def key(self, name, hold=0.08):
		"""Presses a key ('Enter', 'a', 'Alt+e', 'Shift+Up')."""
		codes = self.keycodes(name)
		for code in codes:
			XTST.XTestFakeKeyEvent(self.display, code, True, 0)
			X11.XFlush(self.display)
			time.sleep(0.03)
		time.sleep(hold)
		for code in reversed(codes):
			XTST.XTestFakeKeyEvent(self.display, code, False, 0)
			X11.XFlush(self.display)
			time.sleep(0.03)
		time.sleep(0.1)

	def click(self, x, y, button=1):
		"""Clicks at a game pixel (320x200), with the window at the screen's top left corner."""
		XTST.XTestFakeMotionEvent(self.display, -1, x * SCALE + SCALE // 2, y * SCALE + SCALE // 2, 0)
		X11.XFlush(self.display)
		time.sleep(0.1)
		XTST.XTestFakeButtonEvent(self.display, button, True, 0)
		X11.XFlush(self.display)
		time.sleep(0.25)          # the game looks at the mouse buttons only now and then
		XTST.XTestFakeButtonEvent(self.display, button, False, 0)
		X11.XFlush(self.display)
		time.sleep(0.1)

	def move(self, x, y):
		"""Moves the mouse pointer to a game pixel."""
		XTST.XTestFakeMotionEvent(self.display, -1, x * SCALE + SCALE // 2, y * SCALE + SCALE // 2, 0)
		X11.XFlush(self.display)
		time.sleep(0.1)

	def raw(self):
		"""The whole X screen as (width, height, BGRX bytes)."""
		root = X11.XDefaultRootWindow(self.display)
		image = X11.XGetImage(self.display, root, 0, 0, WIDTH * SCALE, HEIGHT * SCALE, 0xFFFFFFFF, 2)
		if not image:
			raise RuntimeError('could not read the screen')
		try:
			contents = image.contents
			data = ctypes.string_at(contents.data, contents.bytes_per_line * contents.height)
			return contents.width, contents.height, contents.bytes_per_line, data
		finally:
			X11.XDestroyImage(image)

	def screen(self):
		"""The game's 320x200 screen as RGB bytes (the window is found as the non-black area's top left corner)."""
		width, height, stride, data = self.raw()
		left, top = self.window_origin(width, height, stride, data)
		out = bytearray(WIDTH * HEIGHT * 3)
		for y in range(HEIGHT):
			row = (top + y * SCALE) * stride
			for x in range(WIDTH):
				at = row + (left + x * SCALE) * 4
				o = (y * WIDTH + x) * 3
				out[o], out[o + 1], out[o + 2] = data[at + 2], data[at + 1], data[at]
		return bytes(out)

	_origin = None

	def window_origin(self, width, height, stride, data):
		# without a window manager the window opens at 0,0
		return 0, 0
