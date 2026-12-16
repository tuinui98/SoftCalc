"""test_qr.py - `:qr` lines (owner 2026-12-03; qr.py)."""

from softcalc_engine.engine import Engine
from softcalc_engine.hints import hint_for
from softcalc_engine.server import Dispatcher


def qr_reply(dispatcher, line):
    return dispatcher.handle({"op": "eval", "input": line})


def test_text_results_and_lines():
    dispatcher = Dispatcher()
    qr_reply(dispatcher, "2*(5+1)")
    qr_reply(dispatcher, "x=3")    # a definition: no $n, no #n
    qr_reply(dispatcher, "x+1")
    reply = qr_reply(dispatcher, ":qr #2 = $2, then $1")
    assert reply["kind"] == "definition"
    assert reply["qr"] == {"text": "2*(5+1) = 12, then 4"}
    assert reply["text"] == "QR code, 20 bytes"
    assert qr_reply(dispatcher, "answer")["text"] == "4"    # a :qr line is no result


def test_quotes_thai_and_clipboard():
    dispatcher = Dispatcher()
    assert qr_reply(dispatcher, ':qr "  two  "')["qr"] == {"text": "  two  "}
    reply = qr_reply(dispatcher, ":qr สวัสดี")
    assert reply["qr"] == {"text": "สวัสดี"}
    assert reply["text"] == "QR code, 18 bytes"    # UTF-8
    reply = qr_reply(dispatcher, ":qr")
    assert reply["qr"] == {"clipboard": True}
    assert reply["text"] == "QR code of the clipboard"



def test_barcode_words():
    """:barcode and :bc do what :qr does (owner 2026-12-16)."""
    dispatcher = Dispatcher()
    assert qr_reply(dispatcher, ":bc 885")["qr"] == {"text": "885"}
    assert qr_reply(dispatcher, ":barcode")["qr"] == {"clipboard": True}
    assert qr_reply(dispatcher, ":BC hi")["qr"] == {"text": "hi"}


def test_errors():
    dispatcher = Dispatcher()
    assert qr_reply(dispatcher, ":qr $1")["text"] == "ERROR:No result $1"
    assert qr_reply(dispatcher, ":qr #3")["text"] == "ERROR:No result $3"
    assert qr_reply(dispatcher, ':qr ""')["text"] == "ERROR:Nothing to put in a QR code"
    assert qr_reply(dispatcher, ":qr " + "a" * 2953)["qr"]["text"] == "a" * 2953
    assert qr_reply(dispatcher, ":qr " + "a" * 2954)["text"] == "ERROR:Too long for a QR code (2954 of 2953 bytes)"
    assert "qr" not in qr_reply(dispatcher, ":deg")


def test_lines_follow_deletes_restores_and_laps():
    engine = Engine()
    engine.evaluate("1+1")
    engine.evaluate("2+2")
    engine.evaluate("3+3")
    engine.delete_result(2)    # 2+2 goes; 1+1 is $2 now
    assert engine.evaluate(":qr #2 $2").qr == {"text": "1+1 2"}
    engine.record("Lap 1", "0:00:05", "total 0:00:05")
    assert engine.evaluate(":qr #1 = $1").qr["text"].startswith("Lap 1, total 0:00:05 = ")
    engine.clear_history()
    engine.restore_results(["5", "7"], ["2+3", "3+4"])
    assert engine.evaluate(":qr #1 #2").qr == {"text": "3+4 2+3"}
    engine.restore_results(["9"])    # an older UI: no lines
    assert engine.evaluate(":qr [#1] $1").qr == {"text": "[] 9"}


def test_restore_over_protocol():
    dispatcher = Dispatcher()
    assert dispatcher.handle({"op": "restore_results", "texts": ["12"], "inputs": ["2*6"]})["ok"]
    assert qr_reply(dispatcher, ":qr #1=$1")["qr"] == {"text": "2*6=12"}


def test_hint():
    assert hint_for(":qr ", 4, lambda name: None).startswith(":qr text")


def test_whole_sets():
    dispatcher = Dispatcher()
    dispatcher.handle({"op": "pcf_import", "text": ""})    # no definitions, not even the starting ones
    assert qr_reply(dispatcher, ":qr vars")["text"] == "ERROR:No variables to send"
    assert qr_reply(dispatcher, ":qr fns")["text"] == "ERROR:No functions to send"
    assert qr_reply(dispatcher, ":qr defs")["text"] == "ERROR:No variables or functions to send"
    qr_reply(dispatcher, "a=5")
    qr_reply(dispatcher, "f(x)=x^2+a")
    assert qr_reply(dispatcher, ":qr vars")["qr"] == {"text": "a=5\r\n"}
    assert qr_reply(dispatcher, ":qr FNS")["qr"] == {"text": "f(x) = x^2+a\r\n"}
    reply = qr_reply(dispatcher, ":qr defs")
    assert reply["qr"] == {"text": "a=5\r\nf(x) = x^2+a\r\n"}
    assert reply["text"] == "QR code of the definitions, 19 bytes"
    assert qr_reply(dispatcher, ":qr graph")["qr"] == {"set": "graph", "text": ""}
    assert qr_reply(dispatcher, ":qr all")["qr"] == {"set": "all", "text": "a=5\r\nf(x) = x^2+a\r\n"}
    assert qr_reply(dispatcher, ':qr "vars"')["qr"] == {"text": "vars"}    # the word itself
    assert qr_reply(dispatcher, ":qr vars and more")["qr"] == {"text": "vars and more"}


def test_wifi():
    """`:qr wifi` (owner 2026-12-15): alone the UI's form, else the WIFI: text."""
    dispatcher = Dispatcher()
    reply = qr_reply(dispatcher, ":qr wifi")
    assert reply["qr"] == {"make": "wifi"}
    assert reply["text"] == "Wi-Fi QR code"
    reply = qr_reply(dispatcher, ":qr wifi Home pw123")
    assert reply["qr"] == {"text": "WIFI:T:WPA;S:Home;P:pw123;;"}
    assert reply["text"] == "QR code of a Wi-Fi network, Home"
    reply = qr_reply(dispatcher, ':qr WiFi "My Net" "p;w:1" hidden')
    assert reply["qr"] == {"text": "WIFI:T:WPA;S:My Net;P:p\;w\\:1;H:true;;"}
    assert qr_reply(dispatcher, ":qr wifi Cafe")["qr"] == {"text": "WIFI:T:nopass;S:Cafe;;"}
    assert qr_reply(dispatcher, ':qr wifi Cafe "" hidden')["qr"] == {"text": "WIFI:T:nopass;S:Cafe;H:true;;"}
    assert qr_reply(dispatcher, ":qr wifi Old secret WEP")["qr"] == {"text": "WIFI:T:WEP;S:Old;P:secret;;"}
    assert qr_reply(dispatcher, ":qr wifi a b c")["text"] == "ERROR:Not a Wi-Fi word: c (wep or hidden after the password)"
    assert qr_reply(dispatcher, ':qr wifi "a b')["text"] == "ERROR:A quote is not closed"
    assert qr_reply(dispatcher, ':qr wifi "" x')["text"] == "ERROR:Type the network's name after :qr wifi"
    assert qr_reply(dispatcher, ':qr wifi a "" wep')["text"] == "ERROR:A WEP network needs its password"
    assert qr_reply(dispatcher, ':qr "wifi"')["qr"] == {"text": "wifi"}    # the word itself
