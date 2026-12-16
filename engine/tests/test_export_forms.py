"""tests/test_export_forms.py - Formulas written for other programs (export_forms.py, owner 2026-12-08)."""

import math
import types
import urllib.parse

import pytest

from softcalc_engine import export_forms
from softcalc_engine.engine import Engine
from softcalc_engine.errors import CalcError


def engine_with(*lines, angle="rad"):
    engine = Engine()
    engine.import_pcf("")
    engine.settings.angle = angle
    for line in lines:
        assert engine.evaluate(line).kind != "error", line
    return engine


def run_python(code, name, *args):
    """Runs the Python form with math standing in for NumPy and SciPy, and calls name."""
    np = types.SimpleNamespace(sqrt=math.sqrt, abs=abs, exp=math.exp, log=math.log, log10=math.log10,
                               sin=math.sin, cos=math.cos, tan=math.tan, arcsin=math.asin, arccos=math.acos,
                               arctan=math.atan, sinh=math.sinh, cosh=math.cosh, tanh=math.tanh,
                               arcsinh=math.asinh, arccosh=math.acosh, arctanh=math.atanh, ceil=math.ceil,
                               floor=math.floor, mod=lambda a, b: a % b, radians=math.radians,
                               degrees=math.degrees, pi=math.pi, e=math.e)
    special = types.SimpleNamespace(gamma=math.gamma, erf=math.erf, erfc=math.erfc)
    body = "\n".join(line for line in code.splitlines() if not line.startswith(("import ", "from ")))
    scope = {"np": np, "special": special}
    exec(body, scope)
    return scope[name](*args)


def test_function_with_what_it_uses():
    engine = engine_with("a=5", "g(t)=a*t+1", "f(x)=x^2+sin(x)+g(x)/3")
    assert export_forms.export(engine, "wolfram", "f") == (
        "a = 5;\ng[t_] := a*t + 1\nf[x_] := x^2 + Sin[x] + g[x]/3")
    assert export_forms.export(engine, "matlab", "f") == (
        "a = 5;\ng = @(t) a.*t + 1;\nf = @(x) x.^2 + sin(x) + g(x)./3;")
    assert export_forms.export(engine, "latex", "f").endswith(
        "f\\left(x\\right) &= x^{2} + \\sin\\left(x\\right) + \\frac{g\\left(x\\right)}{3}\n\\end{aligned}")


def test_wolfram_alpha_link_puts_values_and_bodies_in():
    engine = engine_with("a=-5", "g(t)=a*t+1", "f(x)=x^2+g(x)/3")
    link = export_forms.export(engine, "wa", "f")
    assert link.startswith(export_forms.WA_URL)
    assert urllib.parse.unquote_plus(link[len(export_forms.WA_URL):]) == "x^2 + ((-5)*x + 1)/3"


def test_wolfram_alpha_link_is_plain_maths():
    """Owner 2026-12-08: Wolfram|Alpha did not understand Sin[...*Degree] in a long input."""
    engine = engine_with("f(x)=(4*10/pi)*(sin(2pi*5x)+(1/3)*sin(6pi*5x))", angle="deg")
    text = lambda formula, graph=False: urllib.parse.unquote_plus(
        export_forms.export(engine, "wa", formula, graph)[len(export_forms.WA_URL):])
    assert text("f") == "4*10/pi*(sin(2*pi*(5*x)*pi/180) + 1/3*sin(6*pi*(5*x)*pi/180))"
    assert text("asin(0.5)+1.5e20+e^2+3!") == "arcsin(0.5)*180/pi + (1.5*10^(20)) + e^2 + 3!"
    assert text("x^2+y^2=4") == "plot x^2 + y^2 = 4"
    assert text("2^-x", graph=True) == "plot 2^(-x)"


@pytest.mark.parametrize("body", ["x^2+sin(x)-3x", "sqrt(abs(x))*exp(-x)/ln(x+2)", "2^-x+log10(x)",
                                  "(x+1)!+5%", "x mod 0.3 + cosh(x)", "-x^2+atan(x)*gamma(x+1)",
                                  "erf(x)+floor(10x)+ceil(x)"])
def test_python_form_gives_the_same_value(body):
    engine = engine_with(f"f(x)={body}")
    code = export_forms.export(engine, "python", "f")
    expected = float(engine.evaluate("f(0.7)").value)
    assert run_python(code, "f", 0.7) == pytest.approx(expected, rel=1e-12)


@pytest.mark.parametrize("angle", ["deg", "grad"])
def test_angles_follow_the_setting(angle):
    engine = engine_with("f(x)=sin(x)+acos(x/100)", angle=angle)
    code = export_forms.export(engine, "python", "f")
    expected = float(engine.evaluate("f(30)").value)
    assert run_python(code, "f", 30) == pytest.approx(expected, rel=1e-12)
    if angle == "deg":
        assert export_forms.export(engine, "matlab", "f") == "f = @(x) sind(x) + acosd(x./100);"
        assert export_forms.export(engine, "wolfram", "f") == "f[x_] := Sin[x*Degree] + ArcCos[x/100]/Degree"


def test_equations():
    engine = engine_with()
    assert export_forms.export(engine, "wolfram", "x^2+y^2=4") == (
        "ContourPlot[x^2 + y^2 == 4, {x, -10, 10}, {y, -10, 10}]")
    assert export_forms.export(engine, "matlab", "x^2+y^2=4+x") == "ezplot(@(x, y) x.^2 + y.^2 - (4 + x))"
    assert export_forms.export(engine, "matlab", "y=2^-x") == "fplot(@(x) 2.^(-x))"
    assert export_forms.export(engine, "wolfram", "x^2", graph=True) == "Plot[x^2, {x, -10, 10}]"
    assert "plt.contour(x, y, x**2 + y**2 - 4, [0])" in export_forms.export(engine, "python", "x^2+y^2=4")


def test_definition_lines_and_variables():
    engine = engine_with("a=2.5")
    assert export_forms.export(engine, "python", "a") == "a = 2.5"
    assert export_forms.export(engine, "matlab", "h(x,y)=a*x+y") == "a = 2.5;\nh = @(x, y) a.*x + y;"
    assert export_forms.export(engine, "wolfram", "b=a*2") == "a = 2.5;\nb = a*2;"
    assert export_forms.export(engine, "wolfram", "1.5e20*pi") == "1.5*^20*Pi"
    assert export_forms.export(engine, "latex", "1.5e20*pi") == "1.5 \\times 10^{20} \\cdot \\pi"


@pytest.mark.parametrize("form, text, message", [
    ("matlab", "fv(1, 2, 3)", "Can't write fv() in MATLAB"),
    ("wolfram", "z+1", "Unknown name 'z'"),
    ("python", "nosuch", "Unknown name 'nosuch'"),
    ("latex", "1 [ft->in]", "Can't write a unit conversion in LaTeX"),
    ("basic", "1", "Unknown form 'basic'"),
])
def test_refused(form, text, message):
    with pytest.raises(CalcError, match=message.replace("(", r"\(").replace(")", r"\)").replace("[", r"\[")):
        export_forms.export(engine_with(), form, text)


def test_qr_lines():
    engine = engine_with("f(x)=x^2+1")
    reply = engine.evaluate(":qr matlab f")
    assert reply.qr == {"text": "f = @(x) x.^2 + 1;"}
    assert reply.text == "QR code in MATLAB, 18 bytes"
    assert engine.evaluate(':qr "matlab"').qr == {"text": "matlab"}
    assert engine.evaluate(":qr python").text == "ERROR:Type a name or a formula after :qr python"


def test_server_operation():
    from softcalc_engine.server import Dispatcher
    d = Dispatcher()
    d.handle({"op": "eval", "input": "f(x)=x^2"})
    assert d.handle({"op": "export_form", "form": "wolfram", "text": "f"})["text"] == "f[x_] := x^2"
    assert d.handle({"op": "export_form", "form": "matlab", "text": "x^3", "graph": True})["text"] == "fplot(@(x) x.^3)"
    reply = d.handle({"op": "export_form", "form": "matlab", "text": "fv(1,2,3)"})
    assert reply["ok"] is False and reply["error"] == "Can't write fv() in MATLAB"


def test_equation_needs_an_axis():
    with pytest.raises(CalcError, match="An equation needs x or y"):
        export_forms.export(engine_with(), "matlab", "2*(5+1) = 12")


def test_matrices():
    """Owner 2026-12-08: inv([[pi,25,i],...]) was refused; NumPy output checked by hand against SoftCalc."""
    engine = engine_with("m=[[1,2],[3,4]]", "v=[1,2]")
    owner = "inv([[pi,25,i],[3,-i,2*pi],[7*e,sqrt(i),74]])"
    link = export_forms.export(engine, "wa", owner)
    assert urllib.parse.unquote_plus(link[len(export_forms.WA_URL):]) == (
        "inv({{pi, 25, i}, {3, -i, 2*pi}, {7*e, sqrt(i), 74}})")
    assert export_forms.export(engine, "wolfram", "m*m+2*m") == "m = {{1, 2}, {3, 4}};\nm.m + 2*m"
    assert export_forms.export(engine, "matlab", "m^-1*v") == "m = [1, 2; 3, 4];\nv = [1, 2];\ninv(m) * v.'"
    assert export_forms.export(engine, "python", "m^3").endswith("np.linalg.matrix_power(m, 3)")
    assert export_forms.export(engine, "python", "det(transpose(m))").endswith("np.linalg.det(np.transpose(m))")
    assert export_forms.export(engine, "latex", "transpose(m)^-1").endswith(r"\left(m^{\mathsf{T}}\right)^{-1}" "\n\\end{aligned}")
    assert export_forms.export(engine, "matlab", "sin(v)+v*3") == "v = [1, 2];\nsin(v) + v.*3"


# Added 2026-12-16: Excel (cells and LAMBDA), GeoGebra, Desmos, a Google link (owner: 1-4)
def test_excel_cells_and_lambda():
    engine = engine_with("a=5", "f(x)=a*x^2+sin(x)", "g(x,t)=-x^2+t*f(x)", "m=[[1,2],[3,4]]")
    assert export_forms.export(engine, "excel", "f") == "=5*A1^2 + SIN(A1)"
    assert export_forms.export(engine, "excel", "g") == "=-(A1^2) + B1*(5*A1^2 + SIN(A1))"
    assert export_forms.export(engine, "lambda", "g") == "=LAMBDA(x, t, -(x^2) + t*(5*x^2 + SIN(x)))(A1, B1)"
    assert export_forms.export(engine, "lambda", "sin(x)/x", graph=True) == "=LAMBDA(x, SIN(x)/x)(A1)"
    assert export_forms.export(engine, "lambda", "x^2+1") == "=LAMBDA(x, x^2 + 1)(A1)"    # Sheets: called
    assert export_forms.export(engine, "excel", "-2^2+5!") == "=-(2^2) + GAMMA(5 + 1)"    # Excel: -2^2 is 4
    assert export_forms.export(engine, "excel", "round(pi)+round(e,2)+7 mod 3") == \
        "=ROUND(PI(), 0) + ROUND(EXP(1), 2) + MOD(7, 3)"
    assert export_forms.export(engine, "excel", "inv(m)*m") == "=MMULT(MINVERSE({1,2;3,4}), {1,2;3,4})"
    assert export_forms.export(engine, "excel", "det(m)") == "=MDETERM({1,2;3,4})"
    assert export_forms.export(engine_with("r(x)=2x"), "lambda", "r") == "=LAMBDA(x, 2*x)(A1)"    # its name is not written


@pytest.mark.parametrize("form, text, message", [
    ("excel", "2+3i", "complex number in Excel"),
    ("excel", "x^2+y^2=4", "only y = a formula in x"),
    ("excel", "[x,2]", "takes numbers only"),
    ("excel", "trace([[1,2],[3,4]])", "Can't write trace() in Excel"),
    ("lambda", "f(t1)=t1", "Can't write t1 in Excel: it reads as a cell"),
    ("lambda", "f(r)=r", "Can't write r in Excel"),
    ("geogebra", "erfc(1)", "Can't write erfc() in GeoGebra"),
    ("desmos", "[[1,2],[3,4]]", "Can't write a matrix in Desmos"),
    ("desmos", "det([[1,2],[3,4]])", "Can't write det() in Desmos"),
])
def test_new_forms_refuse(form, text, message):
    with pytest.raises(CalcError, match=message.replace("(", r"\(").replace(")", r"\)")):
        export_forms.export(engine_with(), form, text, graph=form == "excel" and "=" in text)


def test_excel_angles():
    engine = engine_with(angle="deg")
    assert export_forms.export(engine, "excel", "sin(x)+asin(x)", graph=True) == \
        "=SIN(RADIANS(A1)) + DEGREES(ASIN(A1))"
    engine.settings.angle = "grad"
    assert export_forms.export(engine, "excel", "tan(x+1)", graph=True) == "=TAN((A1 + 1)*PI()/200)"


def test_geogebra():
    engine = engine_with("a=5", "f(x)=a*x^2+sin(x)", "m=[[1,2],[3,4]]")
    assert export_forms.export(engine, "geogebra", "f") == 'Execute({"a = 5", "f(x) = a*x^2 + sin(x)"})'
    assert export_forms.export(engine, "geogebra", "x^2+y^2=4", graph=True) == "x^2 + y^2 = 4"
    assert export_forms.export(engine, "geogebra", "sin(x)/x", graph=True) == "y = sin(x)/x"
    assert export_forms.export(engine, "geogebra", "inv(m)+m^2") == \
        'Execute({"m = {{1, 2}, {3, 4}}", "Invert(m) + m^2"})'
    assert export_forms.export(engine, "geogebra", "log10(x)+round(x,2)", graph=True) == "y = lg(x) + round(x, 2)"
    assert export_forms.export(engine, "geogebra", "(-7) mod 3") == "-7 - 3*floor(-7/3)"    # no Mod in Graphing
    engine.settings.angle = "deg"
    assert export_forms.export(engine, "geogebra", "sin(2x)+asin(x)", graph=True) == "y = sin((2*x)°) + arcsin(x)/°"


def test_desmos():
    engine = engine_with("rate=0.07", "f(x)=rate*x^2")
    assert export_forms.export(engine, "desmos", "f") == \
        "r_{ate} = 0.07\nf\\left(x\\right) = r_{ate} \\cdot x^{2}"    # one-letter names
    assert export_forms.export(engine, "desmos", "x^2+y^2=4", graph=True) == "x^{2} + y^{2} = 4"
    assert export_forms.export(engine, "desmos", "gamma(x)+7 mod 3", graph=True) == \
        "y = \\left(x - 1\\right)! + \\operatorname{mod}\\left(7, 3\\right)"
    assert export_forms.export(engine, "desmos", "ceil(x)+log10(x)+[1,2]", graph=True) == \
        "y = \\operatorname{ceil}\\left(x\\right) + \\log\\left(x\\right) + \\left[1, 2\\right]"
    engine.settings.angle = "deg"
    assert export_forms.export(engine, "desmos", "sin(x)", graph=True) == \
        "y = \\sin\\left(x\\cdot\\frac{\\pi}{180}\\right)"


def test_google_link():
    engine = engine_with("a=5", "f(x)=a*x^2+sin(x)")
    link = export_forms.export(engine, "google", "f")
    assert link.startswith("https://www.google.com/search?q=")
    assert urllib.parse.unquote_plus(link.split("q=", 1)[1]) == "f(x) = 5*x^2 + sin(x rad)"    # Google draws f(x) = ...
    graph = export_forms.export(engine, "google", "sin(x)/x", graph=True)
    assert urllib.parse.unquote_plus(graph.split("q=", 1)[1]) == "f(x) = sin(x rad)/x"
    eq = export_forms.export(engine, "google", "x^2+y^2=4", graph=True)
    assert urllib.parse.unquote_plus(eq.split("q=", 1)[1]) == "x^2 + y^2 = 4"


# Added 2026-12-16 (owner: 5, 6, 7, 11)
def test_unicode_and_word():
    engine = engine_with("a=5", "f(x)=a*x^2+sin(x)", "m=[[1,2],[3,4]]")
    assert export_forms.export(engine, "unicode", "f") == "a = 5\nf(x) = a·x² + sin(x)"
    assert export_forms.export(engine, "word", "f") == "a = 5\nf(x) = a·x^2 + sin(x)"
    assert export_forms.export(engine, "unicode", "sqrt(x)/x+abs(x-1)+2x^-1", graph=True) == "y = √x/x + |x - 1| + 2·x⁻¹"
    assert export_forms.export(engine, "word", "sqrt(x)+log10(x)", graph=True) == "y = √(x) + log_10(x)"
    assert export_forms.export(engine, "unicode", "1.5e20+pi") == "1.5×10²⁰ + π"
    assert export_forms.export(engine, "unicode", "inv(m)") == "m = [1, 2; 3, 4]\ninv(m)"
    assert export_forms.export(engine, "word", "inv(m)") == "m = (■(1&2@3&4))\ninv(m)"
    engine.settings.angle = "deg"
    assert export_forms.export(engine, "unicode", "sin(x)", graph=True) == "y = sin(x°)"


def test_javascript():
    engine = engine_with("a=5", "f(x)=a*x^2+sin(x)", "g(x,t)=-x^2+t*f(x)")
    assert export_forms.export(engine, "js", "g") == ("const a = 5;\nconst f = (x) => a * x ** 2 + Math.sin(x);\n"
                                                     "const g = (x, t) => -(x ** 2) + t * f(x);")
    assert export_forms.export(engine, "js", "x^2+y^2=4", graph=True) == \
        "const curve = (x, y) => x ** 2 + y ** 2 - 4;    // 0 on the curve"
    assert export_forms.export(engine, "js", "(-7) mod 3") == "((-7 % 3) + 3) % 3"
    for text, message in [("5!", "no gamma"), ("[1,2]", "list in JavaScript"), ("2+3i", "complex number"),
                          ("round(x,2,3)", "takes one value"), ("gamma(x)", "Can't write gamma")]:
        with pytest.raises(CalcError, match=message):
            export_forms.export(engine, "js", text, graph=True)
    engine.settings.angle = "deg"
    assert export_forms.export(engine, "js", "sin(x)", graph=True) == "const y = (x) => Math.sin(x * Math.PI / 180);"


def test_latex_lines_are_aligned():
    engine = engine_with("a=5", "f(x)=a*x^2")
    assert export_forms.export(engine, "latex", "f") == \
        "\\begin{aligned}\na &= 5 \\\\\nf\\left(x\\right) &= a \\cdot x^{2}\n\\end{aligned}"
    assert export_forms.export(engine, "latex", "x^2") == "x^{2}"    # one line stays as it is


# From Claude's run on the sites 2026-12-16: Google's own Rad/Deg button, its gamma, Octave's round and plots
def test_google_units_and_gamma():
    def query(engine, text):
        return urllib.parse.unquote_plus(export_forms.export(engine, "google", text).split("q=", 1)[1])
    engine = engine_with()
    assert query(engine, "2^2+sin(2)") == "2^2 + sin(2 rad)"
    assert query(engine, "sin(2*pi*x+1)") == "sin((2*pi*x + 1) rad)"
    assert query(engine, "5!+gamma(2.5)") == "5! + (2.5 - 1)!"
    with pytest.raises(CalcError, match="Rad or Deg"):
        export_forms.export(engine, "google", "asin(0.5)")
    engine.settings.angle = "deg"
    assert query(engine, "sin(30)+cos(2*30)") == "sin(30 degrees) + cos((2*30) degrees)"


def test_round_to_digits_in_octave_and_javascript():
    engine = engine_with()
    assert export_forms.export(engine, "matlab", "round(2.567,2)") == "round(2.567.*10.^2)./10.^2"
    assert export_forms.export(engine, "js", "round(2.567,2)") == "Math.round(2.567 * 10 ** 2) / 10 ** 2"
    assert export_forms.export(engine, "js", "round(1+x,2)").startswith("Math.round((1 + x) * 10 ** 2)")
