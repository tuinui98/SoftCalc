"""export_forms.py - A formula written for other programs (owner 2026-12-08).

export(engine, form, text, graph) writes a function, a variable, an
expression or a Graph equation in one of FORMS:

    wolfram  Wolfram Language (Mathematica)   f[x_] := x^2 + Sin[x]
    wa       a Wolfram|Alpha link              https://www.wolframalpha.com/input?i=x^2+sin(x)
    matlab   MATLAB / Octave                   f = @(x) x.^2 + sin(x);
    python   Python with NumPy                 def f(x): return x**2 + np.sin(x)
    latex    LaTeX                             f(x) = x^{2} + \\sin\\left(x\\right)
    excel    Excel / Google Sheets, cells      =A1^2+SIN(A1)
    lambda   Excel / Google Sheets, LAMBDA     =LAMBDA(x, x^2+SIN(x))
    geogebra GeoGebra's Input bar               f(x) = x^2 + sin(x)
    desmos   Desmos (LaTeX it reads)           f\\left(x\\right)=x^{2}+\\sin\\left(x\\right)
    google   a Google search link (a graph)    https://www.google.com/search?q=x^2+sin(x)
    unicode  text for a chat or a note         f(x) = x² + sin(x)
    word     Word's equation editor (UnicodeMath)  f(x) = x^2 + sin(x)
    js       JavaScript                        const f = (x) => x ** 2 + Math.sin(x);

text is a name (a function or variable of yours), a definition line, an
expression or an equation `lhs = rhs` in x and y. graph says the text
comes from the Graph's list: there a text without '=' is `y = text`.
The variables and functions it uses go first, as their own lines (the
owner's choice ค); the Wolfram|Alpha link keeps no state, so there they
are put in as values and bodies, in plain maths (Wolfram|Alpha did not
understand a long input in Wolfram Language). The angle setting is
followed: in degrees sin(x) is Sin[x*Degree], sind(x), np.sin(np.radians(x))
and sin(x*pi/180) in the link.
A name or operation another program has no counterpart for is refused
(CalcError "Can't write fv() in MATLAB"), never guessed.

Added 2026-12-16 (owner: 1-4 of the proposal). Excel keeps no names, so
both Excel forms put values and bodies in, as the Wolfram|Alpha link
does; the cells form reads x, y (or a function's own parameters, in
order) from A1, B1, ...; the LAMBDA form makes a function to name in
the Name Manager. Excel's unary minus binds tighter than ^, so -x^2 is
written -(x^2); {...} takes numbers only; no complex numbers. Desmos has
one-letter names (rate is r_{ate}), no matrices and no gamma ((x-1)!).
GeoGebra writes degrees with ° and its definitions one line each.
Desmos and GeoGebra take no formula in a link: their text is pasted.
The LAMBDA form calls itself on A1, B1, ... (=LAMBDA(x, ...)(A1)): Google
Sheets refuses a LAMBDA left uncalled in a cell (owner's test
2026-12-16); for the Name Manager or Named functions drop the call.

Added 2026-12-16 (owner: 5, 6, 7): Unicode text (superscripts, √, π),
Word's UnicodeMath (matrices as ■(1&2@3&4)), JavaScript (Math.*; no
lists, matrices, gamma or complex numbers; % made a floored mod). A
Microsoft Math Solver link was dropped: the site was retired 2025-07-07
(its links answer 404).

From the owner's tests 2026-12-16: the Google link writes a function as
f(x) = ... (Google draws nothing without it); LaTeX of several lines is
an aligned block (one line ran them together); GeoGebra's several lines
go in one Execute({"...", "..."}) (its Input bar takes one line).

From Claude's run on the sites 2026-12-16 (owner: test them all): Google's
calculator keeps its own Rad/Deg button, so its link writes the unit in
every sin, cos and tan (sin(2 rad), sin(30 degrees)) and refuses arcsin
and the like (they answer in that button's unit); Google reads gamma(x)
as Euler's constant times x, so it writes (x - 1)! as Desmos does.
Octave's round takes one value and has no fimplicit: round(x, n) is
round(x*10^n)/10^n there and in JavaScript, and an equation is drawn with
ezplot (MATLAB has it too).
"""

import keyword
import re
import urllib.parse

import mpmath

from .errors import CalcError
from .functions import Functions
from .matrix import Matrix
from .parser import parse, parse_line

FORMS = {"wolfram": "Wolfram Language", "wa": "Wolfram|Alpha", "matlab": "MATLAB", "python": "Python",
         "latex": "LaTeX", "excel": "Excel", "lambda": "Excel", "geogebra": "GeoGebra", "desmos": "Desmos",
         "google": "Google", "unicode": "Unicode text", "word": "Word", "js": "JavaScript"}
WA_URL = "https://www.wolframalpha.com/input?i="
GOOGLE_URL = "https://www.google.com/search?q="
STYLES = {"google": "wa", "geogebra": "wa", "desmos": "latex", "lambda": "excel", "unicode": "wa", "word": "wa"}
SUPERSCRIPT = str.maketrans("0123456789-+()nixy", "⁰¹²³⁴⁵⁶⁷⁸⁹⁻⁺⁽⁾ⁿⁱˣʸ")
SUPERSCRIBED = re.compile(r"[0-9nixy()+-]+\Z")    # the form each is written like
EXCEL_CELL = re.compile(r"([a-z]{1,3}\d+|r\d*c\d*|r|c)\Z", re.IGNORECASE)    # names Excel reads as a cell
EXCEL_NUMBER = re.compile(r"-?[\d.]+(e[-+]?\d+)?\Z", re.IGNORECASE)
PLOT_RANGE = 10    # Plot and ContourPlot from -10 to 10
PLOT_POINTS = 400
NAME = re.compile(r"[A-Za-z_]\w*\Z")
TRIG = ("sin", "cos", "tan")
ARC = ("asin", "acos", "atan")
ANGLE_TURN = {"deg": "180", "grad": "200"}

# Prec levels: higher binds tighter
ADD, MUL, NEG, POW, POST, ATOM = 1, 2, 3, 4, 5, 6

WOLFRAM_NAMES = {"sqrt": "Sqrt", "abs": "Abs", "exp": "Exp", "ln": "Log", "log10": "Log10",
                 "sin": "Sin", "cos": "Cos", "tan": "Tan", "asin": "ArcSin", "acos": "ArcCos",
                 "atan": "ArcTan", "sinh": "Sinh", "cosh": "Cosh", "tanh": "Tanh", "asinh": "ArcSinh",
                 "acosh": "ArcCosh", "atanh": "ArcTanh", "gamma": "Gamma", "erf": "Erf", "erfc": "Erfc",
                 "ceil": "Ceiling", "floor": "Floor", "round": "Round"}
MATLAB_NAMES = {"sqrt": "sqrt", "abs": "abs", "exp": "exp", "ln": "log", "log10": "log10",
                "sin": "sin", "cos": "cos", "tan": "tan", "asin": "asin", "acos": "acos", "atan": "atan",
                "sinh": "sinh", "cosh": "cosh", "tanh": "tanh", "asinh": "asinh", "acosh": "acosh",
                "atanh": "atanh", "gamma": "gamma", "erf": "erf", "erfc": "erfc", "ceil": "ceil",
                "floor": "floor", "round": "round"}
PYTHON_NAMES = {"sqrt": "np.sqrt", "abs": "np.abs", "exp": "np.exp", "ln": "np.log", "log10": "np.log10",
                "sin": "np.sin", "cos": "np.cos", "tan": "np.tan", "asin": "np.arcsin", "acos": "np.arccos",
                "atan": "np.arctan", "sinh": "np.sinh", "cosh": "np.cosh", "tanh": "np.tanh",
                "asinh": "np.arcsinh", "acosh": "np.arccosh", "atanh": "np.arctanh",
                "gamma": "special.gamma", "erf": "special.erf", "erfc": "special.erfc", "ceil": "np.ceil",
                "floor": "np.floor", "round": "np.round"}
EXCEL_NAMES = {"sqrt": "SQRT", "abs": "ABS", "exp": "EXP", "ln": "LN", "log10": "LOG10", "sin": "SIN",
               "cos": "COS", "tan": "TAN", "asin": "ASIN", "acos": "ACOS", "atan": "ATAN", "sinh": "SINH",
               "cosh": "COSH", "tanh": "TANH", "asinh": "ASINH", "acosh": "ACOSH", "atanh": "ATANH",
               "gamma": "GAMMA", "erf": "ERF", "erfc": "ERFC", "ceil": "CEILING.MATH", "floor": "FLOOR.MATH",
               "round": "ROUND"}
GEOGEBRA_NAMES = {"sqrt": "sqrt", "abs": "abs", "exp": "exp", "ln": "ln", "log10": "lg", "sin": "sin",
                  "cos": "cos", "tan": "tan", "asin": "arcsin", "acos": "arccos", "atan": "arctan",
                  "sinh": "sinh", "cosh": "cosh", "tanh": "tanh", "asinh": "asinh", "acosh": "acosh",
                  "atanh": "atanh", "gamma": "gamma", "erf": "erf", "ceil": "ceil", "floor": "floor",
                  "round": "round"}
UNICODE_NAMES = {"exp": "exp", "ln": "ln", "log10": "log₁₀", "sin": "sin", "cos": "cos", "tan": "tan",
                 "asin": "arcsin", "acos": "arccos", "atan": "arctan", "sinh": "sinh", "cosh": "cosh",
                 "tanh": "tanh", "asinh": "arsinh", "acosh": "arcosh", "atanh": "artanh", "gamma": "Γ",
                 "erf": "erf", "erfc": "erfc", "round": "round"}
WORD_NAMES = {**UNICODE_NAMES, "log10": "log_10"}
JS_NAMES = {"sqrt": "Math.sqrt", "abs": "Math.abs", "exp": "Math.exp", "ln": "Math.log", "log10": "Math.log10",
            "sin": "Math.sin", "cos": "Math.cos", "tan": "Math.tan", "asin": "Math.asin", "acos": "Math.acos",
            "atan": "Math.atan", "sinh": "Math.sinh", "cosh": "Math.cosh", "tanh": "Math.tanh",
            "asinh": "Math.asinh", "acosh": "Math.acosh", "atanh": "Math.atanh", "ceil": "Math.ceil",
            "floor": "Math.floor", "round": "Math.round"}
WA_NAMES = {"sqrt": "sqrt", "abs": "abs", "exp": "exp", "ln": "ln", "log10": "log10", "sin": "sin",
            "cos": "cos", "tan": "tan", "asin": "arcsin", "acos": "arccos", "atan": "arctan", "sinh": "sinh",
            "cosh": "cosh", "tanh": "tanh", "asinh": "arcsinh", "acosh": "arccosh", "atanh": "arctanh",
            "gamma": "gamma", "erf": "erf", "erfc": "erfc", "ceil": "ceiling", "floor": "floor",
            "round": "round"}
LATEX_NAMES = {"exp": "\\exp", "ln": "\\ln", "log10": "\\log_{10}", "sin": "\\sin", "cos": "\\cos",
               "tan": "\\tan", "asin": "\\arcsin", "acos": "\\arccos", "atan": "\\arctan", "sinh": "\\sinh",
               "cosh": "\\cosh", "tanh": "\\tanh", "asinh": "\\operatorname{arsinh}",
               "acosh": "\\operatorname{arcosh}", "atanh": "\\operatorname{artanh}", "gamma": "\\Gamma",
               "erf": "\\operatorname{erf}", "erfc": "\\operatorname{erfc}", "round": "\\operatorname{round}"}
DESMOS_NAMES = {**{k: v for k, v in LATEX_NAMES.items() if k not in ("gamma", "erfc", "log10")},
                "log10": "\\log", "asinh": "\\operatorname{arcsinh}", "acosh": "\\operatorname{arccosh}",
                "atanh": "\\operatorname{arctanh}", "ceil": "\\operatorname{ceil}",
                "floor": "\\operatorname{floor}"}
# Matrix functions (owner 2026-12-08); latex inv and transpose are marks, not names
MATRIX_NAMES = {
    "wolfram": {"inv": "Inverse", "det": "Det", "transpose": "Transpose", "trace": "Tr", "rank": "MatrixRank",
                "eig": "Eigenvalues"},
    "wa": {"inv": "inv", "det": "det", "transpose": "transpose", "trace": "trace", "rank": "rank",
           "eig": "eigenvalues"},
    "matlab": {"inv": "inv", "det": "det", "transpose": "transpose", "trace": "trace", "rank": "rank",
               "eig": "eig"},
    "python": {"inv": "np.linalg.inv", "det": "np.linalg.det", "transpose": "np.transpose", "trace": "np.trace",
               "rank": "np.linalg.matrix_rank", "eig": "np.linalg.eigvals"},
    "latex": {"inv": "", "det": "\\det", "transpose": "", "trace": "\\operatorname{tr}",
              "rank": "\\operatorname{rank}", "eig": "\\operatorname{eig}"},
    "excel": {"inv": "MINVERSE", "det": "MDETERM", "transpose": "TRANSPOSE"},
    "lambda": {"inv": "MINVERSE", "det": "MDETERM", "transpose": "TRANSPOSE"},
    "geogebra": {"inv": "Invert", "det": "Determinant", "transpose": "Transpose"},
    "desmos": {},
}
MATRIX_NAMES["google"] = MATRIX_NAMES["wa"]
MATRIX_NAMES["unicode"] = {"inv": "inv", "det": "det", "transpose": "transpose", "trace": "tr", "rank": "rank",
                           "eig": "eig"}
MATRIX_NAMES["word"] = MATRIX_NAMES["unicode"]
MATRIX_NAMES["js"] = {}
JS_RESERVED = {"var", "let", "const", "new", "this", "in", "of", "do", "if", "for", "case", "void", "with",
               "yield", "class", "delete", "typeof", "return", "switch", "function", "default", "Math"}
WOLFRAM_RESERVED ={"c", "d", "e", "i", "k", "n", "o"}    # one-letter names Wolfram keeps


def is_form(word):
    return word.lower() in FORMS


def export(engine, form, text, graph=False):
    """The text written in form; raises CalcError naming what cannot be written."""
    key = form.lower()
    if key not in FORMS:
        raise CalcError(f"Unknown form '{form}': {', '.join(FORMS)}")
    text = text.strip()
    if text == "":
        raise CalcError("Type a name or a formula to write")
    return Writer(engine, key).write(text, graph)


class Writer:
    """Writes one text in one form, with the definitions it uses."""

    def __init__(self, engine, form):
        self.engine = engine
        self.form = form
        self.style = STYLES.get(form, form)
        self.inline = form in ("wa", "google", "excel", "lambda")
        self.pretty = form in ("unicode", "word")
        self.ggb = form == "geogebra"
        self.desmos = form == "desmos"
        self.cells = {"x": "A1", "y": "B1"}    # the Excel cells form: a parameter's cell
        self.axes = []    # the LAMBDA form: x and y read, for its parameters
        self.lambda_call = ""    # (A1, B1): the LAMBDA called on cells
        self.angle = engine.settings.angle
        self.builtins = Functions(self.angle, engine.settings.word_size)
        self.needs = set()    # python imports: np, special, plt
        self.used_vars = []    # lower-case names, in order of first use
        self.used_fns = []    # lower-case names, a function after the ones it calls

    #==================================================================
    #  BLOCK 1 — Reading : what the text is
    #==================================================================
    def write(self, text, graph):
        is_function = lambda name: self.engine.is_function(name, self.builtins)
        if NAME.match(text):
            key = text.lower()
            if key in self.engine.functions:
                return self.lines(self.function_line(key), [key])
            if key in self.engine.variables:
                return self.lines(self.variable_line(key), [], own_var=key)
            if key in ("pi", "e"):
                return self.lines(self.expression(("name", key), set()), [])
            if not graph:
                raise CalcError(f"Unknown name '{text}'")
        if "=" not in text:
            if graph:
                return self.equation(("name", "y"), parse(text, is_function))
            tree = parse(text, is_function)
            self.collect(tree, set())
            return self.lines(self.expression(tree, set()), [])
        try:
            tree = parse_line(text, is_function)
        except CalcError:
            tree = None
        if tree is not None and tree[0] == "define" and not graph:
            _, name, params, body = tree
            self.collect(body, {p.lower() for p in params})
            return self.lines(self.define_line(name, params, body), [])
        if tree is not None and tree[0] == "assign" and not graph:
            _, name, body = tree
            free = self.free_axes(body)
            if not free:
                self.collect(body, set())
                return self.lines(self.assign_line(name, self.expression(body, set())), [])
        sides = text.split("=")
        if len(sides) != 2 or not sides[0].strip() or not sides[1].strip():
            raise CalcError("An equation needs one '=' with something on both sides")
        return self.equation(parse(sides[0], is_function), parse(sides[1], is_function))

    def free_axes(self, node):
        """x and y read in a tree that are not variables of yours."""
        return {n for n in self.engine.names_in(node) if n in ("x", "y") and n not in self.engine.variables}

    def collect(self, node, params):
        """Notes the variables and functions a tree uses; refuses unknown names."""
        if isinstance(node, list):
            for child in node:
                self.collect(child, params)
            return
        if not isinstance(node, tuple):
            return
        kind = node[0]
        if kind == "name":
            key = node[1].lower()
            if key in params or key in ("pi", "e", "i", "j"):
                return
            if key in self.engine.variables:
                if key not in self.used_vars:
                    self.used_vars.append(key)
                return
            if key in ("x", "y"):
                return
            raise CalcError(f"Unknown name '{node[1]}'")
        if kind == "call":
            key = node[1].lower()
            if key in self.engine.functions and key not in self.used_fns:
                fn = self.engine.functions[key]
                self.collect(fn.body, {p.lower() for p in fn.params})
                if key not in self.used_fns:
                    self.used_fns.append(key)
            self.collect(node[2], params)
            return
        for child in node[1:]:
            self.collect(child, params)

    #==================================================================
    #  BLOCK 2 — Lines : definitions first, then the text
    #==================================================================
    def lines(self, last, extra_fns, own_var=None):
        """The used definitions' lines, then last; extra_fns are already in used_fns order."""
        out = []
        if not self.inline:
            for key in self.used_vars:
                if key != own_var:
                    out.append(self.variable_line(key))
            for key in self.used_fns:
                if key not in extra_fns:
                    fn = self.engine.functions[key]
                    out.append(self.define_line(fn.name, fn.params, fn.body))
        out.append(last)
        if self.style == "latex" and not self.desmos and len(out) > 1:
            rows = [line.replace(" = ", " &= ", 1) if " = " in line else "& " + line for line in out]
            return "\\begin{aligned}\n" + " \\\\\n".join(rows) + "\n\\end{aligned}"
        if self.ggb and len(out) > 1:
            return "Execute({" + ", ".join('"' + line + '"' for line in out) + "})"    # one line for the Input bar
        text = "\n".join(self.imports() + out)
        if self.form == "wa":
            return WA_URL + urllib.parse.quote_plus(text)
        if self.form == "google":
            return GOOGLE_URL + urllib.parse.quote_plus(text)
        if self.style == "excel":
            if self.form == "lambda" and self.axes and not text.startswith("LAMBDA("):
                text = f"LAMBDA({', '.join(self.axes)}, {text})"
                self.lambda_call = "(" + ", ".join(self.cell(i) for i in range(len(self.axes))) + ")"
            if self.form == "lambda" and text.startswith("LAMBDA("):
                text += self.lambda_call    # Sheets wants a LAMBDA called in a cell
            return "=" + text
        return text

    def imports(self):
        if self.style != "python":
            return []
        out = []
        if "np" in self.needs:
            out.append("import numpy as np")
        if "special" in self.needs:
            out.append("from scipy import special")
        if "plt" in self.needs:
            out.append("import matplotlib.pyplot as plt")
        return out + ([""] if out else [])

    def variable_line(self, key):
        name, value = self.engine.variables[key]
        return self.assign_line(name, self.value_text(value, name))

    def assign_line(self, name, value_text):
        self.check_name(name)
        if self.inline:
            return value_text
        if self.style == "latex":
            return f"{self.latex_name(name)} = {value_text}"
        if self.style == "js":
            return f"const {name} = {value_text};"
        end = ";" if self.style in ("matlab", "wolfram") else ""
        return f"{name} = {value_text}{end}"

    def function_line(self, key):
        fn = self.engine.functions[key]
        params = {p.lower() for p in fn.params}
        self.collect(fn.body, params)
        if key in self.used_fns:
            self.used_fns.remove(key)
        self.used_fns.append(key)
        return self.define_line(fn.name, fn.params, fn.body)

    def define_line(self, name, params, body):
        self.check_name(name)
        for param in params:
            self.check_name(param)
        own = {p.lower() for p in params}
        if self.form == "excel":
            self.cells = {p.lower(): self.cell(i) for i, p in enumerate(params)}
        if self.form == "google":
            return f"{name}({', '.join(params)}) = {self.expression(body, own)}"    # Google draws f(x) = ...
        if self.form == "lambda":
            for param in params:
                if EXCEL_CELL.match(param):
                    raise CalcError(f"Can't write {param} in Excel: it reads as a cell")
            self.lambda_call = "(" + ", ".join(self.cell(i) for i in range(len(params))) + ")"
            return f"LAMBDA({', '.join(params)}, {self.expression(body, own)})"
        if self.inline:
            return self.expression(body, own)
        text = self.expression(body, own)
        if self.style == "wolfram":
            return f"{name}[{', '.join(p + '_' for p in params)}] := {text}"
        if self.style == "matlab":
            return f"{name} = @({', '.join(params)}) {text};"
        if self.style == "python":
            return f"def {name}({', '.join(params)}):\n    return {text}\n"
        if self.ggb or self.pretty:
            return f"{name}({', '.join(params)}) = {text}"
        if self.style == "js":
            return f"const {name} = ({', '.join(params)}) => {text};"
        return f"{self.latex_name(name)}\\left({', '.join(self.latex_name(p) for p in params)}\\right) = {text}"

    def equation(self, lhs, rhs):
        """A Graph equation: y = f(x) plots f, any other draws lhs = rhs."""
        self.collect(lhs, {"x", "y"})
        self.collect(rhs, {"x", "y"})
        if not set(self.engine.names_in(("bin", "-", lhs, rhs))) & {"x", "y"}:
            raise CalcError("An equation needs x or y")
        plain = lhs == ("name", "y") and "y" not in self.free_axes(rhs)
        left = self.expression(lhs, {"x", "y"})
        right = self.expression(rhs, {"x", "y"})
        r = PLOT_RANGE
        if self.style == "excel":
            if not plain:
                raise CalcError("Can't write an equation in Excel: only y = a formula in x")
            if self.form == "excel":
                return self.lines(right, [])
            self.lambda_call = "(A1)"
            return self.lines(f"LAMBDA(x, {right})", [])
        if self.ggb or self.pretty:
            return self.lines(f"y = {right}" if plain else f"{left} = {right}", [])
        if self.style == "js":
            if plain:
                return self.lines(f"const y = (x) => {right};", [])
            return self.lines(f"const curve = (x, y) => {left} - {self.wrap_side(rhs, right)};    // 0 on the curve", [])
        if self.form == "google":
            return self.lines(f"f(x) = {right}" if plain else f"{left} = {right}", [])
        if self.style == "latex":
            return self.lines(f"{left} = {right}", [])
        if self.style == "wa":
            return self.lines(f"plot {right}" if plain else f"plot {left} = {right}", [])
        if self.style == "wolfram":
            if plain:
                return self.lines(f"Plot[{right}, {{x, -{r}, {r}}}]", [])
            return self.lines(f"ContourPlot[{left} == {right}, {{x, -{r}, {r}}}, {{y, -{r}, {r}}}]", [])
        if self.style == "matlab":
            if plain:
                return self.lines(f"fplot(@(x) {right})", [])
            return self.lines(f"ezplot(@(x, y) {left} - {self.wrap_side(rhs, right)})", [])    # Octave has no fimplicit
        self.needs.update(("np", "plt"))
        space = f"np.linspace(-{r}, {r}, {PLOT_POINTS})"
        if plain:
            return self.lines(f"x = {space}\nplt.plot(x, {right} + 0*x)\nplt.show()", [])
        return self.lines(f"x, y = np.meshgrid({space}, {space})\n"
                          f"plt.contour(x, y, {left} - {self.wrap_side(rhs, right)}, [0])\nplt.show()", [])

    def wrap_side(self, node, text):
        """The right side after a minus: in brackets unless it binds tighter."""
        return self.paren(text) if self.node(node, {"x", "y"})[1] <= ADD or node[0] == "neg" else text

    #==================================================================
    #  BLOCK 3 — Names and values
    #==================================================================
    @staticmethod
    def cell(index):
        """A1, B1, ... for the index-th parameter."""
        if index >= 26:
            raise CalcError("Can't write more than 26 parameters in Excel cells")
        return chr(ord("A") + index) + "1"

    def check_name(self, name):
        if self.style == "wolfram" and not self.inline:
            if "_" in name:
                raise CalcError(f"Can't write {name} in Wolfram Language: '_' has a meaning there")
            if name.lower() in WOLFRAM_RESERVED and len(name) == 1 and name.isupper():
                raise CalcError(f"Can't write {name} in Wolfram Language: the name is taken")
        if self.style == "python" and keyword.iskeyword(name):
            raise CalcError(f"Can't write {name} in Python: it is a keyword")
        if self.style == "js" and name in JS_RESERVED:
            raise CalcError(f"Can't write {name} in JavaScript: it is a keyword")

    def latex_name(self, name):
        if self.desmos:
            plain = name.replace("_", "")
            return plain if len(plain) == 1 else f"{plain[0]}_{{{plain[1:]}}}"    # Desmos names are one letter
        text = name.replace("_", "\\_")
        return text if len(name) == 1 else f"\\mathrm{{{text}}}"

    def value_text(self, value, name):
        """A variable's value as a literal of the form."""
        if isinstance(value, Matrix):
            rows = [[self.value_text(cell, name) for cell in row] for row in value.rows]
            return self.grid_text(rows, not value.flat)
        if isinstance(value, mpmath.mpc) and value.imag != 0:
            if self.style in ("excel", "js"):
                raise CalcError(f"Can't write a complex number in {FORMS[self.form]}")
            real = self.number_text(value.real)
            imag = self.number_text(abs(value.imag))
            sign = "-" if value.imag < 0 else "+"
            unit = {"wolfram": "*I", "wa": "i", "matlab": "i", "python": "j", "latex": "i"}[self.style]
            return f"{real} {sign} {imag}{unit}"
        if isinstance(value, mpmath.mpc):
            value = value.real
        if not isinstance(value, mpmath.mpf):
            raise CalcError(f"Can't write {name}: it is not a number")
        return self.number_text(value)

    def number_text(self, value):
        digits = self.engine.settings.precision
        if mpmath.isinf(value) or mpmath.isnan(value):
            raise CalcError("Can't write a number that is not finite")
        if value == mpmath.floor(value) and abs(value) < mpmath.mpf(10) ** 15:
            text = str(int(value))
        else:
            text = mpmath.nstr(value, digits, strip_zeros=True)
        return self.literal(text)

    def literal(self, text):
        """A decimal literal, its exponent as the form writes one."""
        match = re.fullmatch(r"(-?[\d.]+)[eE]([-+]?\d+)", text)
        if not match:
            return text
        mantissa, power = match.group(1), int(match.group(2))
        if self.style == "wolfram":
            return f"{mantissa}*^{power}"
        if self.style == "latex":
            return f"{mantissa} \\times 10^{{{power}}}"
        if self.form == "unicode":
            return f"{mantissa}×10{str(power).translate(SUPERSCRIPT)}"
        if self.form == "word":
            return f"{mantissa}×10^{power}" if power >= 0 else f"{mantissa}×10^({power})"
        if self.style == "wa":
            return f"({mantissa}*10^({power}))"
        return f"{mantissa}e{power}"

    #==================================================================
    #  BLOCK 4 — Expressions
    #==================================================================
    def expression(self, node, params):
        return self.node(node, params)[0]

    def node(self, node, params):
        """(text, level) of one tree node."""
        kind = node[0]
        if kind == "num":
            _, text, base = node
            return (self.literal(text) if base == 10 else str(int(text, base))), ATOM
        if kind == "imag":
            if self.style in ("excel", "js"):
                raise CalcError(f"Can't write a complex number in {FORMS[self.form]}")
            unit = {"wolfram": "*I", "wa": "i", "matlab": "i", "python": "j", "latex": "i"}[self.style]
            return f"{node[1]}{unit}", (MUL if self.style == "wolfram" else ATOM)
        if kind == "name":
            return self.name(node[1], params), ATOM
        if kind == "neg" or kind == "pos":
            text, level = self.node(node[1], params)
            if level < NEG or (self.style in ("excel", "js") and level == POW):    # Excel: -2^2 is 4; JS refuses -2 ** 2
                text = self.paren(text)
            return (f"-{text}" if kind == "neg" else text), NEG
        if kind == "post":
            return self.postfix(node[1], node[2], params)
        if kind == "mul":
            return self.binary("*", node[1], node[2], params, implicit=True)
        if kind == "bin":
            return self.binary(node[1], node[2], node[3], params)
        if kind == "call":
            return self.call(node[1], node[2], params)
        if kind == "list":
            grid = self.is_grid(node)
            rows = [item[1] for item in node[1]] if grid else [node[1]]
            return self.grid_text([[self.expression(c, params) for c in row] for row in rows], grid), ATOM
        what = {"ref": "$n", "date": "a date", "duration": "a duration", "str": "a text",
                "conv": "a unit conversion", "fmt": "a format tag", "rnw": "a roman or word number"}
        raise CalcError(f"Can't write {what.get(kind, kind)} in {FORMS[self.form]}")

    def paren(self, text):
        return f"\\left({text}\\right)" if self.style == "latex" else f"({text})"

    def name(self, name, params):
        key = name.lower()
        if self.style == "excel" and (key in params or key in ("x", "y")) and key not in self.engine.variables:
            if self.form == "excel":
                if key not in self.cells:
                    raise CalcError(f"Can't write {name} in Excel cells")
                return self.cells[key]
            if key not in params and key not in self.axes:
                self.axes.append(key)
            return name
        if key in params:
            return self.latex_name(name) if self.style == "latex" else name
        if key == "pi":
            if self.pretty:
                return "π"
            return {"wolfram": "Pi", "wa": "pi", "matlab": "pi", "python": self.np("pi") if self.style == "python" else "",
                    "latex": "\\pi", "excel": "PI()", "js": "Math.PI"}[self.style]
        if key == "e" and key not in self.engine.variables:
            return {"wolfram": "E", "wa": "e", "matlab": "exp(1)", "python": self.np("e") if self.style == "python" else "",
                    "latex": "e", "excel": "EXP(1)", "js": "Math.E"}[self.style]
        if key in ("i", "j") and key not in self.engine.variables:
            if self.style in ("excel", "js"):
                raise CalcError(f"Can't write a complex number in {FORMS[self.form]}")
            return {"wolfram": "I", "wa": "i", "matlab": "1i", "python": "1j", "latex": "i"}[self.style]
        if self.inline and key in self.engine.variables:
            display, value = self.engine.variables[key]
            text = self.value_text(value, display)
            if isinstance(value, Matrix):
                return text
            return self.paren(text) if text.startswith("-") or " " in text else text
        if key in self.engine.variables:
            return self.latex_name(self.engine.variables[key][0]) if self.style == "latex" else self.engine.variables[key][0]
        return self.latex_name(name) if self.style == "latex" else name

    def np(self, name):
        self.needs.add("np")
        return f"np.{name}"

    def binary(self, op, left, right, params, implicit=False):
        lt, ll = self.node(left, params)
        rt, rl = self.node(right, params)
        if op == "*" and self.shape(left, params) and self.shape(right, params):
            if self.style == "matlab" and self.shape(right, params) == "list":
                rt, rl = (rt if rl == ATOM else self.paren(rt)) + ".'", ATOM    # a list on the right is a column
            return self.matrix_product(lt, ll, rt, rl, right), MUL
        if op == "^" and self.shape(left, params) == "matrix":
            if right == ("neg", ("num", "1", 10)):
                return self.matrix_call("inv", "inv", [left], params)
            return self.matrix_power(lt, ll, rt, rl)
        if op in ("+", "-"):
            lt = self.paren(lt) if ll < ADD else lt
            rt = self.paren(rt) if rl <= ADD or right[0] == "neg" else rt
            return f"{lt} {op} {rt}", ADD
        if op == "^":
            if self.style == "latex":
                lt = self.paren(lt) if ll <= POW else lt
                return f"{lt}^{{{rt}}}", POW
            lt = self.paren(lt) if ll <= POW else lt
            rt = self.paren(rt) if rl <= POW else rt
            raw = self.expression(right, params)
            if self.form == "unicode" and len(raw) <= 4 and SUPERSCRIBED.match(raw.replace(" ", "")):
                return f"{lt}{raw.replace(' ', '').translate(SUPERSCRIPT)}", POW    # x⁻¹, x²
            sym = {"wolfram": "^", "wa": "^", "matlab": ".^", "python": "**", "excel": "^", "js": " ** "}[self.style]
            return f"{lt}{sym}{rt}", POW
        if op == "mod":
            if self.desmos:
                return f"\\operatorname{{mod}}\\left({self.expression(left, params)}, {self.expression(right, params)}\\right)", ATOM
            if self.style == "latex":
                lt = self.paren(lt) if ll < MUL else lt
                rt = self.paren(rt) if rl <= MUL else rt
                return f"{lt} \\bmod {rt}", MUL
            if self.ggb:
                a = lt if ll >= MUL else self.paren(lt)
                b = rt if rl > MUL else self.paren(rt)
                return f"{a} - {b}*floor({a}/{b})", ADD    # GeoGebra's Graphing app has no Mod
            if self.style == "js":
                a = lt if ll >= MUL else self.paren(lt)
                b = rt if rl > MUL else self.paren(rt)
                return f"(({a} % {b}) + {b}) % {b}", ATOM    # a floored mod, as SoftCalc's
            name = {"wolfram": "Mod", "wa": "mod", "matlab": "mod", "python": self.np("mod") if self.style == "python" else "",
                    "excel": "MOD"}[self.style]
            return self.call_text(name, [self.expression(left, params), self.expression(right, params)]), ATOM
        if op == "/" and self.style == "latex":
            return f"\\frac{{{self.expression(left, params)}}}{{{self.expression(right, params)}}}", POW    # a power's base gets brackets
        lt = self.paren(lt) if ll < MUL else lt
        rt = self.paren(rt) if rl <= MUL or right[0] == "neg" else rt
        if self.style == "latex":
            sym = " " if implicit else " \\cdot "
        else:
            sym = {"wolfram": "*", "wa": "*", "matlab": ".*" if op == "*" else "./", "python": op}.get(self.style, op)
            if self.style in ("wolfram", "wa"):
                sym = op
            if self.style == "js":
                sym = f" {op} "
            if self.pretty and op == "*":
                sym = "" if implicit and left[0] == "num" and right[0] in ("name", "call") else "·"
        return f"{lt}{sym}{rt}", MUL

    def postfix(self, op, child, params):
        if op == "%":
            return self.binary("/", child, ("num", "100", 10), params)
        text, level = self.node(child, params)
        if self.style == "js":
            raise CalcError("Can't write ! in JavaScript: it has no gamma")
        if self.style in ("wolfram", "wa", "latex"):
            text = self.paren(text) if level < POST else text
            return f"{text}!", POST
        name = {"matlab": "gamma", "excel": "GAMMA"}.get(self.style, "special.gamma")
        if self.style == "python":
            self.needs.add("special")
        return self.call_text(name, [f"{self.expression(child, params)} + 1"]), ATOM

    def call_text(self, name, args):
        if self.style == "wolfram":
            return f"{name}[{', '.join(args)}]"
        if self.style == "latex":
            return f"{name}\\left({', '.join(args)}\\right)"
        return f"{name}({', '.join(args)})"

    def call(self, name, args, params):
        key = name.lower()
        if key in self.engine.functions:
            fn = self.engine.functions[key]
            if self.inline:
                return self.node(self.substitute(fn, args), params)
            texts = [self.expression(a, params) for a in args]
            shown = self.latex_name(fn.name) if self.style == "latex" else fn.name
            return self.call_text(shown, texts), ATOM
        if key in MATRIX_NAMES[self.form]:
            return self.matrix_call(key, name, args, params)
        table = {"wolfram": WOLFRAM_NAMES, "wa": WA_NAMES, "matlab": MATLAB_NAMES, "python": PYTHON_NAMES,
                 "latex": LATEX_NAMES, "excel": EXCEL_NAMES, "lambda": EXCEL_NAMES, "geogebra": GEOGEBRA_NAMES,
                 "desmos": DESMOS_NAMES, "google": WA_NAMES, "unicode": UNICODE_NAMES,
                 "word": WORD_NAMES, "js": JS_NAMES}[self.form]
        if self.pretty and key in ("sqrt", "abs", "ceil", "floor") and len(args) == 1:
            inner, level = self.node(args[0], params)
            if key == "sqrt":
                return ("√" + inner if level == ATOM and self.form == "unicode" else f"√({inner})"), ATOM
            marks = {"abs": "||", "ceil": "⌈⌉", "floor": "⌊⌋"}[key]
            return f"{marks[0]}{inner}{marks[1]}", ATOM
        if (self.desmos or self.form == "google") and key == "gamma" and len(args) == 1:
            inner = self.expression(args[0], params)
            if self.form == "google":
                return f"({inner} - 1)!", POST    # Google reads gamma(x) as Euler's constant times x
            return f"\\left({inner} - 1\\right)!", POST    # Desmos has no gamma; x! takes any x
        if key not in table and not (self.style == "latex" and key in ("sqrt", "abs", "ceil", "floor")):
            raise CalcError(f"Can't write {name}() in {FORMS[self.form]}")
        if key == "round" and len(args) > 1 and self.style == "wolfram":
            texts = [self.expression(a, params) for a in args]
            return f"Round[{texts[0]}, 10^-({texts[1]})]", ATOM
        if key == "round" and len(args) > 1 and self.style == "latex":
            texts = [self.expression(a, params) for a in args]
            return f"\\operatorname{{round}}\\left({texts[0]}, {texts[1]}\\right)", ATOM
        if key == "round" and len(args) == 2 and self.style in ("matlab", "js"):
            value, level = self.node(args[0], params)
            value = self.paren(value) if level < MUL else value
            digits = self.expression(args[1], params)
            digits = digits if digits.isdigit() else self.paren(digits)
            if self.style == "js":
                return f"Math.round({value} * 10 ** {digits}) / 10 ** {digits}", MUL
            return f"round({value}.*10.^{digits})./10.^{digits}", MUL    # Octave's round takes one value
        if len(args) != 1 and (key != "round" or self.form in ("wa", "google") or len(args) > 2):
            raise CalcError(f"{name}() takes one value")
        if key == "round" and self.style == "excel":
            texts = [self.expression(a, params) for a in args]
            return f"ROUND({texts[0]}, {texts[1] if len(texts) > 1 else 0})", ATOM
        if self.style == "latex":
            inner = self.expression(args[0], params)
            if key == "sqrt":
                return f"\\sqrt{{{inner}}}", ATOM
            if key == "abs":
                return f"\\left|{inner}\\right|", ATOM
            if key == "ceil" and not self.desmos:
                return f"\\left\\lceil {inner}\\right\\rceil", ATOM
            if key == "floor" and not self.desmos:
                return f"\\left\\lfloor {inner}\\right\\rfloor", ATOM
        if self.style == "python":
            self.needs.add("special" if table[key].startswith("special.") else "np")
        if self.form == "google" and key in TRIG:
            inner, level = self.node(args[0], params)
            inner = self.paren(inner) if level < ATOM else inner
            unit = {"rad": "rad", "deg": "degrees", "grad": "gradians"}[self.angle]
            return f"{table[key]}({inner} {unit})", ATOM    # Google's own Rad/Deg button does not count then
        if self.form == "google" and key in ARC:
            raise CalcError(f"Can't write {name}() in a Google link: Google answers it in its own Rad or Deg "
                            "setting; use the Wolfram|Alpha link")
        if self.angle != "rad" and key in TRIG:
            return self.trig(key, table[key], args[0], params), ATOM
        if self.angle != "rad" and key in ARC:
            return self.arc(key, table[key], args[0], params)
        return self.call_text(table[key], [self.expression(a, params) for a in args]), ATOM

    #==================================================================
    #  BLOCK 5 — Angles : degrees and grads as the setting says
    #==================================================================
    def trig(self, key, name, arg, params):
        inner, level = self.node(arg, params)
        if self.style == "matlab" and self.angle == "deg":
            return f"{key}d({inner})"
        if self.desmos:
            turn = ANGLE_TURN[self.angle]
            inner = self.paren(inner) if level < MUL else inner
            return f"{name}\\left({inner}\\cdot\\frac{{\\pi}}{{{turn}}}\\right)"
        if self.style == "excel":
            if self.angle == "deg":
                return f"{name}(RADIANS({self.expression(arg, params)}))"
            inner = self.paren(inner) if level < MUL else inner
            return f"{name}({inner}*PI()/{ANGLE_TURN[self.angle]})"
        if (self.ggb or self.pretty) and self.angle == "deg":
            inner = self.paren(inner) if level < ATOM else inner
            return f"{name}({inner}°)"
        if self.style == "js":
            inner = self.paren(inner) if level < MUL else inner
            return f"{name}({inner} * Math.PI / {ANGLE_TURN[self.angle]})"
        if self.style == "latex":
            mark = "^{\\circ}" if self.angle == "deg" else "^{\\mathrm{g}}"
            inner = self.paren(inner) if level < ATOM else inner
            return f"{name}\\left({inner}{mark}\\right)"
        turn = ANGLE_TURN[self.angle]
        inner = self.paren(inner) if level < MUL else inner
        if self.style == "wolfram":
            scale = "Degree" if self.angle == "deg" else f"Pi/{turn}"
            return f"{name}[{inner}*{scale}]"
        if self.style == "python":
            return f"{name}(np.radians({self.expression(arg, params)}))" if self.angle == "deg" \
                else f"{name}({inner}*np.pi/{turn})"
        return f"{name}({inner}*pi/{turn})"

    def arc(self, key, name, arg, params):
        inner = self.expression(arg, params)
        if self.style == "matlab" and self.angle == "deg":
            return f"{key}d({inner})", ATOM
        turn = ANGLE_TURN[self.angle]
        if self.desmos:
            return f"{self.call_text(name, [inner])}\\cdot\\frac{{{turn}}}{{\\pi}}", MUL
        if self.style == "excel":
            if self.angle == "deg":
                return f"DEGREES({name}({inner}))", ATOM
            return f"{name}({inner})*{turn}/PI()", MUL
        if self.ggb and self.angle == "deg":
            return f"{name}({inner})/°", MUL
        if self.pretty:
            return f"{name}({inner})·{turn}/π", MUL
        if self.style == "js":
            return f"{name}({inner}) * {turn} / Math.PI", MUL
        if self.style == "latex":
            return self.call_text(name, [inner]), ATOM
        turn = ANGLE_TURN[self.angle]
        if self.style == "wolfram":
            scale = "/Degree" if self.angle == "deg" else f"*{turn}/Pi"
            return f"{name}[{inner}]{scale}", MUL
        if self.style == "python":
            if self.angle == "deg":
                return f"np.degrees({name}({inner}))", ATOM
            return f"{name}({inner})*{turn}/np.pi", MUL
        return f"{name}({inner})*{turn}/pi", MUL

    #==================================================================
    #  BLOCK 6 — Matrices : lists, products, powers, matrix functions
    #==================================================================
    @staticmethod
    def is_grid(node):
        return all(isinstance(item, tuple) and item[0] == "list" for item in node[1])

    def grid_text(self, rows, grid):
        """A list (one row) or a matrix, as the form writes one."""
        if self.style == "js":
            raise CalcError(f"Can't write a {'matrix' if grid else 'list'} in JavaScript")
        if self.form == "unicode":
            return "[" + "; ".join(", ".join(row) for row in rows) + "]"
        if self.form == "word":
            if not grid:
                return "(" + ", ".join(rows[0]) + ")"
            return "(■(" + "@".join("&".join(row) for row in rows) + "))"
        if self.desmos:
            if grid:
                raise CalcError("Can't write a matrix in Desmos")
            return "\\left[" + ", ".join(rows[0]) + "\\right]"
        if self.style == "excel":
            if not all(EXCEL_NUMBER.match(cell) for row in rows for cell in row):
                raise CalcError("Can't write this in Excel: its {...} takes numbers only")
            return "{" + ";".join(",".join(row) for row in rows) + "}"
        if self.style in ("wolfram", "wa"):
            lines = ["{" + ", ".join(row) + "}" for row in rows]
            return "{" + ", ".join(lines) + "}" if grid else lines[0]
        if self.style == "matlab":
            return "[" + "; ".join(", ".join(row) for row in rows) + "]"
        if self.style == "python":
            self.needs.add("np")
            lines = ["[" + ", ".join(row) + "]" for row in rows]
            return "np.array(" + ("[" + ", ".join(lines) + "]" if grid else lines[0]) + ")"
        return "\\begin{pmatrix} " + " \\\\ ".join(" & ".join(row) for row in rows) + " \\end{pmatrix}"

    def shape(self, node, params):
        """'matrix', 'list' or None (a number, or cannot tell): what a tree gives."""
        kind = node[0]
        if kind == "list":
            return "matrix" if self.is_grid(node) else "list"
        if kind == "name":
            key = node[1].lower()
            if key in params or key not in self.engine.variables:
                return None
            value = self.engine.variables[key][1]
            if isinstance(value, Matrix):
                return "list" if value.flat else "matrix"
            return None
        if kind in ("neg", "pos"):
            return self.shape(node[1], params)
        if kind == "post":
            return self.shape(node[2], params)
        if kind in ("bin", "mul"):
            op, left, right = (node[1], node[2], node[3]) if kind == "bin" else ("*", node[1], node[2])
            sl, sr = self.shape(left, params), self.shape(right, params)
            if op == "^":
                return sl
            return "matrix" if "matrix" in (sl, sr) else sl or sr
        if kind == "call":
            key, args = node[1].lower(), node[2]
            if key in self.engine.functions:
                fn = self.engine.functions[key]
                return self.shape(self.substitute(fn, args), params)
            if key in ("inv", "transpose"):
                return "matrix"
            if key == "eig":
                return "list"
            if key in MATRIX_NAMES["wolfram"] or len(args) != 1:
                return None
            return self.shape(args[0], params)
        return None

    def matrix_product(self, lt, ll, rt, rl, right):
        lt = self.paren(lt) if ll < MUL else lt
        rt = self.paren(rt) if rl <= MUL or right[0] == "neg" else rt
        if self.style == "excel":
            return f"MMULT({self.strip(lt)}, {self.strip(rt)})"
        if self.desmos:
            raise CalcError("Can't write a matrix product in Desmos")
        sym = {"wolfram": ".", "wa": ".", "matlab": " * ", "python": " @ ", "latex": " "}[self.style]
        if self.ggb:
            sym = " * "
        if self.pretty:
            sym = "·"
        return f"{lt}{sym}{rt}"

    @staticmethod
    def strip(text):
        """A text without its outer brackets, when they close each other."""
        if text.startswith("(") and text.endswith(")"):
            depth = 0
            for index, char in enumerate(text):
                depth += char == "("
                depth -= char == ")"
                if depth == 0 and index < len(text) - 1:
                    return text
            return text[1:-1]
        return text

    def matrix_power(self, lt, ll, rt, rl):
        if self.style in ("excel", "js") or self.desmos:
            raise CalcError(f"Can't write a matrix power in {FORMS[self.form]}")
        if self.style == "wa" and self.form != "wa":
            lt = self.paren(lt) if ll <= POW else lt
            rt = self.paren(rt) if rl <= POW else rt
            return f"{lt}^{rt}", POW
        if self.style in ("wolfram", "wa"):
            return f"MatrixPower[{lt}, {rt}]", ATOM
        if self.style == "python":
            return f"np.linalg.matrix_power({lt}, {rt})", ATOM
        lt = self.paren(lt) if ll <= POW else lt
        if self.style == "latex":
            return f"{lt}^{{{rt}}}", POW
        rt = self.paren(rt) if rl <= POW else rt
        return f"{lt}^{rt}", POW

    def matrix_call(self, key, name, args, params):
        if len(args) != 1:
            raise CalcError(f"{name}() takes one value")
        inner, level = self.node(args[0], params)
        written = MATRIX_NAMES[self.form][key]
        if self.style == "latex" and key in ("inv", "transpose"):
            inner = self.paren(inner) if level < ATOM else inner
            mark = "-1" if key == "inv" else "\\mathsf{T}"
            return f"{inner}^{{{mark}}}", POW
        if self.style == "python":
            self.needs.add("np")
        return self.call_text(written, [inner]), ATOM

    #==================================================================
    #  BLOCK 7 — Inlining : a function's body with its arguments in place
    #==================================================================
    def substitute(self, fn, args):
        values = {p.lower(): a for p, a in zip(fn.params, args)}

        def walk(node):
            if isinstance(node, list):
                return [walk(n) for n in node]
            if not isinstance(node, tuple):
                return node
            if node[0] == "name" and node[1].lower() in values:
                return values[node[1].lower()]
            return tuple(walk(n) for n in node)
        return walk(fn.body)
