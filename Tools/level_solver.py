"""
Công cụ cho người thiết kế màn (luật: Docs/LUAT_V3.md, khớp với GridBoard + HoldingBar trong C#).

Kiểm và đo độ khó:   python Tools/level_solver.py
                     python Tools/level_solver.py Assets/StreamingAssets/Levels/level_06.json
Tô lại màu cho màn:  python Tools/level_solver.py --suggest level_06.json 0.20
                     (giữ nguyên tường, garage và số xe mỗi màu; tìm cách xếp màu để người chơi "tham" thua khoảng 20%)

Các cột:
  layers   số lớp xe phải bóc từ ngoài vào trong
  min bar  thanh chờ nhỏ nhất mà màn vẫn giải được
  random   tỉ lệ thua khi chạm bừa một xe ra được
  greedy   tỉ lệ thua khi luôn chọn màu đang có nhiều nhất trên thanh (gần cách người chơi bình thường nghĩ)
"""
import glob, json, random, sys

COLORS = {'R': 'red', 'B': 'blue', 'G': 'green', 'Y': 'yellow', 'P': 'purple', 'O': 'orange',
          'K': 'pink', 'C': 'cyan', 'N': 'brown', 'W': 'white'}
WALL, EMPTY = '#', '.'


class Level:
    def __init__(self, data):
        self.id, self.name, self.bar = data['id'], data.get('name', ''), data.get('barSize', 7)
        rows = [r.replace(' ', '').upper() for r in data['rows']]
        self.queues = [g.replace(' ', '').upper() for g in data.get('garages') or []]
        self.h, self.w = len(rows), len(rows[0])
        assert all(len(r) == self.w for r in rows), 'rows must have the same length'
        # Trạng thái bãi là một chuỗi phẳng, hàng trên cùng trước; hàng cuối sát đường.
        self.grid = ''.join(rows)
        self.door = {}  # số thứ tự garage -> ô trước cửa (ngay bên dưới)
        for i, ch in enumerate(self.grid):
            if ch.isdigit():
                assert int(ch) - 1 not in self.door, f'garage {ch} appears twice'
                self.door[int(ch) - 1] = i + self.w
            else:
                assert ch in COLORS or ch in (WALL, EMPTY), f'unknown letter {ch}'
        assert sorted(self.door) == list(range(len(self.queues))), 'garage digits and "garages" do not match'
        for d in self.door.values():
            assert d < len(self.grid) and (self.grid[d] in COLORS or self.grid[d] == EMPTY), 'a garage door is blocked'
        self.near = [[j for j, ok in ((i + self.w, i + self.w < len(self.grid)), (i - self.w, i >= self.w),
                                      (i - 1, i % self.w > 0), (i + 1, i % self.w < self.w - 1)) if ok]
                     for i in range(len(self.grid))]
        cars = self.all_cars()
        self.n = len(cars)
        for c in set(cars):
            assert cars.count(c) % 3 == 0, f'{COLORS[c]} has {cars.count(c)} cars, not a multiple of 3'
        assert self.bar >= 3
        self.start = self.feed(self.grid, (0,) * len(self.queues))

    def all_cars(self):
        return [c for c in self.grid + ''.join(self.queues) if c in COLORS]

    def feed(self, grid, out):
        """Garage đẩy xe kế tiếp ra ngay khi ô trước cửa trống. Trạng thái = (bãi, số xe đã ra của từng garage)."""
        out = list(out)
        for g, d in self.door.items():
            if grid[d] == EMPTY and out[g] < len(self.queues[g]):
                grid = grid[:d] + self.queues[g][out[g]] + grid[d + 1:]
                out[g] += 1
        return grid, tuple(out)

    def movable(self, grid):
        """Loang từ đường (dưới hàng cuối) qua các ô trống; xe nào chạm vào vùng loang thì ra được."""
        stack = list(range(len(grid) - self.w, len(grid)))
        seen, cars = set(stack), []
        while stack:
            i = stack.pop()
            if grid[i] in COLORS:
                cars.append(i)
            elif grid[i] == EMPTY:
                for j in self.near[i]:
                    if j not in seen:
                        seen.add(j)
                        stack.append(j)
        return sorted(cars)

    def take(self, state, i):
        grid, out = state
        return self.feed(grid[:i] + EMPTY + grid[i + 1:], out)

    def done(self, state):
        return not any(c in COLORS for c in state[0]) and all(o == len(q) for o, q in zip(state[1], self.queues))

    def solve(self, bar=None, limit=300000):
        """Tìm theo chiều sâu, nhớ trạng thái đã thăm. Trả về lời giải (list ô), None nếu không có, 'limit' nếu quá dài."""
        bar = bar or self.bar
        seen, stack = set(), [(self.start, {}, ())]
        while stack:
            state, held, path = stack.pop()
            if self.done(state):
                return list(path)
            if state in seen:
                continue
            seen.add(state)
            if len(seen) > limit:
                return 'limit'
            options = []
            for i in self.movable(state[0]):
                c = state[0][i]
                now = dict(held)
                now[c] = (now.get(c, 0) + 1) % 3  # đủ 3 thì xoá
                if sum(now.values()) < bar:
                    options.append((held.get(c, 0), i, now))
            options.sort(key=lambda o: o[:2])  # thử màu sắp ghép được trước (nằm trên đỉnh stack)
            for _, i, now in options:
                stack.append((self.take(state, i), now, path + (i,)))
        return None

    def min_bar(self):
        for b in range(3, 8):
            found = self.solve(b, 60000)
            if isinstance(found, list):
                return str(b)
        return '?'

    def loss(self, greedy, trials, seed=1):
        rng, lost = random.Random(seed), 0
        for _ in range(trials):
            state, held = self.start, {}
            while not self.done(state):
                cars = self.movable(state[0])
                if greedy:
                    best = max(held.get(state[0][i], 0) for i in cars)
                    cars = [i for i in cars if held.get(state[0][i], 0) == best]
                i = rng.choice(cars)
                c = state[0][i]
                held[c] = (held.get(c, 0) + 1) % 3
                state = self.take(state, i)
                if sum(held.values()) >= self.bar:
                    lost += 1
                    break
        return lost / trials

    def layers(self):
        state, n = self.start, 0
        while not self.done(state):
            grid, out = state
            for i in self.movable(grid):
                grid = grid[:i] + EMPTY + grid[i + 1:]
            state, n = self.feed(grid, out), n + 1
            assert n < 1000, 'some cars can never reach the road'
        return n

    def show(self, solution):
        """Lời giải dạng (cột,hàng), hàng 0 là hàng sát đường, giống Cell trong C#."""
        return ' '.join(f'({i % self.w},{self.h - 1 - i // self.w})' for i in solution)


def load(path):
    with open(path, encoding='utf-8-sig') as f:
        return json.load(f)


def report(paths):
    print(f'{"level":<22}{"cars":>5}{"colors":>7}{"garages":>8}{"bar":>4}{"layers":>7}{"min bar":>8}{"random":>8}{"greedy":>8}  solvable')
    ok = True
    for p in paths:
        lv = Level(load(p))
        layers, sol = lv.layers(), lv.solve()
        good = isinstance(sol, list)
        ok &= good
        print(f'{str(lv.id) + ". " + lv.name:<22}{lv.n:>5}{len(set(lv.all_cars())):>7}{len(lv.queues):>8}{lv.bar:>4}{layers:>7}'
              f'{lv.min_bar():>8}{lv.loss(False, 2000):>8.0%}{lv.loss(True, 2000):>8.0%}  {"yes" if good else "NO" if sol is None else "unknown"}')
        if good:
            print('    ' + lv.show(sol))
    return ok


def suggest(path, target, tries=400, seed=1):
    """Xáo màu của cùng một sơ đồ, giữ lại cách xếp giải được có tỉ lệ thua "tham" gần target nhất."""
    data, rng, best = load(path), random.Random(seed), None
    base = Level(data)
    for _ in range(tries):
        cars = base.all_cars()
        rng.shuffle(cars)
        it = iter(cars)
        flat = ''.join(next(it) if c in COLORS else c for c in base.grid)
        trial = dict(data, rows=[flat[k:k + base.w] for k in range(0, len(flat), base.w)],
                     garages=[''.join(next(it) for _ in q) for q in base.queues])
        lv = Level(trial)
        gap = abs(lv.loss(True, 150) - target)
        if best is None or gap < best[0]:
            if isinstance(lv.solve(limit=20000), list):
                best = (gap, trial, lv)
    if best is None:
        sys.exit(f'{path}: no solvable arrangement found in {tries} tries')
    lv = best[2]
    print(json.dumps(best[1], indent=2, ensure_ascii=False))
    print(f'random {lv.loss(False, 2000):.0%}, greedy {lv.loss(True, 2000):.0%}')


if __name__ == '__main__':
    args = sys.argv[1:]
    if args and args[0] == '--suggest':
        suggest(args[1], float(args[2]))
    else:
        files = [f for a in args for f in sorted(glob.glob(a))] or sorted(glob.glob('Assets/StreamingAssets/Levels/level_*.json'))
        sys.exit(0 if report(files) else 1)
