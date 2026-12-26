"""Reads where each direction leads in the pages of the console interfaces («PhysicalGallery.ps1 -Set console-paths-N») and says what is odd.

python tools/paths.py build/screenshots/console-paths-*/*.tsv
"""
import collections, re, sys

SLIDES = re.compile(r'seek|volume|row\d+|zoom|size|delay|show')


def apart(a, b, x, y):
    """How far b is from the edge of a that way, how far to one side, and whether it is that way at all."""
    axis = 0 if x else 1
    step = x or y
    along = (b[axis] - a[axis]) * step
    lead = along - (a[axis + 2] + b[axis + 2]) / 2
    side = abs(b[1 - axis] - a[1 - axis]) - (a[3 - axis] + b[3 - axis]) / 2
    return max(0, lead), side, along >= 12 and lead >= -min(a[axis + 2], b[axis + 2]) * 0.45 - 1


WAYS = {'L': (-1, 0), 'R': (1, 0), 'U': (0, -1), 'D': (0, 1)}
pages = collections.OrderedDict()
for path in sys.argv[1:]:
    for line in open(path, encoding='utf-8'):
        page, at, way, to, places = (line.rstrip('\n').split('\t') + ['', ''])[:5]
        spots = {}
        for place in places.split(' '):
            if place:
                key, x, y, w, h = place.rsplit('|', 4)
                spots[key] = tuple(map(float, (x, y, w, h)))
        pages.setdefault(page, []).append((at, way, to, spots))

total = 0
for page, moves in pages.items():
    odd, seen, all_, ways = [], set(), {}, collections.defaultdict(dict)
    for at, way, to, spots in moves:
        all_.update({key: value for key, value in spots.items() if key not in all_})
        seen.add(at)
        if to == 'START':
            if at not in spots:
                odd.append(f'START nothing chosen ({at!r})')
            continue
        if to.startswith('LOST-PRESS'):
            odd.append(f'{at} {way}: LOST-PRESS')
            continue
        if to.startswith('LEFT-PAGE'):
            odd.append(f'{at} {way}: {to}')
            continue
        seen.add(to)
        ways[at][way] = to
        x, y = WAYS[way]
        if at not in spots:
            odd.append(f'{at} {way} -> {to}: LOST, it is not on the page')
            continue
        here = spots[at]
        # Along a list or a value, left and right have their own use.
        if x and (SLIDES.fullmatch(at) or at.startswith('song')):
            continue
        ahead = sorted((lead, key) for key, spot in spots.items() if key != at for lead, side, on in [apart(here, spot, x, y)] if on and side < -4)
        if to == at:
            if ahead:
                odd.append(f'{at} {way}: STUCK, there is {ahead[0][1]}')
        elif to in spots and to.rstrip('0123456789') != at.rstrip('0123456789'):
            lead, side, on = apart(here, spots[to], x, y)
            if not on:
                odd.append(f'{at} {way} -> {to}: BACKWARDS')
            elif x and side > max(16, lead * 0.6):
                odd.append(f'{at} {way} -> {to}: ASIDE' + (f', straight ahead {ahead[0][1]}' if ahead else ''))
            elif ahead and lead > ahead[0][0] + 30 and ahead[0][1].rstrip('0123456789') != to.rstrip('0123456789'):
                odd.append(f'{at} {way} -> {to}: SKIPS {ahead[0][1]}')
    missed = [key for key in all_ if key not in seen]
    if missed:
        odd.append(f'NEVER REACHED {" ".join(missed[:14])}')
    # From everywhere it can come back to where it started.
    start = moves[0][0]
    back = {start}
    while True:
        more = {at for at, to in ways.items() if at not in back and any(value in back for value in to.values())}
        if not more:
            break
        back |= more
    pit = [at for at in ways if at not in back and len(ways[at]) == 4]
    if pit:
        odd.append(f'NO WAY BACK from {" ".join(pit[:10])}')
    print(f'## {page}: {len(seen)} places, {sum(map(len, ways.values()))} moves, {len(odd)} odd')
    for line in odd:
        print('   ', line)
    total += len(odd)
print(total, 'odd in', len(pages), 'pages')
