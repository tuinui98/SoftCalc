"""qr.py - QR code lines typed in Input (owner 2026-12-03).

`:qr text` gives the text for a QR code: `$n` in it is result n as History
shows it ($1 the newest, as in a calculation), `#n` the line that gave it
as typed, so `:qr #3 = $3` sends `2*(5+1) = 12`. Quotes around the whole
text are taken off (`:qr "  spaced  "` keeps its spaces). `:qr` alone asks
the UI for its clipboard's text. The engine only reads the line: the UI
draws the code and opens its window, from the action sent with the eval
reply as "qr": {"text": ...} or {"clipboard": true}.

The UI draws at error level M, or L when M cannot hold the text; a text
over L's byte mode (2953 bytes as UTF-8) is refused here.
"""

import re

from .errors import CalcError

WORDS = ("qr",)
MAX_BYTES = 2953    # version 40, level L, byte mode
REFERENCE = re.compile(r"([$#])(\d+)")
HINT = ':qr text  ($n a result, #n its line; :qr alone: the clipboard)'


def first_word(text):
    """The word after ':' in lower case, or ''."""
    words = text.strip()[1:].split()
    return words[0].lower() if words else ""


def is_qr(text):
    return first_word(text) in WORDS


def parse(text, result_text, line_text):
    """(action, said) for a `:qr` line.

    result_text(n) and line_text(n) give result n as shown and its line as
    typed, or raise CalcError when there is none. Raises CalcError naming
    what is wrong.
    """
    stripped = text.strip()[1:].lstrip()
    rest = stripped[len(first_word(text)):].strip()
    if rest == "":
        return {"clipboard": True}, "QR code of the clipboard"
    if len(rest) >= 2 and rest[0] == rest[-1] == '"':
        rest = rest[1:-1]
    out = REFERENCE.sub(lambda m: (result_text if m.group(1) == "$" else line_text)(int(m.group(2))), rest)
    if out == "":
        raise CalcError("Nothing to put in a QR code")
    size = len(out.encode("utf-8"))
    if size > MAX_BYTES:
        raise CalcError(f"Too long for a QR code ({size} of {MAX_BYTES} bytes)")
    return {"text": out}, f"QR code, {size} byte{'' if size == 1 else 's'}"


def hint(left):
    return HINT
