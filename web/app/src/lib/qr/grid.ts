// grid.ts - Reads a 21x21 QR code drawn with strokes thinner than its modules
//
// The browser's twin of the Android app's QrGrid.java and the desktop's
// QrGrid.cs (owner 2026-12-29): change all three. Handwriting that runs
// through the middle of each dark module defeats zxing: it takes loops of the
// writing for finder patterns, and it does not look at every module near
// enough to its middle, as a version 1 code has no alignment pattern to place
// the fourth corner by. Here the three finder patterns are looked for with
// the right distance between them, the corners are fitted to them, then the
// fourth is moved in small steps until the code's own error correction
// agrees. The answer is the corrected modules, for zxing to read as a clean
// picture.

const SIZE = 21;
const WORDS = 26;
const CHECK_WORDS = [10, 7, 17, 13];    // by the level's two bits: M, L, H, Q
const MAX_WRONG = [4, 3, 8, 6];    // words corrected at most: as in ISO/IEC 18004, but L one more, as zxing
const FINDERS = [[0, 0], [SIZE - 7, 0], [0, SIZE - 7]];    // column, row
const MAX_MISFIT = 0.2;    // finder points on the wrong side of the middle grey
const MIN_CONTRAST = 30;
const LEVELS = [0.6, 0.75, 0.45];    // dark below this part of dark to light
const REACH = 5;    // the fourth corner's steps each way
const STEP = 0.1;    // of a module
const CODES = 2;    // places tried in one picture
const GROUPS = [1, 2, 4, 8, 15, 3, 6, 12, 9];    // bits: the corners moved together in the fit

interface Grey
{
	pixels: Int32Array;
	width: number;
	height: number;
}

interface Centre
{
	x: number;
	y: number;
	module: number;    // along a scan line
	lines: number;    // that crossed it
}

const POINTS = finderPoints();    // column, row, 1 dark or 0 light, one after another
const SHIFTS = shifts();
const EXP: number[] = [];
const LOG: number[] = [];
const FORMATS: number[] = [];
const ORDER = dataOrder();    // row, column of each data bit
const FORMAT_PLACES = formatPlaces();

for (let i = 0, x = 1; i < 255; i++)
{
	EXP[i] = EXP[i + 255] = x;
	LOG[x] = i;
	x <<= 1;
	if (x > 255)
		x ^= 0x11d;
}
for (let data = 0; data < 32; data++)
{
	let rest = data << 10;
	for (let i = 14; i >= 10; i--)
		if ((rest >> i & 1) !== 0)
			rest ^= 0x537 << (i - 10);
	FORMATS[data] = (data << 10 | rest) ^ 0x5412;
}

// The modules ([row][column], true dark), or null when no such code reads. part: the picture is read
// at one part-th of its size (gridPart)
export function readGrid(picture: Pick<ImageData, "data" | "width" | "height">, part = gridPart(picture)): boolean[][] | null
{
	const grey = greyOf(picture, part);
	for (const corners of places(grey).slice(0, CODES))
	{
		const modules = search(grey, corners);
		if (modules)
			return modules;
	}
	return null;
}

// So that the shorter side comes to 500 to 1000 pixels
export function gridPart(picture: { width: number; height: number }): number
{
	return Math.max(1, Math.floor(Math.min(picture.width, picture.height) / 500));
}

// Brightness, made smaller by averaging, then smoothed with weights 1 2 3 2 1 along and down: a
// screen's own dots and the camera's noise go
function greyOf(picture: Pick<ImageData, "data" | "width" | "height">, part: number): Grey
{
	const { data } = picture;
	const width = Math.floor(picture.width / part), height = Math.floor(picture.height / part);
	const small = new Int32Array(width * height);
	for (let y = 0; y < height; y++)
	{
		for (let x = 0; x < width; x++)
		{
			let sum = 0;
			for (let j = 0; j < part; j++)
			{
				let from = ((y * part + j) * picture.width + x * part) * 4;
				for (let i = 0; i < part; i++, from += 4)
					sum += 77 * data[from] + 151 * data[from + 1] + 28 * data[from + 2];
			}
			small[y * width + x] = sum / (256 * part * part);
		}
	}
	const along = new Int32Array(width * height), pixels = new Int32Array(width * height);
	for (let y = 0; y < height; y++)
	{
		// a b c d e: five in a row, the edge ones repeated
		const row = y * width, end = row + width - 1;
		let a = small[row], b = a, c = a, d = small[Math.min(end, row + 1)];
		for (let i = row; i <= end; i++)
		{
			const e = i + 2 <= end ? small[i + 2] : small[end];
			along[i] = a + 2 * b + 3 * c + 2 * d + e;
			a = b;
			b = c;
			c = d;
			d = e;
		}
	}
	for (let y = 0; y < height; y++)
	{
		const a = Math.max(0, y - 2) * width, b = Math.max(0, y - 1) * width, c = y * width;
		const d = Math.min(height - 1, y + 1) * width, e = Math.min(height - 1, y + 2) * width;
		for (let x = 0; x < width; x++)
			pixels[c + x] = (along[a + x] + 2 * along[b + x] + 3 * along[c + x] + 2 * along[d + x] + along[e + x]) / 81;
	}
	return { pixels, width, height };
}

//==================================================================
//  Where a code may be
//==================================================================
// The corners (x, y of top left, top right, bottom right, bottom left) that three finder patterns
// 14 modules apart give, the likeliest first
function places(grey: Grey): number[][]
{
	const middles = centres(grey);
	const found: { corners: number[]; off: number }[] = [];
	for (const a of middles)
	{
		for (const b of middles)
		{
			for (const c of middles)
			{
				if (a === b || a === c || b === c)
					continue;
				// a the top left one, b to its right, c below
				const bx = b.x - a.x, by = b.y - a.y, cx = c.x - a.x, cy = c.y - a.y;
				const right = Math.hypot(bx, by), down = Math.hypot(cx, cy);
				if ((bx * cy - by * cx) / (right * down) < 0.9)    // not square, or mirrored
					continue;
				// a scan line across a turned finder is longer by the angle
				const slant = Math.max(Math.abs(bx), Math.abs(by)) / right;
				const module = (a.module + b.module + c.module) / 3 * slant;
				const off = Math.abs(right / module / 14 - 1) + Math.abs(down / module / 14 - 1) + Math.abs(right / down - 1)
					+ Math.max(a.module, b.module, c.module) / Math.min(a.module, b.module, c.module) - 1;
				if (off > 0.9)
					continue;
				const ux = bx / 14, uy = by / 14, vx = cx / 14, vy = cy / 14;
				const x = a.x - 3.5 * (ux + vx), y = a.y - 3.5 * (uy + vy);
				found.push({ off, corners: [x, y, x + SIZE * ux, y + SIZE * uy, x + SIZE * (ux + vx), y + SIZE * (uy + vy),
					x + SIZE * vx, y + SIZE * vy] });
			}
		}
	}
	return found.sort((a, b) => a.off - b.off).map(place => place.corners);
}

// The finder patterns' middles, the ones most lines crossed first
function centres(grey: Grey): Centre[]
{
	const { width, height } = grey;
	const dark = darkerThanAround(grey);
	const found: Centre[] = [];
	for (let y = 1; y < height; y += 2)
	{
		const runs = [0, 0, 0, 0, 0];
		let count = 0, length = 0;    // runs ended so far on this line, the present one's length
		for (let x = 0; x < width; x++)
		{
			length++;
			const now = dark[y * width + x];
			if (x + 1 < width && dark[y * width + x + 1] === now)
				continue;
			runs.shift();
			runs.push(length);
			length = 0;
			count++;
			if (now && count >= 5 && finderRuns(runs))
				addCentre(found, dark, grey, Math.floor(x + 1 - runs[4] - runs[3] - runs[2] / 2), y);
		}
	}
	return found.sort((a, b) => b.lines - a.lines).slice(0, 10);
}

// A line across a finder pattern was met at x, y: checked down and along, then joined to those met before
function addCentre(found: Centre[], dark: Uint8Array, grey: Grey, x: number, y: number)
{
	const down = across(dark, grey, x, y, 0, 1);
	if (!down)
		return;
	const cy = y + 0.5 + down.off;
	const along = across(dark, grey, x, Math.floor(cy), 1, 0);
	if (!along || Math.max(along.module, down.module) > 1.6 * Math.min(along.module, down.module))
		return;
	const cx = x + 0.5 + along.off, module = (along.module + down.module) / 2;
	const same = found.find(c => Math.hypot(c.x - cx, c.y - cy) <= 2 * module);
	if (!same)
	{
		found.push({ x: cx, y: cy, module, lines: 1 });
		return;
	}
	const n = same.lines++;
	same.x = (same.x * n + cx) / (n + 1);
	same.y = (same.y * n + cy) / (n + 1);
	same.module = (same.module * n + module) / (n + 1);
}

// The five runs through a dark point: how far their middle is from it, and the module size; null: no finder
function across(dark: Uint8Array, { width, height }: Grey, x: number, y: number, dx: number, dy: number): { off: number; module: number } | null
{
	if (dark[y * width + x] !== 1)
		return null;
	const runs = [0, 0, 1, 0, 0];    // 1: the point itself
	let before = 0;    // dark ones up to and with the point
	for (const way of [-1, 1])
	{
		let px = x + way * dx, py = y + way * dy;
		for (let run = 2; run >= 0 && run < 5; run += way)
		{
			while (px >= 0 && py >= 0 && px < width && py < height && dark[py * width + px] === (run % 2 === 0 ? 1 : 0))
			{
				runs[run]++;
				px += way * dx;
				py += way * dy;
			}
			if (run === 2 && way < 0)
				before = runs[2];
		}
	}
	return finderRuns(runs) ? { off: runs[2] / 2 - before + 0.5, module: total(runs) / 7 } : null;
}

function total(runs: number[]): number
{
	return runs[0] + runs[1] + runs[2] + runs[3] + runs[4];
}

// 1 : 1 : 3 : 1 : 1, dark first
function finderRuns(runs: number[]): boolean
{
	const module = total(runs) / 7;
	return module >= 2 && runs.every((run, i) => Math.abs(run - (i === 2 ? 3 : 1) * module) <= (i === 2 ? 1.2 : 0.6) * module);
}

// 1 where darker than the mean of the square around, a quarter of the picture wide: uneven light does not matter
function darkerThanAround({ pixels, width, height }: Grey): Uint8Array
{
	const reach = Math.floor(Math.min(width, height) / 8), line = width + 1;
	const sums = new Float64Array(line * (height + 1));
	for (let y = 0; y < height; y++)
	{
		let sum = 0;
		for (let x = 0; x < width; x++)
		{
			sum += pixels[y * width + x];
			sums[(y + 1) * line + x + 1] = sums[y * line + x + 1] + sum;
		}
	}
	const dark = new Uint8Array(width * height);
	for (let y = 0; y < height; y++)
	{
		const top = Math.max(0, y - reach) * line, bottom = Math.min(height, y + reach + 1) * line;
		for (let x = 0; x < width; x++)
		{
			const left = Math.max(0, x - reach), right = Math.min(width, x + reach + 1);
			const area = (bottom - top) / line * (right - left);
			const sum = sums[bottom + right] - sums[top + right] - sums[bottom + left] + sums[top + left];
			dark[y * width + x] = pixels[y * width + x] * area < sum - 4 * area ? 1 : 0;
		}
	}
	return dark;
}

//==================================================================
//  The code at one place
//==================================================================
function search(grey: Grey, found: number[]): boolean[][] | null
{
	const module = Math.hypot(found[2] - found[0], found[3] - found[1]) / SIZE;
	if (module < 3)
		return null;
	const corners = fit(grey, found, module);
	let map = mapTo(corners);
	if (!map)
		return null;
	let dark = 0, light = 0, darks = 0;
	const values: number[] = [];
	for (let i = 0; i < POINTS.length; i += 3)
	{
		const value = at(grey, map, POINTS[i], POINTS[i + 1]);
		values.push(value);
		if (POINTS[i + 2] > 0)
		{
			dark += value;
			darks++;
		}
		else
			light += value;
	}
	dark /= darks;
	light /= values.length - darks;
	if (light - dark < MIN_CONTRAST)
		return null;
	const wrong = values.filter((value, i) => (value < (dark + light) / 2) !== POINTS[3 * i + 2] > 0).length;
	if (wrong > values.length * MAX_MISFIT)
		return null;

	const moved = [...corners];
	for (const [dx, dy] of SHIFTS)
	{
		moved[4] = corners[4] + dx * STEP * module;
		moved[5] = corners[5] + dy * STEP * module;
		map = mapTo(moved);
		if (!map)
			continue;
		const middles: number[][] = [];
		for (let row = 0; row < SIZE; row++)
		{
			middles.push([]);
			for (let column = 0; column < SIZE; column++)
				middles[row].push(at(grey, map, column + 0.5, row + 0.5));
		}
		for (const level of LEVELS)
		{
			const middle = dark + (light - dark) * level;
			const corrected = correct(middles.map(row => row.map(value => value < middle)));
			if (corrected)
				return corrected;
		}
	}
	return null;
}

// The corners moved, in halving steps, while the finder patterns fit better
function fit(grey: Grey, corners: number[], module: number): number[]
{
	let best = [...corners], least = misfit(grey, best);
	for (let step = module; step > module * 0.03; step /= 2)
	{
		let better = true;
		for (let round = 0; better && round < 20; round++)
		{
			better = false;
			for (const group of GROUPS)
			{
				for (let way = 0; way < 4; way++)
				{
					const next = [...best];
					for (let i = 0; i < 4; i++)
						if ((group >> i & 1) !== 0)
							next[2 * i + (way >> 1)] += way % 2 === 0 ? step : -step;
					const cost = misfit(grey, next);
					if (cost < least)
					{
						least = cost;
						best = next;
						better = true;
					}
				}
			}
		}
	}
	return best;
}

// Called some thousand times a picture: at written out here (| 0 cuts as Math.trunc does)
function misfit({ pixels, width, height }: Grey, corners: number[]): number
{
	const map = mapTo(corners);
	if (!map)
		return Infinity;
	const [a, b, c, d, e, f, g, h] = map;
	const points = POINTS, count = points.length;
	let sum = 0;
	for (let i = 0; i < count; i += 3)
	{
		const column = points[i], row = points[i + 1];
		const w = 1 / (g * column + h * row + 1);
		let x = ((a * column + b * row + c) * w) | 0, y = ((d * column + e * row + f) * w) | 0;
		x = x < 0 ? 0 : x >= width ? width - 1 : x;
		y = y < 0 ? 0 : y >= height ? height - 1 : y;
		const value = pixels[y * width + x];
		sum += points[i + 2] > 0 ? value : 255 - value;
	}
	return sum;
}

function at({ pixels, width, height }: Grey, map: number[], column: number, row: number): number
{
	const w = map[6] * column + map[7] * row + 1;
	const x = Math.trunc((map[0] * column + map[1] * row + map[2]) / w);
	const y = Math.trunc((map[3] * column + map[4] * row + map[5]) / w);
	return pixels[Math.max(0, Math.min(height - 1, y)) * width + Math.max(0, Math.min(width - 1, x))];
}

// The perspective map from the module square to the four corners; null when they make none
function mapTo([x0, y0, x1, y1, x2, y2, x3, y3]: number[]): number[] | null
{
	const dx1 = x1 - x2, dx2 = x3 - x2, dy1 = y1 - y2, dy2 = y3 - y2;
	const sx = x0 - x1 + x2 - x3, sy = y0 - y1 + y2 - y3;
	const area = dx1 * dy2 - dx2 * dy1;
	if (Math.abs(area) < 1)
		return null;
	const g = (sx * dy2 - dx2 * sy) / area, h = (dx1 * sy - sx * dy1) / area;
	return [
		(x1 - x0 + g * x1) / SIZE, (x3 - x0 + h * x3) / SIZE, x0,
		(y1 - y0 + g * y1) / SIZE, (y3 - y0 + h * y3) / SIZE, y0,
		g / SIZE, h / SIZE];
}

// Points on the three finder patterns and the light band around them: near and far from the edges
// alike, or a shift of a quarter module would not show (spacing chosen on 193 pictures)
function finderPoints(): Float64Array
{
	const side = 26;
	const points: number[] = [];
	for (const [column, row] of FINDERS)
	{
		for (let i = 0; i < side; i++)
		{
			for (let j = 0; j < side; j++)
			{
				const x = -0.875 + i * 0.35, y = -0.875 + j * 0.35;
				const out = Math.max(Math.abs(x - 3.5), Math.abs(y - 3.5));
				points.push(column + x, row + y, out < 1.5 || (out > 2.5 && out < 3.5) ? 1 : 0);
			}
		}
	}
	return Float64Array.from(points);
}

// Nearest first
function shifts(): number[][]
{
	const list: number[][] = [];
	for (let y = -REACH; y <= REACH; y++)
		for (let x = -REACH; x <= REACH; x++)
			list.push([x, y]);
	return list.sort((a, b) => a[0] ** 2 + a[1] ** 2 - b[0] ** 2 - b[1] ** 2);
}

//==================================================================
//  The code itself (ISO/IEC 18004, version 1)
//==================================================================
// The code these modules are, its errors corrected; null when there are too many
export function correct(modules: boolean[][]): boolean[][] | null
{
	let format = 0, nearest = 4;    // a format is told apart up to 3 wrong bits
	for (const run of FORMAT_PLACES)
	{
		const bits = run.reduce((sum, [row, column]) => sum << 1 | (modules[row][column] ? 1 : 0), 0);
		for (let data = 0; data < 32; data++)
		{
			const far = bitCount(bits ^ FORMATS[data]);
			if (far < nearest)
			{
				nearest = far;
				format = data;
			}
		}
	}
	if (nearest > 3)
		return null;
	const words: number[] = new Array(WORDS).fill(0);
	ORDER.forEach(([row, column], i) =>
	{
		words[i >> 3] = words[i >> 3] << 1 | (modules[row][column] !== masked(format & 7, row, column) ? 1 : 0);
	});
	return correctWords(words, CHECK_WORDS[format >> 3], MAX_WRONG[format >> 3]) ? build(words, format) : null;
}

// The whole symbol of these words; format: the level's two bits, then the mask's three
function build(words: number[], format: number): boolean[][]
{
	const modules = Array.from({ length: SIZE }, () => new Array<boolean>(SIZE).fill(false));
	for (const [left, top] of FINDERS)
		for (let row = 0; row < 7; row++)
			for (let column = 0; column < 7; column++)
				modules[top + row][left + column] = Math.max(Math.abs(row - 3), Math.abs(column - 3)) !== 2;
	for (let i = 8; i < SIZE - 8; i++)
		modules[6][i] = modules[i][6] = i % 2 === 0;
	modules[SIZE - 8][8] = true;    // the one always dark
	for (const run of FORMAT_PLACES)
		run.forEach(([row, column], i) => { modules[row][column] = (FORMATS[format] >> (14 - i) & 1) !== 0; });
	ORDER.forEach(([row, column], i) =>
	{
		modules[row][column] = ((words[i >> 3] >> (7 - i % 8) & 1) !== 0) !== masked(format & 7, row, column);
	});
	return modules;
}

// Reed-Solomon: the wrong words put right in place (Berlekamp-Massey, then the values by elimination)
function correctWords(words: number[], checks: number, maxWrong: number): boolean
{
	const signs = syndromes(words, checks);
	if (signs.every(sign => sign === 0))
		return true;
	const locator: number[] = new Array(checks + 1).fill(0);
	locator[0] = 1;
	let before = [...locator], wrong = 0, gap = 1, last = 1;
	for (let k = 0; k < checks; k++)
	{
		let off = signs[k];
		for (let i = 1; i <= wrong; i++)
			off ^= times(locator[i], signs[k - i]);
		if (off === 0)
		{
			gap++;
			continue;
		}
		const kept = [...locator], factor = over(off, last);
		for (let i = 0; i + gap <= checks; i++)
			locator[i + gap] ^= times(factor, before[i]);
		if (2 * wrong <= k)
		{
			wrong = k + 1 - wrong;
			before = kept;
			last = off;
			gap = 1;
		}
		else
			gap++;
	}
	if (wrong > maxWrong)
		return false;
	const powers: number[] = [];    // each wrong word, counted from the last
	for (let power = 0; power < words.length; power++)
	{
		let sum = 0;
		for (let i = wrong; i >= 0; i--)
			sum = times(sum, EXP[(255 - power) % 255]) ^ locator[i];
		if (sum === 0)
			powers.push(power);
	}
	if (powers.length !== wrong)
		return false;
	const rows = powers.map((_, i) => [...powers.map(power => EXP[power * i % 255]), signs[i]]);
	for (let i = 0; i < wrong; i++)
	{
		const pivot = rows.findIndex((row, j) => j >= i && row[i] !== 0);
		if (pivot < 0)
			return false;
		[rows[i], rows[pivot]] = [rows[pivot], rows[i]];
		const first = rows[i][i];
		rows[i] = rows[i].map(value => over(value, first));
		for (let j = 0; j < wrong; j++)
		{
			const factor = rows[j][i];
			if (j !== i && factor !== 0)
				rows[j] = rows[j].map((value, k) => value ^ times(factor, rows[i][k]));
		}
	}
	powers.forEach((power, i) => { words[words.length - 1 - power] ^= rows[i][wrong]; });
	return syndromes(words, checks).every(sign => sign === 0);
}

function syndromes(words: number[], checks: number): number[]
{
	return Array.from({ length: checks }, (_, i) => words.reduce((sum, word) => times(sum, EXP[i]) ^ word, 0));
}

function times(a: number, b: number): number
{
	return a === 0 || b === 0 ? 0 : EXP[LOG[a] + LOG[b]];
}

function over(a: number, b: number): number
{
	return a === 0 ? 0 : EXP[LOG[a] + 255 - LOG[b]];
}

function bitCount(value: number): number
{
	let count = 0;
	for (; value !== 0; value &= value - 1)
		count++;
	return count;
}

function masked(mask: number, row: number, column: number): boolean
{
	const product = row * column;
	switch (mask)
	{
		case 0:
			return (row + column) % 2 === 0;
		case 1:
			return row % 2 === 0;
		case 2:
			return column % 3 === 0;
		case 3:
			return (row + column) % 3 === 0;
		case 4:
			return (Math.floor(row / 2) + Math.floor(column / 3)) % 2 === 0;
		case 5:
			return product % 2 + product % 3 === 0;
		case 6:
			return (product % 2 + product % 3) % 2 === 0;
		default:
			return ((row + column) % 2 + product % 3) % 2 === 0;
	}
}

// Two columns at a time from the right, up and down in turn, past the finders, the format and the timing lines
function dataOrder(): number[][]
{
	const order: number[][] = [];
	let up = true;
	for (let right = SIZE - 1; right > 0; right -= 2)
	{
		if (right === 6)
			right--;
		for (let i = 0; i < SIZE; i++)
		{
			const row = up ? SIZE - 1 - i : i;
			for (const column of [right, right - 1])
			{
				const fixed = row === 6 || column === 6 || (row < 9 && (column < 9 || column >= SIZE - 8)) || (row >= SIZE - 8 && column < 9);
				if (!fixed)
					order.push([row, column]);
			}
		}
		up = !up;
	}
	return order;
}

// row, column of the format's 15 bits, first bit first: around the top left finder, then by the other two
function formatPlaces(): number[][][]
{
	const around: number[][] = [], apart: number[][] = [];
	for (let i = 0; i < 15; i++)
	{
		around.push(i < 8 ? [8, i < 6 ? i : i + 1] : [i === 8 ? 7 : 14 - i, 8]);
		apart.push(i < 7 ? [SIZE - 1 - i, 8] : [8, SIZE - 15 + i]);
	}
	return [around, apart];
}
