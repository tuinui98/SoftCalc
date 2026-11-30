"""tests/test_number_formats.py - Number formats typed in Input, `:fmt` (owner 2026-11-30)."""

import pytest

from softcalc_engine.engine import Engine
from softcalc_engine.number_formats import Formats, expand
from softcalc_engine.server import Dispatcher


class Clock:
    """A clock the test moves by hand."""

    def __init__(self):
        self.now = 1000.0

    def __call__(self):
        return self.now


@pytest.fixture
def clock():
    return Clock()


@pytest.fixture
def engine(clock):
    engine = Engine()
    engine.formats = Formats(clock)
    return engine


@pytest.mark.parametrize("typed, written, count", [
    ("20k/2500", "20000/2500", 1),
    ("4.7u", "0.0000047", 1),
    ("3Gi", "3221225472", 1),
    ("0.1Ki", "102.4", 1),
    ("2.5 billion", "2500000000", 1),
    ("2.5billion", "2500000000", 1),
    ("2 Thousand", "2000", 1),
    ("2meg+2M+2m", "2000000+2000000+0.002", 3),
    ("1e3k", "1000000", 1),
    (".5k", "500", 1),
    ("2^3k", "2^3000", 1),
    ("1 000k", "1000000", 1),
    ("1f", "0.000000000000001", 1),
    ("3kg", "3kg", 0),           # a name after it: not a format
    ("1E3", "1E3", 0),           # an exponent, no exa
    ("101b", "101b", 0),         # binary
    ("x2k", "x2k", 0),           # inside a name
    ("$2k", "$2k", 0),           # a $n
    ("1.5.2026", "1.5.2026", 0),
    ("1:30", "1:30", 0),
    ('card("2k") 2k', 'card("2k") 2000', 1),    # quotes are left alone
    ("2 bn", "2 bn", 0),         # full words only
])
def test_expand(typed, written, count):
    assert expand(typed) == (written, count)


def test_off_by_default(engine):
    assert engine.evaluate("2k").kind == "error"


def test_on_reads_formats_and_marks_the_line(engine):
    said = engine.evaluate(":fmt")
    assert said.kind == "definition" and "Number formats on" in said.text
    result = engine.evaluate("20k/2500")
    assert (result.text, result.input, result.display_input, result.note) == ("8", "20000/2500", "20k/2500", "fmt")


def test_plain_line_is_not_marked(engine):
    engine.evaluate(":fmt")
    result = engine.evaluate("1+2")
    assert (result.text, result.note) == ("3", "")


def test_on_again_says_time_left(engine, clock):
    engine.evaluate(":fmt")
    clock.now += 125
    assert engine.evaluate(":fmt").text.endswith("7 min 55 s left")


def test_off(engine):
    engine.evaluate(":fmt")
    assert engine.evaluate(":fmt off").text == "Number formats off"
    assert engine.evaluate("2k").kind == "error"


def test_goes_off_after_time_without_use(engine, clock):
    engine.evaluate(":fmt")
    clock.now += 9 * 60
    assert engine.evaluate("1k").text == "1000"    # a use: the time starts again
    clock.now += 9 * 60
    engine.evaluate("1+1")                          # not a use
    assert engine.formats.on
    clock.now += 61
    result = engine.evaluate("1+1")
    assert result.formats_ended and not engine.formats.on
    assert not engine.evaluate("1+1").formats_ended


def test_minutes(engine, clock):
    assert "30 min" in engine.evaluate(":fmt 30m").text
    assert engine.formats.minutes == 30
    clock.now += 29 * 60
    assert engine.evaluate("2k").text == "2000"
    assert engine.evaluate(":fmt 2 h").kind == "definition" and engine.formats.minutes == 120


@pytest.mark.parametrize("line", [":fmt 0", ":fmt thai", ":fmt 30m off", ":fmt 99h"])
def test_command_errors(engine, line):
    assert engine.evaluate(line).kind == "error"


def test_prefix_for_one_line(engine):
    result = engine.evaluate("[fmt] 4.7u*2")
    assert (result.text, result.input, result.display_input, result.note) == (
        "0.0000094", "0.0000047*2", "[fmt] 4.7u*2", "fmt")
    assert not engine.formats.on
    assert engine.evaluate("[fmt-si] 2k").text == "2000"
    assert "Unknown format" in engine.evaluate("[fmt-thai] 2k").text


def test_definition_keeps_the_number(engine):
    engine.evaluate(":fmt")
    engine.evaluate("r=4.7k")
    engine.evaluate(":fmt off")
    assert engine.evaluate("r*2").text == "9400"


def test_timer_line_keeps_minutes(engine):
    engine.evaluate(":fmt")
    result = engine.evaluate(":timer 5m")
    assert result.timer["seconds"] == 300


def test_hint(engine):
    assert engine.hint("[fmt] 2k", 8) == "2k = 2000 (number formats)"
    assert engine.hint("2k", 2) is None
    engine.evaluate(":fmt")
    assert engine.hint("1+2.5 billion", 13) == "2.5 billion = 2500000000 (number formats)"


def test_protocol_state_and_off():
    dispatcher = Dispatcher()
    reply = dispatcher.handle({"id": 1, "op": "eval", "input": ":fmt"})
    assert reply["formats"]["on"] == ["words", "si", "bin"] and reply["formats"]["minutes"] == 10
    assert reply["formats"]["left"] > 590 and reply["formats"]["ended"] is False
    state = dispatcher.handle({"id": 2, "op": "formats"})
    assert state["on"] == ["words", "si", "bin"]
    state = dispatcher.handle({"id": 3, "op": "formats", "off": True})
    assert state["on"] == [] and state["left"] == 0
    assert dispatcher.handle({"id": 4, "op": "eval", "input": "1"})["formats"]["on"] == []
