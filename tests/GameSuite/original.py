"""Compares OpenCiv1 (the desktop build, with the original game files) with the original game (CIV.EXE in DOSBox-X).

    python3 tests/GameSuite/original.py OUT DATA [--only NAME,...]

DATA is a folder with the original game (CIV.EXE and its files). Both games get the same keys and clicks; after each
one the suite waits until the screen stays still, and at each snap it compares the two 320 x 200 screens. Screens that
depend on the random numbers (the map, starting technologies) are kept for looking at but do not count: the two
games' random numbers differ.

The report (OUT/index.html) holds the original's screens: they are not ours to share, so it stays on this computer.
Needs dosbox-x, Xvfb, libX11 and libXtst, and tests/ScreenRunner built (see suite.py).
"""

import html
import os
import shutil
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dosbox  # noqa: E402
import suite  # noqa: E402

# colour difference per channel still counted as the same colour (the two convert the VGA palette's 6-bit values to
# 8 bits differently)
COLOUR_TOLERANCE = 12

# a step: (verb, argument, label of the snap after it or None, how to compare)
#   verbs: key NAME | click X Y | original-key NAME (to the original only: a question OpenCiv1 leaves out on purpose)
#   compare: 'same' (the screens must match), 'random' (they may differ: kept to look at), a region (x, y, width,
#   height) that must match, or a list of them
MAP_FREE = [(0, 0, 320, 8)]                       # the menu bar, over a random map
LIST = [(0, 12, 320, 188)]                        # a Civilopedia list, without its title (renamed)
# a Civilopedia page, without its border (one of two, at random) and its subtitle, renamed on purpose ("Technology
# Advance", "Unit Type")
PAGE = [(8, 8, 304, 25), (8, 45, 304, 147)]
RENAMED = 'renamed'                               # menu items renamed on purpose: kept to look at, not counted


def enter(label, compare='same'):
	return ('key', 'Enter', label, compare)


START = [
	('still', None, 'title', [(96, 136, 130, 56)]),   # the menu: the logo's colours cycle
	enter('creation story', 'random'),            # animated
	enter('difficulty'),
	# (OpenCiv1's list has one more line, at the top for 14 civilizations: without the lines and the box's lower edge)
	enter('competition', [(0, 0, 320, 45), (0, 45, 156, 155), (156, 106, 164, 94)]),
	enter('tribes'),
	enter('name', [(0, 0, 320, 104), (0, 104, 200, 12), (0, 116, 320, 84)]),   # not where the cursor blinks
	enter('intro', 'random'),                    # the starting technologies are random
	enter('help overlay', 'random'),
	enter('first turn', [(0, 88, 80, 8)]),      # the map is random: the treasury and rates line is not
	('key', 'Escape', None, None),               # closes the note
]


def civilopedia(menu_downs, click=None, pages=None, later_pages=None):
	"""Opens the Civilopedia menu, picks the list menu_downs below 'Complete', clicks an entry and pages through it."""
	# Alt+C: a click on the menu bar is lost now and then in the original, and its arrow keys then move a unit
	steps = [('key', 'Alt+c', 'civilopedia menu', RENAMED)]
	steps += [('key', 'Down', None, None)] * menu_downs
	name = ['complete', 'advances', 'improvements', 'units', 'terrain', 'concepts'][menu_downs]
	steps.append(('key', 'Enter', f'{name} list', LIST))
	if click:
		x, y, page = click
		steps.append(('click', f'{x} {y}', page, PAGE))
		for i in range(pages or 0):
			steps.append(('key', 'Enter', f'{page} ({i + 2})', later_pages or PAGE))
	steps += [('key', 'Escape', None, None), ('key', 'Escape', None, None)]
	return steps


def menus_and_reports():
	"""The top menus and the ten reports: they show the random world, so they are kept to look at."""
	steps = []
	for key, name in (('g', 'game'), ('o', 'orders'), ('a', 'advisors'), ('w', 'world')):
		steps += [('key', f'Alt+{key}', f'{name} menu', 'random'), ('key', 'Escape', None, None)]
	for number in range(1, 11):
		steps += [('key', f'F{number}', f'F{number}', 'random'), ('key', 'Escape', None, None)]
	return steps


def saved_game():
	"""The saved game in tests/GameSuite/saves (made by OpenCiv1, a city founded and 3 turns played), loaded by both: as
	nothing random happens after that, its screens must match."""
	# the map screen, without the renamed Civilopedia menu (top right) and the blinking 'End of Turn' (left)
	game_screen = [(0, 0, 240, 8), (0, 8, 320, 114), (80, 122, 240, 14), (0, 136, 320, 64)]
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', game_screen), ('key', 'Escape', 'map', game_screen)]
	# F3 and F7 open nothing yet: the map again. F6 (science) adds the research progress on purpose, '(3/10)'
	compare = {3: game_screen, 6: [(0, 0, 320, 24), (0, 33, 320, 167)], 7: game_screen}
	for number in range(1, 11):
		steps += [('key', f'F{number}', f'F{number}', compare.get(number, 'same')), ('key', 'Escape', None, None)]
	# the World menu's Demographics; the Game menu's tax and luxury rates and revolution (the first items, the same in both)
	steps += [('key', 'Alt+w', None, None)] + [('key', 'Down', None, None)] * 4 + [enter('demographics'), ('key', 'Escape', None, None)]
	# (OpenCiv1's menu has Load Game above REVOLUTION!, so that is picked by its letter)
	for keys, name in (([], 'tax rate'), (['Down'], 'luxuries rate'), (['r'], 'revolution')):
		steps += [('key', 'Alt+g', None, None)] + [('key', key, None, None) for key in keys] + [enter(name, game_screen), ('key', 'Escape', None, None)]
	# the city (the dot on the small map below its frame): the map is centred on it
	# the river's colours cycle, as in the original, so the explored squares (176-224, 88-136) depend on the moment
	centred = [(0, 0, 240, 8), (0, 8, 320, 80), (0, 88, 176, 34), (224, 88, 96, 34), (80, 122, 96, 14), (224, 122, 96, 14),
		(0, 136, 320, 64)]
	# the city screen, without the Rename button OpenCiv1 adds, and without its map of the city's squares (127-208,
	# 23-104), whose river colours cycle too
	city = [(0, 0, 320, 23), (0, 23, 127, 167), (209, 23, 111, 167), (127, 105, 82, 85), (0, 190, 230, 10), (274, 190, 46, 10)]
	steps += [('click', '39 49', 'centred on the city', centred), ('click', '200 112', 'city', city), ('key', 'Escape', None, None)]
	return steps


# a spaceship's title and panel, without the line 'Prob. of Success', which the original cuts off at the right edge
# ('Success:' in OpenCiv1, on purpose)
SHIP_PANEL = [(0, 0, 320, 9), (240, 9, 80, 93), (240, 111, 80, 89)]


def spaceship():
	"""The saved game with the human player building a spaceship (CIVIL1: CIVIL0 with the player's bit set in the
	spaceship flags, byte 37234): the World menu's SpaceShips item, the list of nations, and the ship."""
	game_screen = [(0, 0, 240, 8), (0, 8, 320, 114), (80, 122, 240, 14), (0, 136, 320, 64)]
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', game_screen), ('key', 'Escape', 'map', game_screen)]
	steps += [('key', 'Alt+w', 'world menu', game_screen)] + [('key', 'Down', None, None)] * 5
	# the ship: its stars are placed at random, so the title and the panel on the right (see SHIP_PANEL)
	steps += [enter('spaceship nations', game_screen), enter('spaceship', SHIP_PANEL), ('key', 'Escape', None, None)]
	return steps


def retire():
	"""The saved game: the Game menu's Retire (OpenCiv1's menu has more items, so it is reached by its letter), the
	question, and the ending's screens that follow, each with Enter."""
	game_screen = [(0, 0, 240, 8), (0, 8, 320, 114), (80, 122, 240, 14), (0, 136, 320, 64)]
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', game_screen), ('key', 'Escape', 'map', game_screen)]
	# R twice: past REVOLUTION! to Retire (both menus pick the next option starting with the letter typed)
	steps += [('key', 'Alt+g', None, None), ('key', 'r', None, None), ('key', 'r', 'retire chosen', RENAMED), enter('retire asked', game_screen)]
	steps += [('key', 'Down', None, None), enter('ending 1')]
	steps += [enter(f'ending {n}') for n in range(2, 4)]
	# after the Hall of Fame the original shows an advertisement for other games, which OpenCiv1 leaves out
	return steps


def without(regions, holes):
	"""The regions (x, y, width, height) less the holes: row by row, the parts of each row outside every hole."""
	out = []
	for x0, y0, w, h in regions:
		for y in range(y0, y0 + h):
			cuts = sorted((hx, hx + hw) for hx, hy, hw, hh in holes if hy <= y < hy + hh and hx < x0 + w and hx + hw > x0)
			x = x0
			for start, end in cuts:
				if start > x:
					out.append((x, y, start - x, 1))
				x = max(x, end)
			if x < x0 + w:
				out.append((x, y, x0 + w - x, 1))
	return out


def meeting():
	"""The saved game with a Zulu militia two squares east and one south of the player's militia (saves/CIVIL2): the militia steps
	south-east, next to it, and the Zulu leader asks for a meeting; each screen of it, with Enter (the first choice)."""
	game_screen = [(0, 0, 240, 8), (0, 8, 320, 114), (80, 122, 240, 14), (0, 136, 320, 64)]
	# the same without the player's militia, which blinks: on the map (at 192, 104) and on the small map (at 39, 33)
	map_screen = without(game_screen, [(192, 104, 16, 16), (38, 32, 3, 3)])
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', map_screen), ('key', 'Escape', 'map', map_screen)]
	# the save is in the player's turn, so the militia steps south-east onto flat land, next to the Zulu (2 east, 1 south of it), so the meeting
	# comes from the player's move and not from an AI move that random numbers decide: the emissary asks (Yes), the leader greets,
	# offers peace (Down to Accept), and the treaty is signed
	# the leader's face is animated (random), and the greeting's title is one of four, chosen at random
	leader = [(0, 0, 320, 30), (0, 72, 320, 128)]
	greeting = [(0, 0, 320, 30), (0, 72, 320, 68), (0, 162, 320, 38)]
	steps += [('key', 'PageDown', 'emissary', game_screen), enter('greeting', greeting), enter('peace offered', leader),
		('key', 'Down', 'accept chosen', leader), enter('treaty', leader), enter('after the treaty', leader), enter('back on the map', without(game_screen, [(0, 30, 320, 42)]))]   # the leader may still be there, blinking
	return steps


def diplomat():
	"""The saved game with a diplomat north-west of a Zulu city with no palace, and coins (saves/CIVIL3, made by
	suite.py's make-diplomat-save): the diplomat steps in, its choices come, Incite a Revolt is picked, its price, and
	the revolt: "Civil War in ...", the capture of the city and what follows, each with Enter."""
	game_screen = [(0, 0, 240, 8), (0, 8, 320, 114), (80, 122, 240, 14), (0, 136, 320, 64)]
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', 'random'), ('key', 'Escape', 'map', 'random')]
	# the choices' box is wider on purpose (its question is not cut off); a report's box: its frame's corner, the picture
	# and the first letters of the text (the report titles and the price, "52 coins" for "$52", are worded differently
	# on purpose)
	report = [(58, 72, 60, 62)]
	steps += [('key', 'PageDown', 'diplomat choices', 'random')] + [('key', 'Down', None, None)] * 3
	steps += [('key', 'Down', 'incite chosen', 'random'), enter('revolt price', report), ('key', 'Down', 'incite revolt chosen', report)]
	# "Civil War in ...", the capture (how many soldiers march depends on chance), the city's screen as it changes hands
	# (its map's colours cycle), the defence minister's and the domestic advisor's reports
	steps += [enter('civil war', [(100, 32, 92, 56)]), enter('capture', [(0, 0, 320, 70)]), enter('city taken', [(0, 0, 127, 200)]),
		enter('civilization destroyed', report), enter('order restored', report)]
	return steps


def conquest():
	"""The saved game with an armour north-west of a Zulu city that no unit defends (saves/CIVIL4, made by suite.py's
	make-conquest-save): the armour steps in and takes it without a battle; each screen that follows, with Enter."""
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', 'random'), ('key', 'Escape', 'map', 'random')]
	# the capture, the soldiers' march frame by frame, left to end by itself (about 32 seconds; a key would end it at
	# once, at a moment that differs between the games), then the defence minister's report: without the end of its
	# title (worded differently on purpose) and the box's edge, which moves with it, the squares round the city, where
	# the armour blinks, the original's mouse pointer and the renamed Civilopedia menu. Then a new civilization rises in
	# the Zulus' place, where chance puts it, and may ask for a meeting at once: kept to look at
	report = without([(0, 0, 320, 200)], [(190, 72, 66, 64), (200, 24, 60, 52), POINTER, (240, 0, 80, 8)])
	steps += [('animate', 'PageDown', 'capture', [(0, 0, 320, 200)]), ('pause', 50, 'civilization destroyed', report)]
	steps += [enter(f'after the conquest {n}', 'random') for n in range(1, 5)]
	return steps


def from_save(keys, count):
	"""A saved game's scenario, looked at first: loaded, the keys (one picture after each), then Enter COUNT times."""
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', 'random'), ('key', 'Escape', 'map', 'random')]
	steps += [('key', key, f'{key} {n}', 'random') for n, key in enumerate(keys, 1)]
	steps += [enter(f'then {n}', 'random') for n in range(1, count + 1)]
	return steps


def loaded_save():
	"""The steps that load the saved game put in the game's folder, and close the note on the map."""
	return [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), enter('loaded', 'random'), ('key', 'Escape', 'map', 'random')]


def embassy():
	"""The diplomat's save (CIVIL3): the diplomat steps in and establishes an embassy; the intelligence report."""
	return loaded_save() + [('key', 'PageDown', 'diplomat choices', 'random'), enter('intelligence report')]


def investigate():
	"""The diplomat's save (CIVIL3): the diplomat steps in and investigates the city; the city's screen, which the
	original and OpenCiv1 draw the same but for its map's colours, which cycle."""
	return loaded_save() + [('key', 'PageDown', 'diplomat choices', 'random'), ('key', 'Down', 'investigate chosen', 'random'),
		enter('city investigated', [(0, 0, 127, 200), (209, 0, 111, 200)])]


def caravan():
	"""The caravan's save (CIVIL5): a caravan from Envoytown steps into a Zulu city and a trade route is established.
	The goods' worth differs on purpose: the original looks up the home city's continent at (x, x), a bug OpenCiv1
	fixes, and words the line differently ('The goods sold for N coins.'); the first three lines and the frame match."""
	return loaded_save() + [('key', 'PageDown', 'trade route', [(80, 80, 160, 26), (0, 0, 80, 200)])]



def space_arrival():
	"""The saved game whose spaceship arrives when the turn ends (CIVIL6, made by suite.py make-space-save): the armour
	waits (s), the turn ends, and the space victory plays: its animation is kept to look at; the newspaper's story (its
	name, banner, motto and torn edge chosen by chance) and the screens after it must match. The original's
	advertisement at the end is left out on purpose."""
	steps = loaded_save() + ARRIVAL
	# the replay question and the last question are over the map: without the renamed Civilopedia menu and the armour,
	# which blinks (at 224, 32)
	over_map = without([(0, 0, 240, 8), (0, 8, 320, 192)], [(224, 32, 16, 16)])
	steps += [enter('power graph'), enter('replay asked', over_map), enter('score'), enter('hall of fame'), enter('keep playing asked', over_map)]
	return steps


def space_replay():
	"""The space victory's save (CIVIL6), as space_arrival, with the quick replay picked at the question: the
	replay frame by frame (its line of history at the top, every civilization's cities on the map), then the question
	again, which the original asks after a replay too."""
	steps = loaded_save() + ARRIVAL
	over_map = without([(0, 0, 240, 8), (0, 8, 320, 192)], [(224, 32, 16, 16)])
	steps += [enter('power graph'), enter('replay asked', over_map), ('key', 'Down', 'quick replay chosen', over_map),
		# (the replay frame by frame; back at the question, the original shows the map a moment before it builds the menu
		# again (in the same steps as OpenCiv1: the saved screen copied back, then the question): without where the
		# menu goes, the pointer and the renamed Civilopedia menu)
		('animate', 'Enter', 'replay', without([(0, 0, 320, 200)], [(96, 76, 140, 50), (240, 0, 80, 8), POINTER])),
		('pause', 60, 'replay asked again', over_map)]
	return steps


def conqueror():
	"""The saved game in which the human's armour is next to the last rival's only city, which no unit defends (CIVIL17,
	made by suite.py make-conqueror-save, late enough that the rival does not rise again): the armour takes it, the
	world is conquered, and the conqueror's replay shows the civilization the human destroyed (its leader before the
	gallery, SLAM1 and SLAM2)."""
	steps = loaded_save() + [('animate', 'PageDown', 'capture', [(0, 0, 320, 200)]), ('pause', 50, 'civilization destroyed', 'random')]
	# the palace the citizens give: a section and its style (as the original asks), then the newspaper (its name and
	# jokes chosen at random, its heading reworded on purpose)
	steps += [enter('palace given', 'random'), enter('section asked', 'random'), ('key', '4', 'section chosen', 'random'),
		('key', '1', 'palace improved', 'random'), enter('newspaper', 'random')]
	# the civilization destroyed, frame by frame: its leader before the gallery, the caption (its second line without
	# "the": the original copies the nationality over it, a bug OpenCiv1 fixes), the gallery with the leader added;
	# then "The entire world hails" and the screens of the end, as in space_arrival
	over_map = without([(0, 0, 240, 8), (0, 8, 320, 192)], [(224, 32, 16, 16)])
	steps += [('animate', 'Enter', 'civilization destroyed', without([(0, 0, 320, 200)], [(0, 164, 320, 16)])),
		('pause', 3, 'world hails', 'same'), enter('power graph'), enter('replay asked', over_map),
		# the score's last line: "Total Score" in this copy of the original, which has no "Bonus Score" (version 475.05,
		# which OpenCiv1 follows, has both); the rating's border, one of two chosen at random
		enter('score', without([(0, 0, 320, 200)], [(16, 58, 120, 10)])),
		enter('rating', without([(0, 0, 320, 200)], [(0, 0, 320, 8), (0, 192, 320, 8), (0, 0, 8, 200), (312, 0, 8, 200)])),
		enter('hall of fame'), enter('after the game', 'random')]   # (the original's advertisement, left out on purpose)
	return steps


def later_city():
	"""The saved game of a later age (CIVIL24, made by suite.py make-later-city-save): the palace, its parts at each
	level, from the bar under the small map; then the city screen and the view of the city (after Combustion), whose
	houses are laid out by chance, kept to look at."""
	game_screen = [(0, 0, 240, 8), (0, 8, 320, 114), (80, 122, 240, 14), (0, 136, 320, 64)]
	city = [(0, 0, 320, 23), (0, 23, 127, 167), (209, 23, 111, 167), (127, 105, 82, 85), (0, 190, 230, 10), (274, 190, 46, 10)]
	return loaded_save() + [('click', '40 62', 'palace', PALACE), ('key', 'Enter', 'palace left',
		# (the armour blinks, on the map and on the small one)
		without(game_screen, [(224, 40, 16, 16), (36, 24, 12, 10)])),
		# the city's dot on the small map (scrolled to the armour), which centres the map on it (as in the saved game's scenario)
		('click', '39 49', 'centred on the city', 'random'), ('click', '200 112', 'city', city), ('click', '210 110', 'city view', 'random'), ('key', 'Escape', 'city again', city)]


def nuclear():
	"""The saved game with a nuclear missile next to another civilization's city (CIVIL22, made by suite.py
	make-nuclear-save): the missile strikes, frame by frame, to the newspaper that follows (the menu bar's title, and the
	paper's name, banner, motto and torn edge, chosen by chance, left out), and the screens after it."""
	return loaded_save() + [('animate', NUCLEAR_STEP, 'missile strikes', NEWSPAPER), ('pause', 5, 'after the attack', 'random')] + \
		[enter(f'after the attack {n}', 'random') for n in range(1, 4)]


def rival_space():
	"""The saved game in which another civilization's spaceship arrives when the turn ends (CIVIL23, made by suite.py
	make-rival-space-save): the armour waits, the turn ends, and the game is lost: as the space victory (CIVIL6), the
	arrival's animation kept to look at, the newspaper and the screens after it compared (the original's advertisement
	left out)."""
	steps = loaded_save() + ARRIVAL
	over_map = without([(0, 0, 240, 8), (0, 8, 320, 192)], [(224, 32, 16, 16)])
	return steps + [enter('power graph'), enter('replay asked', over_map), enter('score'), enter('hall of fame'),
		enter('keep playing asked', over_map)]


NUCLEAR_STEP = 'PageDown'      # (the step into the city, as make-nuclear-save prints it)


def defeat():
	"""The saved game in which the human has no city and no unit left (CIVIL7, made by suite.py make-defeat-save): the
	game is lost as soon as it is loaded. The ruins' animation takes no key; then both games end (the original back at
	the DOS prompt, at the top left). The ruins without their caption, whose lines come at their own pace, and the
	screen after the end must match."""
	steps = [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same')]
	steps += [enter(None)]                       # the saved game is picked: it loads and is lost at once
	steps += [('pause', 15, 'ruins', [(0, 24, 320, 176)])]
	steps += [('pause', 15, f'after the ruins {n}', [(0, 16, 320, 184), (24, 0, 296, 16)]) for n in range(1, 8)]
	return steps


# the palace screen: its question box and the palace (the original's mouse pointer is left out of the comparison)
# the section's styles to choose from: OpenCiv1's palace rewrite draws that box taller and titles it differently on
# purpose, so only the palace below it is compared
# the original's mouse pointer rests on the palace's roof
POINTER = (160, 100, 27, 33)
PALACE = without([(0, 0, 320, 200)], [POINTER])
# a newspaper: without its name, banner and motto, and its torn edge, which are chosen by chance, and the menu bar's
# renamed Civilopedia
NEWSPAPER = without([(0, 0, 320, 200)], [(0, 0, 320, 28), (0, 98, 320, 12), POINTER])
# the armour waits (s), the turn ends and the spaceship arrives: the animation plays to its last screen, the annals, in both
# games (a key pressed earlier would end it in the one and not in the other)
ARRIVAL = [('key', 's', None, None), ('pause', 25, 'annals', 'random'), ('key', 'Space', 'newspaper', NEWSPAPER)]
CHOOSER = without([(0, 116, 320, 84)], [POINTER])
PALACE_STEPS = [enter('gift', PALACE), enter('section asked', PALACE), ('key', '4', 'section chosen', CHOOSER)] + \
	[enter(f'after the palace {n}', 'random') for n in range(1, 4)]


def wonder():
	"""The saved game whose city finishes the Pyramids when the turn ends (CIVIL8, made by suite.py make-wonder-save):
	the armour waits, the turn ends, the wonder is built (its picture's caption, then the city's screen, without the
	Rename button OpenCiv1 adds, the city's map, whose colours cycle, and the Change button, which blinks), and the
	citizens give a palace section."""
	city = without([(0, 0, 320, 23), (0, 23, 127, 167), (209, 23, 111, 167), (127, 105, 82, 85), (0, 190, 230, 10), (274, 190, 46, 10)],
		[(231, 106, 32, 8)])
	return loaded_save() + [('key', 's', 'wonder built', [(80, 8, 156, 34)]), ('key', 'Space', 'city', city),
		enter('end of turn', 'random')] + PALACE_STEPS


def palace():
	"""The saved game whose city has 12 citizens (CIVIL9, made by suite.py make-palace-save): when the turn ends the
	citizens give a palace section (in both games), and one is chosen."""
	return loaded_save() + [('key', 's', 'armour waits', 'random'), ('key', 'Space', 'gift', PALACE), enter('section asked', PALACE),
		('key', '4', 'section chosen', CHOOSER)] + [enter(f'after the palace {n}', 'random') for n in range(1, 4)]


def disorder():
	"""The saved game whose city has 8 citizens working, none entertaining (CIVIL12, made by suite.py
	make-disorder-save): the armour waits, the turn ends and the city falls into disorder: the caption and the rioters,
	frame by frame, left to end by themselves; what follows kept to look at. The city's houses are laid out by chance
	(OpenCiv1's own random numbers, the same for a city each time, as the original's are), so only the caption and the
	ground below the houses, where the rioters walk, are compared."""
	riot = [(80, 8, 160, 36), (0, 160, 320, 40)]
	# the citizens give a palace section first: it is chosen and built (its type, 1)
	return loaded_save() + [('key', 's', 'armour waits', 'random'), ('key', 'Space', 'gift', PALACE), enter('section asked', PALACE),
		('key', '4', 'section chosen', CHOOSER), ('key', '1', 'type chosen', 'random'),
		('animate', 'Enter', 'disorder', riot), ('pause', 30, 'after the disorder', 'random')]


def celebration():
	"""The saved game whose city has 2 happy citizens of 4, none unhappy (CIVIL13, made by suite.py
	make-celebration-save): the armour waits, the turn ends and the city celebrates 'We love the leader' day: the caption
	and the celebrating citizens, frame by frame, left to end by themselves (the houses, laid out by chance, left out, as
	in the disorder); what follows kept to look at."""
	party = [(80, 8, 160, 36), (0, 160, 320, 40)]
	# the citizens give a palace section first, as in the disorder
	return loaded_save() + [('key', 's', 'armour waits', 'random'), ('key', 'Space', 'gift', PALACE), enter('section asked', PALACE),
		('key', '4', 'section chosen', CHOOSER), ('key', '1', 'type chosen', 'random'),
		('animate', 'Enter', 'celebration', party), ('pause', 30, 'after the celebration', 'random')]


def move():
	"""The armour of the wonder's save (CIVIL8) moves a square south, beside the city: the map, frame by frame,
	without the renamed Civilopedia menu."""
	return loaded_save() + [('animate', 'Down', 'armour moves', [(0, 0, 240, 8), (0, 8, 320, 192)])]


def discovery():
	"""The saved game in which the human knows Electricity and all but has Theory of Gravity (CIVIL15, made by
	suite.py make-discovery-save): the armour waits, which ends the turn, and the scientists announce the discovery (after
	Electricity, the later scientists' picture); then the advance's page, without its frame (one of two, by chance) and
	its renamed subtitle and its title (moved a little to the right on purpose: it keeps clear of the picture); what
	follows kept to look at."""
	page = without([(8, 8, 304, 184)], [(100, 14, 212, 30)])
	return loaded_save() + [('key', 's', 'discovery', without([(0, 0, 320, 200)], [POINTER])), ('key', 'Space', 'advance page', page),
		enter('after the discovery 1', 'random'), enter('after the discovery 2', 'random')]


def spaceship_part():
	"""The saved game in which the human's city is about to build an SS Structural (CIVIL16, made by suite.py
	make-spaceship-save): the armour waits, which ends the turn; the news, then the spaceship's screen (which drops the
	keys pressed while it is drawn: a pause first)."""
	return loaded_save() + [('key', 's', 'news', 'random'), ('key', 'Space', None, None), ('pause', 3, 'spaceship 1', SHIP_PANEL),
		enter('spaceship 2', SHIP_PANEL), enter('spaceship 3', 'random')]


def ship():
	"""The saved game with a trireme on the water near the human's city (CIVIL14, made by suite.py make-ship-save):
	it sails a square south: the map, frame by frame, without the renamed Civilopedia menu; the map after it, without
	the trireme's square and its dot on the world map, which blink in their own time (it has moves left)."""
	sea = [(0, 0, 240, 8), (0, 8, 320, 192)]
	return loaded_save() + [('animate', 'Down', 'trireme sails', sea),
		('pause', 3, 'after sailing', without(sea, [POINTER, (192, 120, 16, 16), (36, 32, 8, 6)]))]


def battle(outcome=1):
	"""The saved game with a barbarian legion south of the armour (CIVIL11, made by suite.py make-battle-save): the
	armour attacks and wins (OpenCiv1 by a test command, the original by its patched CIV.EXE, see PATCHES): the battle
	frame by frame, then the map, without the armour's square, which blinks, and the original's mouse pointer."""
	return loaded_save() + [('desktop-command', f'battle {outcome}', None, None),
		# (without the end of turn's square, bottom left, which blinks in its own time once the armour is lost)
		('animate', 'Down', 'armour attacks', without([(0, 0, 240, 8), (0, 8, 320, 192)], [(0, 190, 10, 10)])), ('pause', 3, 'after the battle',
			without([(0, 0, 240, 8), (0, 8, 320, 192)], [(206, 24, 52, 48), POINTER, (30, 16, 16, 16), (0, 190, 10, 10)]))]


def disaster():
	"""The saved game of turn 60 whose second city, Outpost (city 6), has 8 citizens and no granary (CIVIL10, made by
	suite.py make-disaster-save): when the turn ends, the disaster draw picks that city and a famine (OpenCiv1 by a test
	command, the original by its patched CIV.EXE, see PATCHES), then the citizens give a palace section."""
	# the domestic advisor's famine report, without the end of its title ("Domestic Advisor reports:", reworded on
	# purpose) and the box's right edge, 5 pixels further out for that longer title, and the renamed Civilopedia menu
	famine = without([(0, 0, 320, 200)], [(196, 72, 60, 64), (240, 0, 80, 9)])
	return loaded_save() + [('key', 'F9', 'score', 'same'), ('key', 'Escape', None, None), ('key', 'F1', 'cities', 'same'),
		('key', 'Escape', None, None), ('desktop-command', 'citydisaster 4 6', None, None), enter('famine', famine)] + \
		PALACE_STEPS


def city_tabs():
	"""The later city's screen (CIVIL24): its Happy and Map pages, what it can build (Change) and the price (Buy);
	these two boxes are worded differently on purpose ('is 13 coins'), so they are kept to look at."""
	city = [(0, 0, 320, 23), (0, 23, 127, 167), (209, 23, 111, 167), (127, 105, 82, 85), (0, 190, 230, 10), (274, 190, 46, 10)]
	return loaded_save() + [('click', '39 49', 'centred on the city', 'random'), ('click', '200 112', 'city', city),
		('click', '145 110', 'happy page', city), ('click', '177 110', 'map page', city), ('click', '112 110', 'info page', city),
		('click', '246 110', 'change production', RENAMED), ('key', 'Escape', 'city again', city),
		('click', '302 110', 'buy', RENAMED), ('key', 'Escape', 'city after buy', city)]


def game_menu():
	"""The saved game (CIVIL0): a revolution carried out: the question, then the newspaper (its name, banner and
	motto are chosen by chance, and 'govt.' is written out on purpose) and the map after it, kept to look at."""
	game_screen = [(0, 0, 240, 8), (0, 8, 320, 114), (80, 122, 240, 14), (0, 136, 320, 64)]
	steps = loaded_save() + [('key', 'Alt+g', None, None), ('key', 'r', None, None), enter('revolution asked', game_screen),
		('key', 'Down', 'revolution chosen', game_screen), enter('newspaper', 'random'), enter('after the newspaper', 'random')]
	return steps


# scenarios that start from a saved game of tests/GameSuite/saves, put in both games' folders as CIVIL0
SAVES = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'saves')
FROM_SAVE = {'saved-game': 'CIVIL0', 'load-list': 'CIVIL0', 'spaceship': 'CIVIL1', 'retire': 'CIVIL0', 'meeting': 'CIVIL2', 'diplomat': 'CIVIL3', 'conquest': 'CIVIL4', 'embassy': 'CIVIL3', 'investigate': 'CIVIL3',
	'caravan': 'CIVIL5', 'space-arrival': 'CIVIL6', 'defeat': 'CIVIL7', 'wonder': 'CIVIL8', 'palace': 'CIVIL9', 'disaster': 'CIVIL10', 'move': 'CIVIL8',
	'battle': 'CIVIL11', 'battle-lost': 'CIVIL11', 'disorder': 'CIVIL12', 'celebration': 'CIVIL13', 'ship': 'CIVIL14', 'discovery': 'CIVIL15', 'spaceship-part': 'CIVIL16',
	'space-replay': 'CIVIL6', 'conqueror': 'CIVIL17', 'later-disorder': 'CIVIL18', 'later-celebration': 'CIVIL19',
	'conquest-gunpowder': 'CIVIL20', 'conquest-automobile': 'CIVIL21', 'nuclear': 'CIVIL22', 'rival-space': 'CIVIL23',
	'later-city': 'CIVIL24', 'city-tabs': 'CIVIL24', 'game-menu': 'CIVIL0'}

SCENARIOS = {
	'menus-and-reports': START + menus_and_reports(),
	'start': START,
	'civilopedia-advances': START + civilopedia(1, (30, 194, 'Fusion Power'), 1),
	# a unit's facts are worded differently on purpose ("Required technology:", "shields", "Moves")
	'civilopedia-units': START + civilopedia(3, (30, 159, 'Nuclear'), 1, [(8, 8, 304, 25), (8, 45, 304, 70)]),
	'civilopedia-improvements': START + civilopedia(2, (30, 19, 'Apollo Program'), 1),
	'civilopedia-terrain': START + civilopedia(4, (30, 19, 'first terrain'), 1, LIST),     # Enter goes back to the list
	'civilopedia-concepts': START + civilopedia(5, (30, 19, 'first concept'), 1),
	# the saved game in the original's folder, listed by both (the original first asks for the drive: OpenCiv1 has none)
	'saved-game': saved_game(),
	'spaceship': spaceship(),
	'retire': retire(),
	'meeting': meeting(),
	'diplomat': diplomat(),
	'conquest': conquest(),
	'embassy': embassy(),
	'investigate': investigate(),
	'caravan': caravan(),
	'space-arrival': space_arrival(),
	'defeat': defeat(),
	'wonder': wonder(),
	'palace': palace(),
	'disaster': disaster(),
	'move': move(),
	'battle': battle(),
	'disorder': disorder(),
	'celebration': celebration(),
	'ship': ship(),
	'discovery': discovery(),
	'spaceship-part': spaceship_part(),
	'space-replay': space_replay(), 'conqueror': conqueror(),
	# a later age, chosen by what the player knows: the same screens with other pictures (see suite.py's makers)
	'later-disorder': disorder(), 'later-celebration': celebration(), 'conquest-gunpowder': conquest(),
	'conquest-automobile': conquest(), 'nuclear': nuclear(), 'rival-space': rival_space(), 'later-city': later_city(),
	'city-tabs': city_tabs(), 'game-menu': game_menu(),
	# the same attack lost: the armour is destroyed
	'battle-lost': battle(0),
	'load-list': [('still', None, 'title', [(96, 136, 130, 56)]), ('key', 'Down', None, None), enter(None),
		('original-key', 'Enter', 'load list', 'same'), ('key', 'Escape', None, None)],
}


class Original:
	def __init__(self, data, work):
		self.game = dosbox.OriginalGame(data, work)

	def open(self):
		self.game.open()
		# the setup questions (graphics, sound, mouse): the first answer each time
		time.sleep(3)
		for _ in range(3):
			self.game.key('1')
			time.sleep(1)
		# OpenCiv1 opens at the title menu: the original's opening credits are skipped with a key, as a player can
		# (any key but N, C, E or L, which would also pick a title menu item)
		time.sleep(4)
		self.game.key('Escape')
		self.park()
		self.wait_for_menu()
		self.still(2.0, 60)

	def wait_for_menu(self, limit=90):
		"""Waits until the title menu shows (its box is bright, the screen behind it black): on a busy machine the original
		is slow, and a key pressed before the menu is lost. Escape again if the opening credits still run."""
		end, escaped = time.time() + limit, time.time()
		while time.time() < end:
			screen = self.game.screen()
			if screen and len(screen) >= 320 * 200 * 3:
				total = 0
				for y in range(140, 188, 4):
					for x in range(100, 220, 4):
						i = (y * 320 + x) * 3
						total += screen[i] + screen[i + 1] + screen[i + 2]
				if total / (12 * 30 * 3) > 90:
					return
			if time.time() - escaped > 20:
				self.game.key('Escape')
				escaped = time.time()
			time.sleep(0.5)

	def park(self):
		# the original draws its mouse pointer into the screen: kept in the bottom right corner, left out of comparisons
		self.game.move(319, 199)

	def still(self, quiet=1.2, limit=10):
		last, since, end = None, time.time(), time.time() + limit
		while time.time() < end:
			now = self.game.screen()
			if now != last:
				last, since = now, time.time()
			elif time.time() - since >= quiet:
				return
			time.sleep(0.2)

	def capture(self, key, seconds):
		"""Presses KEY and records the screens the original shows for SECONDS after: each that differs from the one
		before, in order (as fast as the X server gives them, so a frame shown very briefly may be missed)."""
		import numpy
		frames, last, self.shown = [], None, []
		pressed = time.time()
		self.game.press(key)
		held = True
		while time.time() < pressed + seconds:
			width, height, stride, data = self.game.raw()
			pixels = numpy.frombuffer(data, numpy.uint8)[:stride * height].reshape(height, stride // 4, 4)
			rgb = pixels[:dosbox.HEIGHT * dosbox.SCALE:dosbox.SCALE, :dosbox.WIDTH * dosbox.SCALE:dosbox.SCALE, 2::-1].tobytes()
			if rgb != last:
				frames.append(rgb)
				self.shown.append(time.time())
				last = rgb
			if held and time.time() > pressed + 0.08:
				self.game.release(key)
				held = False
		if held:
			self.game.release(key)
		return frames

	def act(self, verb, argument):
		if verb == 'key':
			self.game.key(argument)
		elif verb == 'click':
			x, y = map(int, argument.split())
			self.game.click(x, y)
		self.still()
		self.park()           # the game moves the pointer itself too (into a menu it opens)
		self.still(0.6)

	def screen(self):
		return self.game.screen()

	def close(self):
		self.game.close()


class Desktop:
	def __init__(self, out, data, runner):
		# a copy of the game folder, as the original gets: OpenCiv1 keeps its saved games there, as the original does
		copy = os.path.join(out, 'desktop-data')
		if os.path.exists(copy):
			shutil.rmtree(copy)
		shutil.copytree(data, copy)
		self.data = copy
		self.game = suite.DesktopGame(out, 'desktop', None, runner, data=copy)

	def open(self):
		self.game.launch()
		self.game.wait('the title menu', lambda s: 'Start a New Game' in s.get('menu', ''), suite.LOAD_LIMIT)
		self.game.settle()

	def act(self, verb, argument):
		if verb == 'key':
			# OpenCiv1 opens the Civilopedia with Alt+E (its menu is renamed "Encyclop."), the original with Alt+C
			self.game.press({'Down': 'ArrowDown', 'Up': 'ArrowUp', 'Left': 'ArrowLeft', 'Right': 'ArrowRight', 'Alt+c': 'Alt+e'}.get(argument, argument))
		elif verb == 'click':
			self.game.command(f'click {argument}')
		self.game.settle(quiet=0.6)

	def screen(self):
		return self.game.screen()

	def record(self, key):
		"""Presses KEY and gives every screen OpenCiv1 shows while it plays the animation that follows (the game records
		each screen it shows as it waits between frames, see TestProbe.RecordFrame)."""
		self.game.command('record start live')      # the water's colours cycle as the original's do
		start = time.time()
		self.act('key', key)
		# a little longer than the original is watched (an animation cut off there must have its last frame here too;
		# frames of ours past the original's are not counted): an animation that looks for a key between its frames
		# (the soldiers' march) seems to wait for the player before it ends
		time.sleep(max(0, ANIMATION_SECONDS + 1 - (time.time() - start)))
		self.game.command('record stop')
		path = os.path.join(self.data, 'frames.rgb')
		count = int(self.game.command(f'record save {path}'))
		size = 320 * 200 * 3
		with open(path, 'rb') as f:
			data = f.read()
		frames = [data[i * size:(i + 1) * size] for i in range(count)]
		# the screen the animation ends on, if it then waits for a key (a report, recorded only as the game waits between
		# frames)
		last = self.screen()
		return frames + [last] if not frames or frames[-1] != last else frames

	def close(self):
		self.game.close()


# how long the original is watched after an animation's key
ANIMATION_SECONDS = 6
# a screen of the original's shown for less than this was caught while the game drew it (a capture takes about 15 ms)
MID_REDRAW = 0.03


def match_frames(originals, ours, regions):
	"""Pairs each frame of the original with the one of ours it is nearest to, in order (ours may show frames the
	original's capture missed, never the other way round); a frame with no match ahead, as a blinking unit's that goes on
	longer in the original's capture, with the nearest of all."""
	import numpy
	mask = numpy.zeros((200, 320), bool)
	for x0, y0, w, h in ([(0, 0, 320, 200)] if regions == 'same' else regions):
		mask[y0:y0 + h, x0:x0 + w] = True
	ours_arrays = [numpy.frombuffer(f, numpy.uint8).reshape(200, 320, 3).astype(int) for f in ours]
	# the original's screens before it took the key (a unit blinking at any phase; ours start with the key) are left
	# out: from the first that matches one of ours
	# (the original's mouse pointer and the water's cycling colours left out, as differences() does)
	steady = mask.copy()
	steady[101:116, 160:174] = steady[184:200, 300:320] = False

	def count(frame, b):
		a = numpy.frombuffer(frame, numpy.uint8).reshape(200, 320, 3).astype(int)
		water = ((a[:, :, 2] > a[:, :, 0] + 50) & (a[:, :, 2] > a[:, :, 1] + 50) & (b[:, :, 2] > b[:, :, 0] + 50) & (b[:, :, 2] > b[:, :, 1] + 50))
		return int(((numpy.abs(a - b).max(axis=2) > COLOUR_TOLERANCE) & steady & ~water).sum())
	# the first that matches one of ours after the first (the screen when the key was taken, which a blinking unit
	# shows again and again before), with the one before it if that is our first
	first = next((n for n, frame in enumerate(originals) if any(count(frame, b) == 0 for b in ours_arrays[1:])), 0)
	if first > 0 and count(originals[first - 1], ours_arrays[0]) == 0:
		first -= 1
	pairs, start = [None] * first, 0
	for frame in originals[first:]:
		a = numpy.frombuffer(frame, numpy.uint8).reshape(200, 320, 3).astype(int)
		counts = [int(((numpy.abs(a - b).max(axis=2) > COLOUR_TOLERANCE) & mask).sum()) for b in ours_arrays]
		best = start + counts[start:].index(min(counts[start:]))
		if counts[best] > 0 and min(counts) < counts[best]:
			best = counts.index(min(counts))
		pairs.append((frame, ours[best], best))
		start = best
	return pairs


def same_pixel(a, b, i):
	j = i * 3
	return max(abs(a[j] - b[j]), abs(a[j + 1] - b[j + 1]), abs(a[j + 2] - b[j + 2])) <= COLOUR_TOLERANCE


def differences(a, b, compare):
	"""The pixels that differ (as a set of indexes) where the step compares."""
	if compare == 'same':
		regions = [(0, 0, 320, 200)]
	else:
		regions = compare
	differ = set()
	# the original's mouse pointer: parked in the corner, but on some screens it stays where the game put it
	pointers = ((range(300, 320), range(184, 200)), (range(160, 174), range(101, 116)))
	for x0, y0, w, h in regions:
		for y in range(y0, min(200, y0 + h)):
			for x in range(x0, min(320, x0 + w)):
				if any(x in xs and y in ys for xs, ys in pointers):
					continue
				i = y * 320 + x
				j = i * 3
				if max(abs(a[j] - b[j]), abs(a[j + 1] - b[j + 1]), abs(a[j + 2] - b[j + 2])) > COLOUR_TOLERANCE and not (water(a, j) and water(b, j)):
					differ.add(i)
	return differ - pointer_pixels(a, differ)


def water(rgb, j):
	"""A blue of the water: the original cycles the water's colours (rivers and sea) as time passes, so two such blues
	may differ only because the pictures were taken at different moments."""
	return rgb[j + 2] > rgb[j] + 50 and rgb[j + 2] > rgb[j + 1] + 50


def pointer_pixels(original, differ):
	"""The differences that are only the original's mouse pointer (a small torch, red and yellow): the game moves it
	into the menus it opens, and our game does not draw one into the screen."""
	left, found = set(differ), set()
	while left:
		start = left.pop()
		patch, todo = {start}, [start]
		while todo:
			i = todo.pop()
			x, y = i % 320, i // 320
			for n in (i - 1 if x > 0 else -1, i + 1 if x < 319 else -1, i - 320, i + 320):
				if n in left:
					left.discard(n)
					patch.add(n)
					todo.append(n)
		xs, ys = [i % 320 for i in patch], [i // 320 for i in patch]
		colours = {tuple(original[i * 3:i * 3 + 3]) for i in patch}
		if max(xs) - min(xs) < 12 and max(ys) - min(ys) < 14 and (170, 0, 0) in colours:
			found |= patch
	return found


def run(name, steps, out, data, runner):
	original, desktop = Original(data, os.path.join(out, f'{name}-dosbox')), Desktop(out, data, runner)
	rows, failed = [], False
	os.makedirs(os.path.join(out, f'{name}-dosbox'), exist_ok=True)
	try:
		original.open()
		desktop.open()
		for number, (verb, argument, label, compare) in enumerate(steps, 1):
			if verb == 'original-key':
				original.act('key', argument)
			elif verb == 'desktop-command':
				# a test command to OpenCiv1 only (the original gets the same from its patched CIV.EXE, see PATCHES)
				desktop.game.command(argument)
			elif verb == 'animate':
				# an animation, frame by frame: each screen the original shows, against the one of ours it matches
				originals = original.capture(argument, ANIMATION_SECONDS)
				shown = original.shown + [time.time()]
				ours = desktop.record(argument)
				pairs = match_frames(originals, ours, compare)
				print(f'  {label}: the original showed {len(originals)} frames, OpenCiv1 {len(ours)}', flush=True)
				for k, pair in enumerate(pairs, 1):
					if pair is None:
						continue             # before the original took the key
					a, b, matched = pair
					files = {}
					for side, rgb in (('original', a), ('desktop', b)):
						files[side] = f'{name}-{number:02d}-{k:03d}-{side}.png'
						suite.write_png(os.path.join(out, files[side]), 320, 200, rgb)
					# the original caught halfway through a redraw (DOSBox draws slowly enough to be seen at it, as the map
					# redrawn before the panel): a pixel as in one of our frames just before or after the one matched
					differ = {i for i in differences(a, b, compare)
						if not any(same_pixel(a, ours[n], i) for n in range(max(0, matched - 3), min(len(ours), matched + 4)))}
					# a screen the original showed only for a moment (one capture) was caught while it drew: kept to look
					# at, not counted (a frame of an animation stays up at least while the game waits)
					passing = shown[k] - shown[k - 1] < MID_REDRAW
					bad = len(differ) > 0 and not passing
					failed = failed or bad
					rows.append((f'{label}, frame {k} (ours {matched + 1})' + (', caught mid-redraw' if differ and passing else ''),
						len(differ), not (differ and passing), bad, files))
					if differ:
						print(f'  {label}, frame {k} (ours {matched + 1}): {len(differ)} pixels differ' +
							(f' (shown {1000 * (shown[k] - shown[k - 1]):.0f} ms: caught mid-redraw, not counted)' if passing else ''), flush=True)
				continue
			elif verb == 'pause':
				# an animation that takes no key: both games play on for ARGUMENT seconds
				time.sleep(argument)
			elif verb != 'still':
				original.act(verb, argument)
				desktop.act(verb, argument)
			if not label:
				continue
			a, b = original.screen(), desktop.screen()
			files = {}
			for side, rgb in (('original', a), ('desktop', b)):
				files[side] = f'{name}-{number:02d}-{side}.png'
				suite.write_png(os.path.join(out, files[side]), 320, 200, rgb)
			counted = compare not in ('random', RENAMED)
			differ = differences(a, b, 'same' if not counted else compare)
			if differ:
				marked = bytearray(b)
				for i in range(320 * 200):
					j = i * 3
					marked[j:j + 3] = b'\xff\x00\xff' if i in differ else bytes(v // 3 for v in b[j:j + 3])
				files['difference'] = f'{name}-{number:02d}-difference.png'
				suite.write_png(os.path.join(out, files['difference']), 320, 200, bytes(marked))
			bad = counted and len(differ) > 0
			failed = failed or bad
			rows.append((label, len(differ), counted, bad, files))
			print(f'  {label}: {len(differ)} pixels differ' + ('' if counted else f' ({compare}, not counted)'), flush=True)
	except Exception as error:      # noqa: BLE001 - the report says what went wrong
		rows.append((f'stopped: {error}', 0, True, True, {}))
		failed = True
	finally:
		desktop.close()
		original.close()
	return not failed, rows


def report(out, results):
	parts = ['<!DOCTYPE html><meta charset="utf-8"><title>OpenCiv1 and the original</title>',
		'<style>body{font:14px sans-serif;background:#222;color:#ddd}img{width:640px;image-rendering:pixelated;margin:2px}'
		'.bad{color:#f66}.good{color:#6c6}td{vertical-align:top;padding:4px}</style>',
		'<h1>OpenCiv1 (desktop, original files) and the original game</h1>',
		'<p>Left: the original (DOSBox-X). Middle: OpenCiv1. Right: the pixels that differ, in magenta. Local only: '
		'the original\'s screens are not ours to share.</p>']
	for name, (passed, rows) in results.items():
		parts.append(f'<h2 class="{"good" if passed else "bad"}">{html.escape(name)}: {"same" if passed else "differs"}</h2><table>')
		for label, count, counted, bad, files in rows:
			state = 'not counted' if not counted else ('differs' if bad else 'same')
			cells = ''.join(f'<td><img src="{html.escape(files[k])}"></td>' for k in ('original', 'desktop', 'difference') if k in files)
			parts.append(f'<tr><td class="{"bad" if bad else "good"}">{html.escape(label)}<br>{count} pixels<br>{state}</td>{cells}</tr>')
		parts.append('</table>')
	with open(os.path.join(out, 'index.html'), 'w') as f:
		f.write('\n'.join(parts))


def random_draw(offset, limit, value):
	"""A patch of CIV.EXE's random(LIMIT) at OFFSET (mov ax, LIMIT; push ax; call far random): the value is VALUE. The far
	call's segment word, which the loader relocates, is jumped over."""
	return (offset, bytes([0xb8, limit, 0x00, 0x50, 0x9a, 0x5b, 0x00, 0xde, 0x1d]), bytes([0xb8, value, 0x00, 0x50, 0xeb, 0x03]))


# Patches to the copy of CIV.EXE a scenario plays, so that its random draws come out as OpenCiv1's test commands make them.
# The end of turn's disaster draw (after turn 50): random(128) picks a city (CIV.EXE 0x262d; it is drawn into the loop's
# counter, so a city above 1 ends the draws), random(10) the disaster (0x46fb2). The copy is in the scenario's work
# folder only.
# The battle's draws (CIV.EXE 0x1a493): the attacker wins if random(attack) is above random(defence); the original draws
# the defence first. Both are made to draw as OpenCiv1's 'battle 1' does: defence 0, attack 1 (each push and far call
# replaced by mov ax, VALUE; push ax and a jump over the relocated segment word). The winner's random(2) for a veteran
# (0x1ac6f the attacker's, 0x1acb8 the defender's) draws 0: no veteran.
def battle_draws(defence, attack):
	return (0x1a493, bytes.fromhex('ff76e69a5b00de1d83c402ff76f08bf09a5b00de1d'),
		bytes([0xb8, defence, 0, 0x50, 0xeb, 0x02]) + bytes.fromhex('de1d83c402') + bytes([0x8b, 0xf0, 0xb8, attack, 0, 0x50, 0xeb, 0x02]))


# the attacker wins (as 'battle 1'), loses (as 'battle 0')
BATTLE, BATTLE_LOST = battle_draws(0, 1), battle_draws(1, 0)
NO_VETERAN = [random_draw(0x1ac6f, 2, 0), random_draw(0x1acb8, 2, 0)]
PATCHES = {
	'disaster': [random_draw(0x262d, 128, 6), random_draw(0x46fb2, 10, 4)],
	'battle': [BATTLE] + NO_VETERAN,
	'battle-lost': [BATTLE_LOST] + NO_VETERAN,
}


def patch(exe, patches):
	if not patches:
		return
	with open(exe, 'rb') as f:
		code = bytearray(f.read())
	for offset, before, after in patches:
		if bytes(code[offset:offset + len(before)]) != before:
			raise SystemExit(f'{exe}: not the CIV.EXE these patches are for (at {offset:#x})')
		code[offset:offset + len(after)] = after
	with open(exe, 'wb') as f:
		f.write(code)


def main():
	args = sys.argv[1:]
	if len(args) < 2:
		print(__doc__)
		sys.exit(2)
	out, data = os.path.abspath(args[0]), os.path.abspath(os.path.expanduser(args[1]))
	only = args[args.index('--only') + 1].split(',') if '--only' in args else list(SCENARIOS)
	os.makedirs(out, exist_ok=True)
	runner = suite.RUNNER
	results = {}
	for name in only:
		print(name, flush=True)
		started = time.time()
		folder = data
		if name in FROM_SAVE:
			# a copy of the game folder with the saved game in it (the original's own CIVIL0, if any, is left alone)
			folder = os.path.join(out, f'{name}-data')
			if os.path.exists(folder):
				shutil.rmtree(folder)
			shutil.copytree(data, folder)
			for extension in ('SVE', 'MAP'):
				shutil.copy(os.path.join(SAVES, f'{FROM_SAVE[name]}.{extension}'), os.path.join(folder, f'CIVIL0.{extension}'))
			patch(os.path.join(folder, 'CIV.EXE'), PATCHES.get(name, []))
		results[name] = run(name, SCENARIOS[name], out, folder, runner)
		print(f'{"SAME" if results[name][0] else "DIFFERS"} {name} ({time.time() - started:.0f} s)', flush=True)
		report(out, results)
	same = sum(1 for passed, _ in results.values() if passed)
	print(f'{same} of {len(results)} the same; report: {os.path.join(out, "index.html")}')
	sys.exit(0 if same == len(results) else 1)


if __name__ == '__main__':
	main()
