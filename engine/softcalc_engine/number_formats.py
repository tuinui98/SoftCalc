"""number_formats.py - Number formats typed in Input: `:fmt` (owner 2026-11-30).

While the formats are on, `20k`, `4.7u`, `3Gi` and `2.5 billion` read as
numbers. One pack is turned on together: words (thousand, million,
billion, trillion; with or without a space), si (k M G T P and
m u n p f; `meg` too, as in SPICE, so `M` and `meg` are both mega and
`m` is milli) and bin (Ki Mi Gi Ti). Otherwise `2k` is 2*k as always.

- `:fmt` turns the pack on (on already: says so and the time left),
  `:fmt off` turns it off, `:fmt 30m` turns it on for 30 minutes
  without use (10 by default). The time runs from the last line that
  used a format, so the formats go off by themselves.
- `[fmt] 20k/2500` uses the pack for that one line only.
- A suffix counts only right after a number, with no name character
  after it (`3kg` stays 3*kg); `1E3` stays an exponent (no exa) and
  `101b` stays binary. Text in quotes is left alone.

The line is rewritten into plain numbers (`20k` -> `20000`, exact in
decimal), so it calculates the same in infix and RPN; History keeps the
rewritten line and shows the typed one.
"""

import re
import time
from decimal import Decimal, localcontext

from .errors import CalcError
from .lexer import join_digit_spaces

PACK = ("words", "si", "bin")
EXTRAS = ()    # thai, lakh, pct: later (design/TODO.md); each brings the pack
DEFAULT_MINUTES = 10
MAX_MINUTES = 24 * 60
NOTE = "fmt"    # the faint mark History shows on a line read with the formats

WORDS = {"thousand": 3, "million": 6, "billion": 9, "trillion": 12}
SI = {"meg": 6, "Meg": 6, "MEG": 6, "k": 3, "M": 6, "G": 9, "T": 12, "P": 15,
      "m": -3, "u": -6, "n": -9, "p": -12, "f": -15}
BIN = {"Ki": 10, "Mi": 20, "Gi": 30, "Ti": 40}

QUOTED = re.compile(r'["“”][^"“”]*["“”]?')
# a number not inside a name, a $n, a date or a duration (`x2k`, `$2k`, `1.5.2026`, `1:30`)
NUMBER = r"(?<![A-Za-z0-9_.$:])(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?"
SUFFIXES = sorted(list(SI) + list(BIN), key=len, reverse=True)
SUFFIXED = re.compile(NUMBER + r"(" + "|".join(SUFFIXES) + r")(?![A-Za-z0-9_.])")
WORD_CASE = re.compile(NUMBER + r"(\s*)(" + "|".join(WORDS) + r")(?![A-Za-z0-9_.])", re.IGNORECASE)
PREFIX = re.compile(r"^\s*\[\s*fmt\s*(?:-\s*([A-Za-z]+)\s*)?\]\s*", re.IGNORECASE)
COMMAND = re.compile(r"^\s*:\s*fmt\b(.*)$", re.IGNORECASE | re.DOTALL)
MINUTES = re.compile(r"^(\d+)\s*(m|min|mins|minutes?|h|hours?)?$")
USAGE = ":fmt (on), :fmt off, :fmt 30m (on, off after 30 minutes without use)"


def scaled(mantissa, exponent, suffix):
    """The number with its suffix as plain decimal text: `2.5` `k` -> `2500`."""
    with localcontext() as context:
        context.prec = 400
        value = Decimal(mantissa + (exponent or ""))
        if suffix in BIN:
            value = value * (2 ** BIN[suffix])
        else:
            value = value.scaleb(SI.get(suffix, WORDS.get(suffix.lower(), 0)))
        value = value.normalize()
    if abs(value.adjusted()) > 40:
        return str(value).replace("E", "e")
    return format(value, "f")


def expand(text):
    """The line with every format number written out, and how many there were."""
    text = join_digit_spaces(text)    # `1 000k` is 1000k, as the lexer reads `1 000`
    count = 0

    def one(match):
        nonlocal count
        mantissa, exponent, suffix = match.groups()
        count += 1
        return scaled(mantissa, exponent, suffix)

    def part(piece):
        # the words in any case (`2.5 Billion`), the suffixes as typed (`m` is not `M`)
        piece = WORD_CASE.sub(one_word, piece)
        return SUFFIXED.sub(one, piece)

    def one_word(match):
        nonlocal count
        mantissa, exponent, _space, word = match.groups()
        count += 1
        return scaled(mantissa, exponent, word.lower())

    pieces, last = [], 0
    for quoted in QUOTED.finditer(text):
        pieces.append(part(text[last:quoted.start()]))
        pieces.append(quoted.group())
        last = quoted.end()
    pieces.append(part(text[last:]))
    return "".join(pieces), count


def at_caret(text, caret):
    """The format number the caret is in or right after, as (typed, written out), or None."""
    caret = len(join_digit_spaces(text[:caret]))    # `1 000k` reads as `1000k`
    text = join_digit_spaces(text)
    match = PREFIX.match(text)
    offset = match.end() if match else 0
    rest = text[offset:]
    for pattern in (WORD_CASE, SUFFIXED):
        for found in pattern.finditer(rest):
            if found.start() + offset <= caret <= found.end() + offset:
                typed = found.group()
                return typed, expand(typed)[0]
    return None


def split_prefix(text):
    """(`[fmt]` found, the line after it); `[fmt-name]` names an extra format."""
    match = PREFIX.match(text)
    if not match or match.end() == len(text):
        return False, text
    extra = match.group(1)
    if extra is not None and extra.lower() not in PACK + EXTRAS:
        raise CalcError(f"Unknown format '{extra}'; the formats are {', '.join(PACK)}")
    return True, text[match.end():]


def is_command(text):
    return COMMAND.match(text) is not None


class Formats:
    """The formats of one engine: on or off, and when they go off by themselves."""

    def __init__(self, clock=time.monotonic):
        self.clock = clock
        self.on = False
        self.minutes = DEFAULT_MINUTES
        self.last = 0.0

    def left(self):
        """Seconds until the formats go off (0 when off)."""
        if not self.on:
            return 0.0
        return max(0.0, self.last + self.minutes * 60 - self.clock())

    def expire(self):
        """Turn the formats off when their time is up; True if that happened now."""
        if self.on and self.left() <= 0:
            self.on = False
            return True
        return False

    def used(self):
        self.last = self.clock()

    def state(self, ended=False):
        """For the UI's hint line: the formats on, minutes, seconds left, ended by the time."""
        return {"on": list(PACK) if self.on else [], "minutes": self.minutes,
                "left": round(self.left(), 1), "ended": ended}

    def command(self, text):
        """A `:fmt` line: what History says."""
        words = COMMAND.match(text).group(1).replace("=", " ").split()
        if len(words) > 2:
            raise CalcError(f"Write {USAGE}")
        word = "".join(words).lower() if words else "on"    # `30 m` is `30m`
        if word in ("off", "no", "false"):
            self.on = False
            return "Number formats off"
        if word in ("on", "yes", "true") or word in PACK:
            if self.on:
                return f"Number formats on: {', '.join(PACK)}, {self.time_left()}"
            self.on = True
            self.used()
            return f"Number formats on: {', '.join(PACK)} (off after {self.minutes} min without use)"
        if word in EXTRAS:
            raise CalcError(f"'{word}' is not ready yet")
        match = MINUTES.match(word)
        if not match:
            raise CalcError(f"Unknown format '{word}'; write {USAGE}")
        minutes = int(match.group(1)) * (60 if (match.group(2) or "m").startswith("h") else 1)
        if not 1 <= minutes <= MAX_MINUTES:
            raise CalcError(f"The time is 1 minute to {MAX_MINUTES // 60} hours")
        self.minutes = minutes
        self.on = True
        self.used()
        return f"Number formats on: {', '.join(PACK)} (off after {minutes} min without use)"

    def time_left(self):
        seconds = int(self.left() + 0.999)
        minutes, seconds = divmod(seconds, 60)
        return f"{minutes} min {seconds} s left" if minutes else f"{seconds} s left"
