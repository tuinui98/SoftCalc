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

Other programs' forms (owner 2026-12-08): `:qr wolfram f`, `:qr wa f`,
`:qr matlab f`, `:qr python f`, `:qr latex f` send function f, a
variable, an expression or an equation written for that program
(export_forms.py); `wa` is a Wolfram|Alpha link. Added 2026-12-16: `excel`
(cells A1, B1, ...), `lambda` (an Excel LAMBDA), `geogebra`, `desmos`,
`google` (a search link that draws the graph); `unicode`, `word`, `js`,
`mathsolver` (a Microsoft Math Solver link).

Wi-Fi (owner 2026-12-15): `:qr wifi` alone asks the UI for its Wi-Fi
form ({"make": "wifi"}); `:qr wifi name password` sends the WIFI: text
phones join a network from (WPA), `wep` and `hidden` after the password
for those, no password (or "") for an open network. Words with spaces go
in quotes. The line, password and all, is kept in History as typed;
`:qr wifi` alone keeps the password out of it.

The UI draws at error level M, or L when M cannot hold the text; a text
over L's byte mode (2953 bytes as UTF-8) is refused here.
"""

import re
import shlex

from .errors import CalcError

WORDS = ("qr",)
MAX_BYTES = 2953    # version 40, level L, byte mode
REFERENCE = re.compile(r"([$#])(\d+)")
HINT = (':qr text  ($n a result, #n its line; :qr alone: the clipboard; :qr vars, fns, defs, graph, all;'
        ' :qr wolfram, wa, matlab, python, latex, excel, lambda, geogebra, desmos, google, unicode, word, js,'
        ' mathsolver and a name or formula;'
        ' :qr wifi name password)')
FORM_NAMES = {"wolfram": "Wolfram Language", "wa": "a Wolfram|Alpha link", "matlab": "MATLAB",
              "python": "Python", "latex": "LaTeX", "excel": "Excel cells", "lambda": "an Excel LAMBDA",
              "geogebra": "GeoGebra", "desmos": "Desmos", "google": "a Google link", "unicode": "Unicode text",
              "word": "Word (UnicodeMath)", "js": "JavaScript", "mathsolver": "a Math Solver link"}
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
    if rest.split(None, 1)[0].lower() == "wifi":
        return wifi(rest[4:].strip())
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


def wifi(words):
    """(action, said) for `:qr wifi` and what follows it."""
    if words == "":
        return {"make": "wifi"}, "Wi-Fi QR code"
    try:
        parts = shlex.split(words)
    except ValueError:
        raise CalcError("A quote is not closed") from None
    name = parts[0]
    password = parts[1] if len(parts) > 1 else ""
    flags = [flag.lower() for flag in parts[2:]]
    for flag in flags:
        if flag not in ("wep", "hidden"):
            raise CalcError(f"Not a Wi-Fi word: {flag} (wep or hidden after the password)")
    if name == "":
        raise CalcError("Type the network's name after :qr wifi")
    if "wep" in flags and password == "":
        raise CalcError("A WEP network needs its password")
    security = "nopass" if password == "" else "WEP" if "wep" in flags else "WPA"
    out = f"WIFI:T:{security};S:{wifi_escape(name)};"
    if password != "":
        out += f"P:{wifi_escape(password)};"
    if "hidden" in flags:
        out += "H:true;"
    out += ";"
    size = len(out.encode("utf-8"))
    if size > MAX_BYTES:
        raise CalcError(f"Too long for a QR code ({size} of {MAX_BYTES} bytes)")
    kind = "an open" if password == "" else "a WEP" if "wep" in flags else "a"
    return {"text": out}, f"QR code of {kind} Wi-Fi network, {name}"


def wifi_escape(value):
    """A WIFI: value with \\ ; , : and " escaped, as phones read it."""
    return re.sub(r'([\\;,:"])', r"\\\1", value)


def hint(left):
    return HINT
