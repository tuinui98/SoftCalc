"""qr.py - QR code lines typed in Input (owner 2026-12-03).

`:qr text` gives the text for a QR code: `$n` in it is result n as History
shows it ($1 the newest, as in a calculation), `#n` the line that gave it
as typed, so `:qr #3 = $3` sends `2*(5+1) = 12`. Quotes around the whole
text are taken off (`:qr "  spaced  "` keeps its spaces). `:qr` alone asks
the UI for its clipboard's text. The engine only reads the line: the UI
draws the code and opens its window, from the action sent with the eval
reply as "qr": {"text": ...} or {"clipboard": true}.

Whole sets (owner 2026-12-08), the line being only `:qr` and the word:
`:qr vars` the variables, `:qr fns` the functions, `:qr defs` both, as
`name=value` and `f(x) = body` lines like a .pcf file; `:qr graph` the
Graph's equations and `:qr all` the definitions and them: the Graph's
equations are the UI's, so for these two the action is {"set": word,
"text": the definitions} and the UI adds a `[Graph]` line and the
equations. `:qr "vars"` sends the word itself.
`:qr open` (owner 2026-12-09) only opens the QR Code window, as it was:
reply {"open": true}.

Other programs' forms (owner 2026-12-08): `:qr wolfram f`, `:qr wa f`,
`:qr matlab f`, `:qr python f`, `:qr latex f` send function f, a
variable, an expression or an equation written for that program
(export_forms.py); `wa` is a Wolfram|Alpha link.

The UI draws at error level M, or L when M cannot hold the text; a text
over L's byte mode (2953 bytes as UTF-8) is refused here.
"""

import re

from .errors import CalcError

WORDS = ("qr",)
MAX_BYTES = 2953    # version 40, level L, byte mode
REFERENCE = re.compile(r"([$#])(\d+)")
HINT = (':qr text  ($n a result, #n its line; :qr alone: the clipboard; :qr open: the window; :qr vars, fns, defs, graph, all;'
        ' :qr wolfram, wa, matlab, python, latex and a name or formula)')
FORM_NAMES = {"wolfram": "Wolfram Language", "wa": "a Wolfram|Alpha link", "matlab": "MATLAB",
              "python": "Python", "latex": "LaTeX"}
SETS = {"vars": (True, False), "fns": (False, True), "defs": (True, True), "graph": (False, False), "all": (True, True)}
NONE = {"vars": "No variables to send", "fns": "No functions to send", "defs": "No variables or functions to send"}


def first_word(text):
    """The word after ':' in lower case, or ''."""
    words = text.strip()[1:].split()
    return words[0].lower() if words else ""


def is_qr(text):
    return first_word(text) in WORDS


def parse(text, result_text, line_text, definitions=None, forms=None):
    """(action, said) for a `:qr` line.

    result_text(n) and line_text(n) give result n as shown and its line as
    typed, or raise CalcError when there is none; definitions(variables,
    functions) the .pcf lines of those kinds; forms(form, text) the text
    written in another program's form. Raises CalcError naming what is
    wrong.
    """
    stripped = text.strip()[1:].lstrip()
    rest = stripped[len(first_word(text)):].strip()
    if rest == "":
        return {"clipboard": True}, "QR code of the clipboard"
    word = rest.lower()
    if word == "open":
        return {"open": True}, "QR Code window"
    if word in SETS and definitions is not None:
        out = definitions(*SETS[word]) if word != "graph" else ""
        if word in NONE and out == "":
            raise CalcError(NONE[word])
        if word in ("graph", "all"):
            return {"set": word, "text": out}, f"QR code of {'the Graph' if word == 'graph' else 'all definitions and the Graph'}"
        size = len(out.encode("utf-8"))
        if size > MAX_BYTES:
            raise CalcError(f"Too long for a QR code ({size} of {MAX_BYTES} bytes)")
        return {"text": out}, f"QR code of the {'variables' if word == 'vars' else 'functions' if word == 'fns' else 'definitions'}, {size} bytes"
    form = rest.split(None, 1)[0].lower()
    if form in FORM_NAMES and forms is not None:
        formula = rest[len(form):].strip()
        if formula == "":
            raise CalcError(f"Type a name or a formula after :qr {form}")
        out = forms(form, REFERENCE.sub(lambda m: (result_text if m.group(1) == "$" else line_text)(int(m.group(2))), formula))
        size = len(out.encode("utf-8"))
        if size > MAX_BYTES:
            raise CalcError(f"Too long for a QR code ({size} of {MAX_BYTES} bytes)")
        return {"text": out}, f"QR code in {FORM_NAMES[form]}, {size} bytes"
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
