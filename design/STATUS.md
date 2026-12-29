# SoftCalc - project status (handoff)

Updated 2026-12-29: version 1.17.3 released (handwritten version 1 QR codes read in the web app and on the desktop as in the APK, by twins of QrGrid.java; the desktop lists no barcode that is only part of a QR code). Before that, the same day: version 1.17.2 (APK camera: handwritten version 1 QR codes read, by QrGrid.java when zxing-cpp reads nothing; Picture and Clipboard stop the camera, web too). Before that, 2026-12-22: version 1.17.1 (APK: every timer and alarm rings on the second, with a Live Update countdown; a scan from the Scan QR tile opens with the folds closed). Before that, 2026-12-21: version 1.17.0 (QR & Barcode on the desktop: style, icons, Saved, Print and Print several, full screen, screen region, barcodes made and read, more code kinds, read-back of a code's settings; QR codes in the web app and the APK: camera, make, style, Saved, print, share, Maps share, Wi-Fi join, Scan QR shortcut and tiles; more formula forms; Back one layer at a time on the web). Everything below is committed on `main` and
pushed to the GitHub repo https://github.com/tuinui98/SoftCalc (public: see TODO section 10).

Open work is listed in `design/TODO.md`.

## Where things stand
| milestone | state | tag |
|---|---|---|
| M0 toolchain | done | milestone/20261027-m0-toolchain |
| M1 engine core | done | milestone/20261027-m1-engine-core |
| M2 engine state, conversions, bases, RPN | done | milestone/20261027-m2-engine-state |
| M3 engine extensions (dates, display, decimals, finance, pcf) | done | milestone/20261027-m3-engine-ext |
| M4 protocol server + engine exe | done | milestone/20261027-m4-protocol |
| M5 UI shell | done | milestone/20261027-m5-ui-shell |
| M6 sidebar graph, variables, dialogs, Graph window | done | milestone/20261027-m6-sidebar-graph |
| M7 persistence and files | done | milestone/20261105-m7-persistence |
| M8 tools (compound interest window, ECB currency, copy menu, always on top) | done | milestone/20261106-m8-tools |
| M9 packaging (single portable exe, icon, about) | done | milestone/20261107-m9-portable |

Done after milestones, on `main` (no tag): durations `h:mm:ss`;
`yr mo wk h` units (year = 365 d, month = 30 d) and `[utc->local]`;
`now` and format tags `[longdatetime]` etc.; Up/Down input recall with
draft restore; RPN hints and the line-based RPN keypad (owner's option A);
Enter on an empty Input repeats the last line (observed on the original,
golden `U_repeat`); History layout with the input on the left and the
substituted numeric form right-aligned and faint; History View and a
400x651 window as defaults.

After M8, on `main` (no tag): Shift+click on History inserts the result
at the caret, Use Expression / Insert Result in its context menu; Input
context menu with Clear Input; ribbon (B3) with decimals, Clear History
and a Conversions drop-down; program icon.

2026-11-06/07, on `main` (no tag), details in `spec/extensions.md`:
Input hint line; View > Theme System/Light/Dark (WinForms colour mode,
restart on change); Text Size scales the Font dialog's size; Graph
window G1-G3 (`design/graph_plan.md`): axis numbers, coordinates, wheel
zoom, drag pan, keys, Fit, trace with full-precision `value_at`,
several functions with colours and legend, sidebar Y fitted; Graph
toolbar, narrower Range panel, stronger grid; Advanced View grows the
window to the left; Functions / Variables editor (list + Name /
Parameters / Definition fields, Apply, rename) replacing the one-line
Add/Edit dialogs; Trace setting saved; Graph status line fitted to one
row (a long full-precision value is cut with "...", Copy keeps all
digits). The owner checked drag repaint, rename, trace and the status
line with a real mouse (2026-11-07).

After the v1.0.0 release (2026-11-07, design/TODO.md section 5, details
in `spec/extensions.md` "After v1.0.0"): short About with the licences
behind a link; literals typed in another base shown in the output base
in History and the hint line (only when exact); History context menu
Delete / Clear History with `$n` renumbering and deleted marks in
history.jsonl (restore now keeps text results' `$n` places);
`twos()` / `signed()` with View > Word Size; `publish.ps1` builds
`SoftCalc.exe` (58.4 MB) and `SoftCalc-net10.exe` (9.3 MB, needs the
.NET 10 Desktop Runtime) and smoke-runs both. 1.1.0 was never released;
its changes went out in 1.2.0.

Customize Ribbon (2026-11-08, `design/ribbon_plan.md` R1-R3, details in
`spec/extensions.md` "Customize Ribbon"): the ribbon is built from a
layout of menu command ids; View > Customize Ribbon... (also the
ribbon's right-click menu) adds any menu command, moves, renames and
regroups buttons; saved in settings.json `ribbon`; new Tools > Graph...
menu item.

Graph lines (2026-11-09, `design/graph2_plan.md` G4-G6): line colours
picked from the Windows colour dialog; equations in x and y drawn by
the engine's `plot_equation` (adaptive marching squares); trace snaps
to the nearest shown line and solves equations with `equation_at`.

Graph window (2026-11-09): size, place and Range width remembered; 1:1
scale button with a lock that survives zoom, pan and resize.

Graph speed (2026-11-09): float drawing path in the engine (10-20x),
non-overlapping refresh rounds, sidebar waits while hidden or dragging.

Graph trace sends x as the shown decimal text (`g(1.43)` = 2.0449, not 2.0448999...).

Customize Ribbon drag and drop (2026-11-09): move buttons and groups,
drag commands in from the left, drag rows out to remove.

Area conversions and rai-ngan-wa (2026-11-09): Conversions > Area with
Thai units, `rnw` values typed as `4-1-50 [rnw]`, History `= 4-1-0`,
hint `4-1-50 = 4.375 rai`; History's faint text drops a repeated line.

Version 1.3.0 (2026-11-10/11, TODO sections 8 and 9): Help window
(File > Help, F1, topics in `help/`, pictures from `tools/HelpShots`);
version in the caption; build-day ECB rates embedded by `publish.ps1`;
Graph Add as Function... / Equation... / Examples... buttons in the
Graph window (the sidebar keeps the split button); Graph Examples
gallery with constants, notes and a hint after Use, thumbnails drawn in
radians (engine `plot_equation` takes an optional `angle`); Customize
Ribbon own icons (SVG pasted from iconmcp.com, a file or built-in,
kept as `icon_svg`; `SvgIcon` draws arcs, relative paths, fill-rule,
transforms), Space and Separator items; the sidebar graph draws the
Graph window's range at the window's scale (no more fitted Y).
`publish.ps1`'s rates-seed path had a stray line break from
2026-11-10; fixed in the 1.3.0 release.

Version 1.4.0 (2026-11-12/15, TODO section 11, design/random_plan.md):
`rand`/`rands` and shaped draws in the engine; the Random window
(Simple, Advanced, Password, Entropy, Seed source); card decks and draw
tabs with weights, conditions (`>>`), number runs (`[1,100]`), colours,
and List / Slot machine / Dartboard (rings past 36 cards) / Spin wheel
themes; new-user defaults (owner's ribbon, degrees, Advanced view, a
Spin tab). Help 17-random rewritten, all pictures regenerated; the help
renderer reads `####` and `\|` in tables.

Tests: engine `pytest` 586 passed; UI `dotnet test` 414 passed.

Version 1.5.0 (2026-11-15/16, design/crypto_plan.md, TODO section 11):
Tools > Cryptocurrency (Address, Balance, Watch, Fees; look only, no
secrets), coin units and CoinGecko prices in lines, polite use of
public services (1 s apart, waits when busy), a watch list with tray
notifications and address-poisoning warnings; the Numeric keypad
redrawn with Basic and Scientific (TI-89-like, 2nd) modes and a drag
bar. Help 18-cryptocurrency and the keypad part of 13-views.

Tests: engine `pytest` 607 passed; UI `dotnet test` 459 passed.

Version 1.5.1 (2026-11-16): History highlight follows Up/Down and a
click (Up/Down go on from the clicked line; a second click takes the
highlight off, Esc brings back the draft); Random Mix into System adds
a mix row whose seed (SHA-256("seed" + key), 128 bits) works with Use
as Seed. Help 01, 15 and 17. Release files renamed (owner 2026-11-16):
`SoftCalc-standalone.exe` has .NET inside, `SoftCalc.exe` needs the
.NET 10 Desktop Runtime (was `SoftCalc.exe` / `SoftCalc-net10.exe`).

Tests: engine `pytest` 607 passed; UI `dotnet test` 462 passed.

Version 1.5.2 (2026-11-19): File > Export History... and Import
History... (history.jsonl lines, merged by id; Import drops the clear
mark); Save/Export names carry the local time; a .pcf carries the
Graph's equations below a [Graph] line (Load adds them). The web app
(web/, GitHub Pages https://tuinui98.github.io/SoftCalc/) and the
Android APK read and write the same files. Help 04, 14; web 01. UI
hint rules moved into the engine earlier, so UI tests went down.

Tests: engine `pytest` 631 passed; UI `dotnet test` 447 passed; web 71.

Version 1.6.0 (2026-11-19): Scientific keypad (desktop and web): a
function key, and Functions menu picks, type `name(` at the caret instead
of wrapping the line; 2nd ( ) type [ ], 2nd ans types ->, so a conversion
like 5[m->ft] can be typed on the keys; STO and entry are gone. Graph
examples are data/graph-examples.json, shared with the web app. Web and
APK: the Graph (trace, two-finger move and zoom, Pan, Fit, 1:1, Polar,
add/edit/delete/colour lines, Examples, PNG), Back twice to exit on the
main screen (fully in the APK; a browser only after a tap), func and units
open on a quick tap. Help 03, 04, 13; web 01, 11.

Tests: engine `pytest` 632 passed; UI `dotnet test` 445 passed; web 93.

Version 1.7.0 (2026-11-20): every view has a smallest window (the menu
bar and the widest ribbon group across; the menu, the whole ribbon,
Samples, Input and one History entry down; Numeric its keypad, Advanced
its Graph and Variables boxes; narrowing Advanced narrows History first,
then both; MainForm.Sizes.cs). Numeric shows the ribbon like the other
views. Graph's Save as bitmap and Compound's Export CSV suggest names with
the local time. The ready-made decks moved to data/decks, shared with the
web app. Engine: `draws` takes apart (a second engine, for the web) and
parses the line once. Web and APK: Compound (inputs, totals, chart, table,
CSV/PNG/Copy) and Random (Simple, Advanced, Seed, Password, Cards). Help
09, 12; web 01, 09, 17.

Tests: engine `pytest` 634 passed; UI `dotnet test` 445 passed; web 119.

Version 1.8.0 (2026-11-24): a ribbon group can start a new row (Edit
Group > Start a new row; RibbonLayout.Rows). All own card decks go out
and come in as one zip, decks.json plus pictures/ (File > Export Decks /
Import Decks, the ... tab; web and APK: ⋮ Export / Import and the Cards
tab; DeckTransfer.cs, web decks.ts with its own zip.ts). card("Deck",
[count], [no repeat]) draws from a deck in Input (engine cards.py,
protocol `decks`; a Thai deck name gives Thai cards; several numbers come
out as {a, b, c}); Insert Command on the draw tab, the ... tab and the web
Cards tab. Help 03, 12, 14, 17; web 17.

Tests: engine `pytest` 649 passed; UI `dotnet test` 464 passed; web 129.

Version 1.9.0 (2026-11-24): lists and matrices (design/matrix_plan.md):
`[1, 2]` and `[[1, 2], [3, 4]]` by the position rule (a `[` after a
value is still a tag), arithmetic and the matrix product, 38 functions
in Functions > Matrix (det inv solve eig rank, statistics, fill, seq,
reshape...), `fill` with rand or card draws every cell, unit tags on a
list, a matrix result as a table in History (Copy as Table), a note when
a matrix near det 0 may lose digits. Checked against SymPy (1653 cases);
one LU serves det/inv/solve (inv 50x50 at 64 digits 0.23 s desktop).
The web says how long each line took and counts Working... after a
second. Conversions > Cryptocurrency holds Bitcoin, Ethereum, Tron and
Tether. The engine now says SoftCalc's version (test_version.py and
publish.ps1 BLOCK 0 check it); the icon's screen shows 1.98, and
IconMaker --web writes the web icons. Help 03, 16, 17, 18, 19 (new).

Tests: engine `pytest` 2523 passed; UI `dotnet test` 478 passed; web 135.

Version 1.10.0 (2026-11-24): deck covers and card pictures. The ...
tab (desktop) and the Cards tab's deck chooser (web) show decks as
covers: a chosen picture, else the first card's picture, its colours, or
its first letter on a colour of its own. Edit deck shows cards as
pictures, View large / the web's full-screen view goes through them, Use
as cover; pictures are kept at 512 px; the cover goes in the decks zip.
Ready-made Playing cards has pictures (heratexx four-colour, CC0, jokers
drawn to match); countries have flags (flag-icons, MIT). A drawn card
shows its picture small in Results, the chosen line's large beside them
(desktop List theme; web above the list). The desktop hint line under
Input says how long each line took ("Took 0.23 s", "Working... 1.4 s").
Help 01, 14, 17.

Tests: UI `dotnet test` 489 passed; web 140.

Version 1.17.0 (2026-12-21; details in design/TODO.md, the QR items): the Timers window no longer freezes
after the main window was minimized (owner 2026-12-10: a timer rang
while minimized; restored, T+ stood still and the list kept the done
row). The clock tick stopped once nothing was left to count, because a
window owned by a minimized one reads as not Visible; it now stops only
when the Timers window is closed (MainForm.Timers.cs TimerTick). QR round 5 (Style): a Style tab beside Code with colour sets, six colours (click or drag onto the code), dot and corner shapes, a logo (Auto level H), a frame and a caption, read back with a warning; screen, Copy, PNG and SVG use it. Round 4 had garbled the window's non-ASCII text (a PowerShell rewrite); fixed on main. QR round 6 (Print): Print... prints copies in a grid, each the same or each another mask, with Preview. QR round 7 (owner 2026-12-15): Link... beside Wi-Fi, PromptPay, Open file and Clipboard; Make ▾ for a phone number (tel:), a text message (SMSTO:), an e-mail (mailto: with subject and body), a contact (vCard 3.0), an event (VEVENT, times or whole days) and a place (geo:), one form each (QrMakeDialog.cs, Logic/QrPayload.cs); the caption from the code names whom or where; `:qr wifi` alone opens the Wi-Fi form, `:qr wifi name password [wep] [hidden]` makes the code (engine qr.py). The window starts 940 wide. Then a Form list for text messages (SMSTO, sms:?body=, sms:&body=) and events (VEVENT, whole iCalendar, Google Calendar link, Outlook.com link), to try on the owner's phones; Place takes map links and Look up resolves a short Google link; Open map ▾ (Logic/QrMaps.cs). ZXing.Net throws on sms:?body= with no subject: sms: is read in QrReader. QR round 8 (owner 2026-12-15): texts above and below, font, size, Space, the kind's icon; an Icons tab of 100 Phosphor icons (MIT; QrIcons/, in THIRD-PARTY-NOTICES) or pictures as decorations, kept off the code; a Saved tab keeping codes with their whole style (qr-codes.json, qr-images\). Then (2026-12-16) the window became QR & Barcode (`:barcode`, `:bc`): full screen (Ctrl+F), a screen region read (Ctrl+R), barcodes read (Logic/QrReader.cs, Logic/Gs1Prefix.cs), and round B making them (Logic/Barcode.cs): Type QR / 1D / 2D, Kind, Height or Shape, Turn 90°; QrCode is a rectangle with its own quiet zone. Web QR (owner 2026-12-16, branch web-qr): zxing-wasm 3.1.9 (web/app/src/lib/qr/: code.ts makes and reads, kind.ts, promptpay.ts, gs1.ts, actions.ts ported from the desktop and checked against data/qr-cases.json, which ui/SoftCalc.Tests/QrCasesTests.cs writes with SOFTCALC_WRITE_QR_CASES=1); round W1 QrView.svelte (⋮ > QR code, History > QR code, `:qr`; Camera, Picture, Clipboard); the APK asks for the camera.

The APK moved to Capacitor 9.2.0 (AGP 9.4.1, Gradle 9.8.2, targetSdk 37,
minSdk 26, so Android 8 and later; owner 2026-12-12, as another project
here needs AGP 9; branch capacitor-9, tag pre-capacitor-9). R8 stays off.
Tried on an API 37 emulator: 1.16.0 updated in place kept History; no
bar over the page; a plain timer and an exact one rang with the app away
(exact: 40 ms late, screen off), an exact one set again after a reboot
and rang on the second, its notification opened the app; Export to
Download/SoftCalc and Import back; ECB rates; Back through layers and a
double Back to leave. The owner then tried it on his phones and tablet (2026-12-14): no
problem from the move; Back on About now returns to the main screen (it
closed the app, 1.15.1 too). The QR Code window's Code column (owner
2026-12-14, round 4): Level Auto/L/M/Q/H, Mask Auto/0-7, the eight
masks' dark share and penalties N1-N4 with their total (Auto marked,
a row clicked picks its mask), and penalty weights (standard 3, 3, 40,
10) that Auto picks by; the level and the weights kept (settings `qr`),
the mask back to Auto with each new text. ZXing.Net's QR_MASK_PATTERN
and MaskUtil; tests: the standard weights pick ZXing's mask, every mask
reads back at the same size, H is larger than L, the weights move Auto.

Version 1.16.0 (2026-12-09): the Timers window's stopwatch clock
no longer flickers (drawn off screen). QR window layout (owner 2026-12-09):
Input group (History line list with Line / Line = result / Result,
Wi-Fi, PromptPay, Open file, Clipboard: paste or Win+V history), Output
group (To Input, Copy image, Save as image, Convert to ▾, Open link,
Add to definitions), a Code column kept for mask and penalty, Clear by
the text, no Close (Esc); Tools > QR Code with the IconMCP qr-code icon;
`:qr` alone: clipboard text, or its picture read, or just the window.
Lists and matrices in the forms (inv, det, transpose, trace, rank, eig);
the Wolfram|Alpha link in plain maths. Other programs' forms (owner
2026-12-08, export_forms.py, `export_form` op): Wolfram Language, a
Wolfram|Alpha link, MATLAB / Octave, Python (NumPy), LaTeX; `:qr matlab
f`, Copy as ▸ / QR code as ▸ (Input, Variables, Graph list), Form ▾ in
the QR window. QR codes, desktop (owner
2026-12-03; web later): `:qr text` with `$n` / `#n` filled in by the
engine (qr.py; the engine keeps each result's line, `lines`, and
restore_results takes `inputs`), `:qr` alone the clipboard; the QR Code
window (QrWindow.cs: History / Result, ◀ ▶, Save as image), drawn by
SoftCalc from the encoder's modules (QRCoder 1.9.0, since 2026-12-08 ZXing.Net 0.16.11) (Logic/QrCode.cs, level M or L,
UTF-8, quiet zone); Send via QR code... in the History, Input,
Variables and Graph list menus. Tests read the codes back (ZXing.Net
0.16.11, tests only). Help 14. QR window round 1 (owner 2026-12-08):
the text can be typed in, a bytes bar (300 mark, 2953), Copy image,
Save as PNG or SVG (QrCode.Svg), Wi-Fi... (WifiDialog.cs,
Logic/QrPayload.cs: WIFI: text, nothing kept). ZXing.Net 0.16.11 makes and
reads codes in the app (QRCoder removed). Round 2: Read ▾ (clipboard,
picture file, drop, Ctrl+V) with Logic/QrReader.cs, the text's kind on
the info line, Open link, Copy password, To Input. Round 3:
PromptPay... (Logic/PromptPay.cs, PromptPayDialog.cs), read codes name
the payee and amount. Whole sets: `:qr vars/fns/defs/graph/all`
(engine qr.py SETS, export_pcf(variables, functions); the UI adds
[Graph]), Add to definitions (MainForm.Qr.cs AddDefinitionsAsync).

Version 1.15.1 (2026-12-03): a lap's History line is the line that
took it (`:sw lap`, `:lap water`), the lap time its result, so Enter on
an empty Input takes another lap; Stop keeps its total as the line
(owner 2026-12-03; MainForm.Timers.cs RecordAsync, calc.ts record).
Desktop F8 keys (owner 2026-12-03): every SoftCalc window, dialogs too
(a message filter, MainForm.Timers.cs TimerKeys), never with the Timers
window's note (only its buttons take it); Shift+F8 takes a new lap also
while a note is being changed. The web's keys were already so.

Version 1.15.0 (2026-12-03): the Ribbon's and the menu bars' first
click into an inactive SoftCalc window works (ClickThroughStrip.cs,
WM_MOUSEACTIVATE). Stopwatch (owner 2026-12-02): the run keeps its start
and end times and each lap's and pause's clock time; a stopped run ends
with a Stop row (the time after the last lap, the total; not a lap);
a note with a start, lap, pause or stop (`:lap water`, `:sw pause
"phone"`, the window's note field), ✎ changes it later; Copy all
(tabs). Pauses are stored as objects now; a plain number from older
settings still reads (PauseMarkJson, timers.ts pausesFrom). Closing
with a timer or alarm set asks first (desktop TaskDialog, "Don't ask
again" until SoftCalc closes; a browser tab's beforeunload). Help 05, 08.

Version 1.14.0 (2026-12-01): number formats typed in Input (`:fmt`,
`[fmt]`; engine number_formats.py, protocol `formats`, the hint line's
`fmt` mark). `:exit`, `:quit`, `:restart` read by the UI before the
engine (AppCommands); a restart, typed or after a crash, rebuilds
`answer` and `$n` from History, and the desktop's hint line says when
the engine is ready. The APK rings `exact` timers and alarms on the
second (ExactAlarmsPlugin, ExactAlarmReceiver; AlarmManager
.setAlarmClock), waits for the leave to notify before scheduling, and
no longer opens Alarms & reminders on its own. The Timers window opens
on the tab that matters; ✎ and ✕ on each list row. Countdown page
Set/Ends redraw on the web. Help 05, 08.

Version 1.13.0 (2026-11-29): Compound Interest takes the rate per day,
week, month or year and the length in any of them (weekly too); a Goal
mode works out the field set longest ago from the other four (a length
may end in a part period); its own decimal places; Copy result and Copy
for Excel (engine compound_sheet.py, `schedule_sheet`); table rows come
when shown (`row_limit`, `schedule_rows`) and fill in the background;
the splitter redraws live. The countdown page's decimals show, small or
hide. Every resizable window keeps its size and place (WindowMemory).
The APK hands timers and alarms to Android
(@capacitor/local-notifications 8.3.1, alerts.ts). The web app and APK
have third-party notices (tools/make_web_notices.py, ⋮ > About). Help
01, 08, 09, 13, web 01.

Version 1.12.0 (2026-11-28): stopwatch, timers and alarms (engine
timers.py and `record`; desktop TimerState, MainForm.Timers,
TimersWindow, CountdownPage; web timers.ts, TimersView): `:sw`, `:lap`,
`:timer`, `:alarm` with calculations, names, `*` and `:sw last`; the
readout at the right of the hint line; F8 keys; a countdown page per
timer or alarm. Keypad keys go around a selection (WrapRules.cs /
wrap.ts); the web's Sci page has = over log. Help 05 (output base and
input), 08, 13, 15, web 01.

Version 1.11.2 (2026-11-27): History brackets an implicit product that
holds a name (`1/2x` as `1/(2*3)`; not when it is the whole line or
already in brackets), engine bracket_implicit. The line time reads
"Finished in 0.23 s". Matrix > Linear algebra `vdot` (first list
conjugated). Stats reference: 62 direct values for tinv, chi2inv, finv
(closed forms and bisection on SymPy's cdf). Help 01, 02, 16, 19.

Version 1.11.1 (2026-11-26): a line with two operators in a row shows,
faint on the right of History, the signed value in brackets (`2*-3` as
`2*(-3)`, `x*-y` as `2*(-3)`), engine bracket_signs. Help 01 (desktop
and web) now tells of `?word`, typed settings, the hint line's warnings
and its two lines.

Version 1.11.0 (2026-11-26): statistics and typed commands.
Functions > Matrix has the ten used most and four submenus; Functions >
Statistics (stats.py, about 50 functions: mode, percentile, quartile,
iqr, geomean, harmean, zscore, skew, kurt, wmean; covar, correl, slope,
intercept, rsq, forecast with xs first; comb, perm; normal, t, chi-square,
F, binomial, Poisson, geometric and exponential pdf/cdf/inv in the TI
order, cdf with a range; randnorm, randbinom, randpois) and Functions >
Special Functions (gamma, erf, erfc), checked against SymPy (2838 cases).
Typed in Input: `:deg :prec 64 ...` sets settings (commands.py), `?word`
opens Help at its best heading (HelpFind / helpfind.ts; web Help gets a
search box), two operators in a row read the second as a sign (`2+-3`,
`2*-3`; three are an error). Esc or C takes an auto-inserted `answer`
away. The hint line takes two lines when too narrow for 80 characters
(HintLine draws it whole); rands() has its own hint. Help: topic 20
Statistics, More: links to DLMF, NIST, MathWorld, OEIS, mpmath (checked
before each release by tools/check_help_links.py). tools/check_calc.ps1
runs every calculation check verbose with a log.

Tests: engine `pytest` 5458 passed; UI `dotnet test` 523 passed; web 152.

## M8 result (design/m8_plan.md)
- Currency tags `100 [usd->thb]` with ECB rates. The engine asks for
  rates (`rates_needed`); the UI fetches eurofxref-daily.xml only then,
  caches it as rates.xml and skips fetching while the cache holds the
  latest publication (TARGET calendar, 1 h retry). Every currency line
  shows `ECB <date>` faint on its result line (`, offline` after a
  failed fetch); the note is saved with History.
- Conversions > Currency: 10 common codes as pairs, then From / To
  groups with all codes inserting ` [THB` and `->USD]`.
- Tools > Compound Interest: auto recalculation (300 ms), errors next
  to their field, stacked growth graph, virtual period table, Ctrl+C,
  Copy all, Export CSV; inputs remembered.
- History context menu: Copy Result, Copy Expression and Result, Copy
  All. View > Always on Top (remembered).
- Checked end to end with a scratch data folder, including one real ECB
  fetch (2026-11-05 rates).
- Note: `powershell -File tools\drive_softcalc.ps1 -Lines @(...)` passes
  only the first line; run the script with `&` from PowerShell.

## M7 result (design/m7_plan.md)
- `%APPDATA%\SoftCalc\` (override: `SOFTCALC_DATA_DIR`): settings.json,
  definitions.pcf, history.jsonl; window, view, graph and calculation
  settings restored; answer/$n restored from History (`restore_results`).
- File menu: Save History, Save/Load Functions & Variables work.
- Checked end to end: two runs keep history and $1; two windows at once
  merge their History on close.
- Fixed on the way: input or a plot refresh before the engine finished
  starting used to trigger a needless restart (and, briefly, an
  unhandled exception that blocked closing).

## M9 result (design/m9_plan.md, owner's choices 2026-11-07)
- `build\publish.ps1` -> `dist\SoftCalc.exe`, one file, 58.4 MB:
  self-contained .NET 10 (win-x64, compressed) plus the PyInstaller
  one-folder engine as an embedded 8.7 MB zip. Version 1.0.0.
- First start unpacks the engine to `SoftCalc-data\engine\<hash>\`
  (temp folder, `.complete` marker, rename; old hashes removed).
  Measured from an empty folder: engine ready 2.6-2.8 s on the first
  run, 1.1-1.3 s after.
- Data beside the exe in `SoftCalc-data\` when writable, else
  %APPDATA%\SoftCalc; the portable copy starts empty (owner: no copy).
- File > About SoftCalc: version, data folder with Open Folder,
  THIRD-PARTY-NOTICES (IconMCP, mpmath, Python and its Windows-build
  libraries, PyInstaller bootloader exception, .NET), generated by
  `tools/make_notices.py`.
- Not tried: a read-only folder (Program Files) falling back to
  %APPDATA% (unit-tested only); antivirus behaviour on other PCs; an
  older Windows than 11.

## Open items
- Owner decisions 2026-11-07: red error lines stay; Samples box colour and the light Font dialog in dark
  mode are fine.
- The one report (2026-11-07) of graph lines vanishing on view switches
  was dropped 2026-11-09 (owner: likely an accidental double-click).
- UI automation note: UIA calls into a SoftCalc modal dialog can hang;
  drive dialogs with window messages (see the editor check pattern:
  WM_SETTEXT on EDIT children, BM_CLICK on buttons).

## How to resume
- Read `CLAUDE.md` (commands, architecture, clean-room rule, C#
  conventions), then `spec/SPEC.md` and `spec/extensions.md`.
- Engine: `cd engine; .venv/Scripts/python -m pytest -q`.
- UI: `cd ui; & "C:\Program Files\dotnet\dotnet.exe" test` (PowerShell
  needs the `&`), run with `dotnet run --project SoftCalc` or the Debug
  exe in `ui/SoftCalc/bin/Debug/net10.0-windows/`.
- A running SoftCalc locks the Debug build; the owner allows closing it
  (and relaunching after the build).
- Commit messages: use bash heredoc with `git commit -F -`; a PowerShell
  here-string piped that way does not reach git (it broke one M6 commit).
- The engine exe `engine/dist/softcalc-engine.exe` is rebuilt with
  `build/build_engine.ps1`; it is only needed for packaging and for
  tests run from outside the repo folder.
- Next: nothing ordered. Open in `design/TODO.md`: the other-PC test
  (on hold); section 8 (ribbon icons). Help is built (help/*.md, UI/HelpWindow.cs). The owner batches requests:
  note them in TODO, build when told, release only when asked.
- Driving UI handlers without the real mouse (graph trace, drops in
  Customize Ribbon): a small reflection harness that creates MainForm
  and calls the protected handlers. Run it from
  `ui/SoftCalc/bin/Debug/net10.0-windows/` so it finds the dev engine;
  its windows show on the owner's screen; restore the clipboard.
- Shell edits: Git Bash heredocs collapse doubled backslashes and turn
  \n / \r in Python strings into real line breaks; edit files with
  the Edit/Write tools, or Python using chr(92) for a backslash.
