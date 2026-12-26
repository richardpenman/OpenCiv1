#!/usr/bin/env python3
"""fix-runtime.py IN.wasm SYMBOLS OUT.wasm

Repairs two deadlocks in the Emscripten 3.1.56 thread library inside .NET 10's prebuilt runtime with threads, which now and
then froze the page while the game started. (It can't be built again with the fixes: linking it fails, dotnet/runtime#136964.)

1. do_proxy (sends work to a thread) holds the lock of the queue of such work while it takes memory for a new thread's part of
   it. When another thread is taking memory at that moment, the page's thread runs its queued work while it waits, and for
   that it waits for the lock it holds itself. emscripten_proxy_execute_queue has a guard against running inside itself; here
   do_proxy sets it too. (Emscripten now takes the memory outside the lock.)
2. emscripten_proxy_finish unlocks, then signals. The waiting thread can go on after the unlock and use that memory for
   something else, and the signal then waits for ever. Here it signals, then unlocks, as Emscripten does now
   (emscripten-core/emscripten#26582).

A runtime where the code is not as expected is copied as it is, with a warning.
"""
import sys


class Unexpected(Exception):
	pass


def read_leb(data, i):
	value = shift = 0
	while True:
		byte = data[i]
		i += 1
		value |= (byte & 0x7f) << shift
		shift += 7
		if byte < 0x80:
			return value, i


def leb(value):
	out = bytearray()
	while True:
		byte = value & 0x7f
		value >>= 7
		if not value:
			out.append(byte)
			return bytes(out)
		out.append(byte | 0x80)


def sections(data):
	i = 8
	while i < len(data):
		size, start = read_leb(data, i + 1)
		yield data[i], data[start:start + size]
		i = start + size


def fix(data, symbols):
	numbers = {}
	for line in symbols.splitlines():
		number, _, name = line.partition(':')
		numbers.setdefault(name, []).append(int(number))

	def number_of(name):
		if len(numbers.get(name, [])) != 1:
			raise Unexpected(f'no single {name}')
		return numbers[name][0]

	parts = list(sections(data))
	content = dict((kind, body) for kind, body in parts if kind)

	# the functions' types, and their code
	count, i = read_leb(content[3], 0)
	types = []
	for _ in range(count):
		value, i = read_leb(content[3], i)
		types.append(value)
	code_count, i = read_leb(content[10], 0)
	bodies = []
	for _ in range(code_count):
		size, i = read_leb(content[10], i)
		bodies.append(content[10][i:i + size])
		i += size
	# the symbols count the imported functions as well
	imported = max(max(n) for n in numbers.values()) + 1 - count
	if imported < 0 or code_count != count:
		raise Unexpected('the symbols do not fit the code')

	def body_of(name):
		return bodies[number_of(name) - imported]

	call = lambda name: b'\x10' + leb(number_of(name))

	# the guard: "if (!executing) { executing = 1; lock ...", executing being at a small offset (< 64) from the thread's own data
	run = body_of('emscripten_current_thread_process_queued_calls')
	if not (run[:4] == b'\x01\x01\x7f\x23' and run[5] == 0x41 and run[6] < 0x40 and
			run[7:22] == b'\x6a\x22\x00\x28\x02\x00\x45\x04\x40\x20\x00\x41\x01\x36\x02' and call('__pthread_mutex_lock') in run):
		raise Unexpected('emscripten_current_thread_process_queued_calls')
	guard = b'\x23' + run[4:5] + b'\x41' + run[6:7] + b'\x6a'

	# 1. do_proxy's code moves to a new function at the end; do_proxy sets the guard, calls that, and puts the guard back
	proxy = number_of('do_proxy') - imported
	if bodies[proxy].count(call('__pthread_mutex_lock')) != 3:
		raise Unexpected('do_proxy')
	wrapper = (b'\x01\x02\x7f' +  # two more numbers: 3 the guard's place, 4 what it was
		guard + b'\x22\x03\x28\x02\x00\x21\x04' +
		b'\x20\x03\x41\x01\x36\x02\x00' +
		b'\x20\x00\x20\x01\x20\x02\x10' + leb(imported + count) +
		b'\x20\x03\x20\x04\x36\x02\x00\x0b')
	types.append(types[proxy])
	bodies.append(bodies[proxy])
	bodies[proxy] = wrapper

	# 2. signal before unlock
	unlock = b'\x20\x02' + call('__pthread_mutex_unlock') + b'\x1a'
	signal = b'\x20\x00\x41\x28\x6a' + call('pthread_cond_signal') + b'\x1a'
	for name in ('cancel_ctx', 'call_then_finish_task'):
		k = number_of(name) - imported
		if bodies[k].count(unlock + signal) != 1:
			raise Unexpected(name)
		bodies[k] = bodies[k].replace(unlock + signal, signal + unlock)

	out = bytearray(data[:8])
	for kind, body in parts:
		if kind == 3:
			body = leb(len(types)) + b''.join(map(leb, types))
		elif kind == 10:
			body = leb(len(bodies)) + b''.join(leb(len(b)) + b for b in bodies)
		out += bytes([kind]) + leb(len(body)) + body
	return bytes(out)


def main():
	source, symbols, target = sys.argv[1:4]
	with open(source, 'rb') as file:
		data = file.read()
	try:
		with open(symbols, encoding='utf-8') as file:
			fixed = fix(data, file.read())
		print('fix-runtime: the thread library\'s two deadlocks are repaired')
	except (Unexpected, OSError, KeyError, IndexError) as error:
		fixed = data
		print(f'fix-runtime.py : warning : the runtime is not the one this was made for ({error}); it is used as it is, '
			'and the page may freeze now and then while it starts')
	with open(target, 'wb') as file:
		file.write(fixed)


main()
