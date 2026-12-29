# SoftCalc - to do (2026-11-06, updated 2026-11-07)

Recorded at the owner's request after M8. Nothing here is started.

## 1. In the spec, not built yet
- [x] E9 display decimals menu: done 2026-11-06 with the ribbon
      (View > Decimal Places and the ribbon's Decimals group).

## 2. M9 packaging (done 2026-11-07, STATUS.md "M9 result")
- [x] Single portable `.exe`, data in `SoftCalc-data\` beside it
      (fallback `%APPDATA%\SoftCalc` when not writable).
- [x] Rebuild the engine exe (engine/dist is from 2026-10-27, before
      M5-M8 engine changes); PyInstaller onedir embedded in the exe.
- [x] Program icon (2026-11-06, tools/IconMaker, owner's draft 2).
- [x] About box (show the IconMCP licence there too).

## 3. Out of scope for v1
- [x] File > Help (disabled): new help text later; the original's help
      must not be copied. Built 2026-11-10 (section 8).

## 4. Ideas to discuss with the owner first
- [x] Graph interface: done 2026-11-06 (design/graph_plan.md G1-G3).
- [x] Dark theme (View > Theme), Text Size scaling the Font size:
      done 2026-11-06.
- [x] Add/Edit dialogs: Functions / Variables editor, done 2026-11-07.
- [x] Red error lines in History: owner keeps them (2026-11-07).

## 5. Owner requests after v1.0.0 (2026-11-07, all built; released in 1.2.0, 1.1.0 skipped)
- [x] About box (done 2026-11-07): a short note only (name, version, data folder). The
      third-party licence box is hidden at first; a link (e.g. "Show
      third-party licences") opens it.
- [x] Number literals in another base than the current output base (done 2026-11-07)
      (e.g. `0x1F` or `101b` while output is Decimal, `255` while
      output is Hex):
  - Input hint line: show the literal at the caret converted to the
    current output base.
  - History: the faint right-aligned numeric form (E10, as for
    variables, `ans`, `$n`) also shows such literals in the current
    base, so the line reads as one operation in that base.
  - Owner 2026-11-07: the base at calculation time (History never
    changes later); a line with such literals and no variables gets
    the right-hand form too; RPN the same.
  - Owner 2026-11-07, option B: a literal is converted only when the
    current base can show it exactly (`0.5` shows `0x0.8`); otherwise
    it stays as typed (`0.1`, or a hex literal past 32 digits in decimal).
  - Owner 2026-11-07, negatives: `-` stays the operator and only the
    number converts (`-0x1F` shows `-31`, `2*-0x1F` shows `2*-31`, no
    parentheses); an RPN negative literal converts as one token.
    Output stays sign and magnitude (`-0xFF`).
- [x] History context menu (owner 2026-11-07, done): add Clear History and
      Delete (removes the selected entry). No confirmation for either;
      Delete removes one line at a time; `$n` numbering follows the
      deletion (delete the `$2` line and the old `$3` becomes `$2`).
  - Impact found 2026-11-07:
    - The engine needs a new op to drop one value from its result
      stack by position. Rebuilding through `restore_results` would
      reparse the shown texts and lose precision (and E9 decimals
      would round them).
    - Only result lines are in the stack; deleting an error,
      assignment or definition line leaves `$n` as is.
    - Owner 2026-11-07: `answer` stays equal to `$1`; deleting the
      newest result moves `answer` back to the one before. Deleting
      the last remaining result keeps `answer` as it is, like Clear
      History (SPEC 5.3).
    - history.jsonl merges every window's entries by id at close, so
      a deleted entry needs a "deleted" mark or it comes back from the
      file or another window.
    - Older lines that typed `$n` keep their text and their faint E10
      values; recalling one now means the renumbered `$n`.
    - Existing mismatch: a text-only result (e.g. a long date text)
      counts in `$n` while running but is skipped by
      `restore_results` after a restart, so numbers can shift then.
      Fixed together (restore keeps them as text).
- [x] Release both builds (publish done 2026-11-07, GitHub release waits): the self-contained exe (58 MB) and a
      framework-dependent one (9.3 MB, needs the .NET 10 Desktop
      Runtime x64) as `SoftCalc-net10.exe`. `build/publish.ps1` builds
      and smoke-runs both.
- [x] Two's complement (owner uses it often), owner 2026-11-07, done:
  - Functions `twos(x, [bits])` (signed value to its unsigned bit
    pattern: `twos(-1, 8)` = 255) and `signed(x, [bits])` (back:
    `signed(0xFF, 8)` = -1). No global word mode.
  - Out of range wraps like hardware (`twos(300, 8)` = 44,
    `signed(0x1FF, 8)` = -1); a non-integer x is an error.
  - One argument uses the word size from settings (default 32 bits),
    taken at calculation time; two arguments use the given bits.
  - The result is shown in the current output base; the faint
    right-hand side of its History line shows it in hex (used often).
  - Right-hand text: the E10 form in the current base, with the bits
    filled in when one argument was used, then `= ` and the hex result
    of the whole line: `twos(-1)` shows `twos(-1, 32) = 0xFFFFFFFF`,
    `twos(x, 8)` with x = -1 shows `twos(-1, 8) = 0xFF`,
    `twos(-1, 8) + 1` shows `twos(-1, 8)+1 = 0x100`.
  - Word size: View > Word Size (8 / 16 / 32 / 64) and the same choice
    in the ribbon's Output group; saved in settings, default 32.
  - The bits argument takes any integer 1-1024 (`twos(x, 12)`); the
    setting offers only the four sizes.

## 6. Still open from v1.0.0
- [x] Try the release exe on another PC (no .NET/Python) and with its
      antivirus; the exe is unsigned (SmartScreen warning expected).
      Owner 2026-11-11, 1.3.0: SoftCalc-net10.exe warned, then asked for
      .NET 10 and opened its download page; after installing it runs
      normally. Online it fetched rates.xml; offline it shows
      `ECB 2026-11-10, offline` (the embedded rates).
- [x] Live check of the read-only fallback (exe in Program Files, data
      to `%APPDATA%\SoftCalc`): the owner checked 1.2.0, 2026-11-09.
- [x] Graph lines vanishing on view switches: dropped 2026-11-09, the
      owner thinks it was an accidental double-click.
- [x] File > Help (section 3), built 2026-11-10.

## 7. Owner requests 2026-11-08 (all built 2026-11-09, released in 1.2.0)
Owner checked 2026-11-09: the colour dialog works, Shift/Ctrl + wheel
ends 1:1, the drag insert line is visible enough on dark.
- [x] Ribbon customisation (done 2026-11-08, design/ribbon_plan.md): add, remove, edit and rearrange the ribbon's
      buttons and groups. To plan: a Customize Ribbon window (available
      commands on the left, groups and their buttons on the right, Add /
      Remove / Up / Down / Rename / New Group, Reset to default) or a
      lighter form; which commands can go on it (every menu command, or
      a set); saved in settings.json; what Reset restores.
  - Owner 2026-11-08: (a) a Customize Ribbon window; every menu
    command can go on the ribbon.
  - Layout decided 2026-11-08 (owner showed ImageGlass Settings >
    Layout > Toolbar as the model; adapted because the ribbon has
    groups):
    - Opened from View > Customize Ribbon... and the ribbon's
      right-click menu (SoftCalc has no Settings window).
    - Left: "Available commands" by menu (File, View, Functions,
      Conversions, User Functions) with a menu filter and a search box.
      Right: the ribbon as a tree, groups with their buttons. Between
      them Add (also double-click) and Remove; Add appends to the
      selected group.
    - Toolbar on the right list: New group, Reset to default (the
      current layout). The selected row shows Up / Down / Edit /
      Remove like ImageGlass; buttons move across groups, groups move
      too.
    - Edit a group: caption and column count. Edit a button: shown
      label and display (icon, text, both).
    - OK / Cancel / Apply; Apply updates the real ribbon at once.
    - Saved in settings.json as groups of stable command ids
      (`view.base.hex`, `func.sqrt`, `conv.ft.in`); an id that no longer
      exists (a deleted user function) is skipped.
    - Function and conversion buttons: a function inserts like its menu
      item (`sqrt(`); a conversion button is one pair, picked from the
      Available tree (`Conversions > Length > ft > in`), no extra picker. The whole Conversions drop-down is an item
      too.
    - User functions are listed and can be added.
    - Icons: commands that have one keep it; the rest show text only
      (no icon picker in this round).
    - Order by Up / Down buttons in this round.
- [x] Drag and drop (done 2026-11-09; also from Available commands, and back to remove) to reorder buttons and groups in the
      Customize Ribbon tree (owner 2026-11-08).
- [x] Graph line colours (done 2026-11-09, design/graph2_plan.md G4): let the owner change a function's colour.
      To plan: where to pick it (swatch in the function list, the
      editor, the legend), a colour dialog or a fixed palette, saved per
      function name, and how it looks in light and dark themes.
  - Owner 2026-11-08: in the Graph window; click a colour swatch beside
    the function in its list and pick with the Windows colour dialog.
    The function list box may need a new layout for the swatches.
- [x] Equations in x and y (done 2026-11-09, graph2_plan G5). Question from the owner 2026-11-08: can the graph take an equation
      that is not `f(x)=...` and convert it itself, e.g. the circle
      `r^2=x^2+y^2`? Answered: yes, as an implicit plot (sample
      lhs-rhs on a grid, draw where it changes sign).
  - Owner 2026-11-08: build it, in the same batch as line colours
    (the function list gets a new layout for both). The equation is
    typed in the Graph window; x and y are the axes, other names
    (like `r`) are variables.
  - Trace: pick x or y automatically, whichever gives one point: near
    the mouse, fix x and solve for y where the curve is flatter, fix y
    and solve for x where it is steeper (from the slope of lhs-rhs),
    then mark that point on the curve.
  - Copy (owner 2026-11-08): a left click copies the solved value (y
    when x was fixed, x when y was fixed); the right-click menu has
    Copy x, Copy y and Copy (x, y), and Insert in Input the same three.
    `f(x)` lines keep their current Copy Value / Insert Value.
- [x] Trace snaps to the nearest line (done 2026-11-09, graph2_plan G6; owner 2026-11-08, same batch):
  - Measure the pixel distance from the mouse to every shown line
    (`f(x)`, polar, equations) using the points already drawn; trace
    the nearest one within 20 px. Farther away: no dot, the status
    line shows only the mouse coordinates.
  - Snap to the nearest point on that line, not only the mouse's x:
    `f(x)` uses that point's x (rounded as the status line shows it)
    and asks the engine for the exact value as now; polar uses its
    angle; an equation starts the fix-x-or-y solve from it.
  - The dot takes the line's colour and the status line names the
    function. Left click, Copy and Insert act on the snapped line.
  - The drop-down's selected function wins only a tie (lines equally
    near or on top of each other).
  - No flicker between two close lines: stay on the current line until
    another is nearer by more than 4 px.
- [x] Conversions > Area (done 2026-11-09; owner 2026-11-08, decided as proposed):
      metric `mm2 cm2 m2 km2 ha`; imperial `in2 ft2 yd2 acre mi2`; Thai
      `rai` (1600 m2), `ngan` (400 m2), `wa2` (square wa, 4 m2). All
      exact through m2 (1 acre = 4046.8564224 m2). No are (`a` is too
      easy to misread). Aliases such as `m^2`, `sqm`, `sqft`, `hectare`,
      `acres`, `ac`, `sqwa`. Menu order: metric, imperial, Thai, each
      small to large, like Length.
  - Owner wants rai-ngan-wa (used often). Decided 2026-11-08:
    - Unit `rnw` (long form `rai-ngan-wa`). As a number it is rai:
      `6800 [m2->rnw]` = 4.25, `4.25 [rnw->m2]` = 6800.
    - The result stays a number (rai); the faint right-hand side of the
      History line adds ` = 4-1-0`, like the twos hex suffix.
    - Format `4-1-0`, negatives `-4-1-0`, always decimal digits.
    - The wa part rounds by the Decimals setting; 100 wa carries to a
      ngan.
  - Input, decided 2026-11-08 (owner: keep it simple, adjust after use):
    - Typing `4-1-50` in: three plain numbers joined by `-` right before
      a tag whose source is rnw (`[rnw]` or `[rnw->...]`) read as one
      value, 4 rai + 1 ngan + 50 wa = 4.375 rai. Ngan and wa may exceed
      their range (`0-2-400` = 1.5 rai).
    - `[rnw]` alone is `[rnw->rnw]`: `4-1-50[rnw]+0-2-400[rnw]` gives
      5.875 with ` = 5-3-50` on the right. A line shows the rnw text
      when it has an rnw value or an `->rnw` tag.
    - Pitfall: without the tag right after, `4-1-50` is subtraction
      (`4-1-50 + 0-2-400 [rnw]` reads the first group as -47), so does
      `(4-1-50)[rnw]`; `6800 [rnw]` is 6800 rai; `10-4-1-50 [rnw]` is
      10 minus 4-1-50. The Input hint line shows how a group is read
      (`4-1-50 = 4.375 rai`); owner expects this to help most.
    - Simple rule kept: any line with an rnw value shows the rnw text,
      even a ratio (`4-1-50[rnw] / 0-2-0[rnw]` shows ` = 8-3-0`).

## 8. Owner requests 2026-11-10 (all built by 2026-11-11, released in 1.3.0)
- [x] Help (decided 2026-11-10, owner took all proposals): in-app Help
      window, topic list + search on the left, text on the right; text
      in `help/*.md` embedded in the exe; English first, Thai later;
      short reference with examples; topics 1-16 as proposed (getting
      started ... error messages). Extras: click an example to put it
      in Input, F1 opens the topic for the current window, a test runs
      every `line => result` example through the engine. Pictures of
      buttons and layout wanted: screenshots made by a harness
      (DrawToBitmap, light and dark) so they can be regenerated.
      First step: draft topics 1-2 for the owner to check the tone.
  - Text and pictures done 2026-11-10 (branch help-draft, owner
    checked); image links name the light file, dark theme swaps it.
    Help window built 2026-11-10 (branch help-window): File > Help
    and F1 (topic for the active window), list + search, examples
    click into Input, pictures by theme; stock WebBrowser control.
- [x] Window caption followed by the version: `SoftCalc [v1.2.0]`
      (owner 2026-11-10, done; faint/italic would need a custom-drawn title bar).
- [x] Graph Add Function / Equation: a gallery of example functions and
      equations with a small graph each; pick one to edit before adding.
      Built 2026-11-10: Add arrow > Examples..., 16 functions and 16
      equations (Logic/GraphExamples.cs), thumbnails drawn by the engine,
      Use opens the Functions editor or Add Equation filled in.
- [x] Graph Add as buttons (owner 2026-11-10): the Add split button's
      arrow is hard to hit; make three toolbar buttons Function...,
      Equation..., Examples... (shorten labels if the narrow Graph panel
      overflows them). Built 2026-11-10. Owner then: only the Graph
      window gets the buttons; the Advanced View sidebar keeps the Add
      split button (done).
- [x] Graph Examples with constants (owner 2026-11-10): each example
      gets a form with constants and a note on what each changes, e.g.
      `(x-a)^2+(y-b)^2=r^2`, note `centre (a, b), r = radius`; circle
      uses `(x-a)` (owner chose it so the centre reads (a, b)). Use...
      puts the form with the defaults filled in, not variables:
      `(x-0)^2+(y-0)^2=2^2`. Thumbnails use the defaults. Proposed
      forms, notes and defaults: `design/graph_examples_constants.md`
      (all 32; `x^y=y^x` has no constant); not to use names e, i, j, pi.
      Every form drawn through the engine before it goes in. Hint
      after Use (owner 2026-11-10): grey label with the form and the
      note, below the input; Functions editor puts it in the empty
      space under the lowest input, Add Equation grows 3-4 lines
      taller for it; shown only when opened from Examples. Built
      2026-11-10; the gallery shows the form and note under the tiles.
      Owner found sin/cos/tan thumbnails flat (calculator in Deg): the
      pictures are now drawn in radians (`plot_equation` takes an
      optional `angle`), the gallery and the hint say so outside Rad.
- [x] Owner test (2026-11-10): open examples from the gallery and edit
      them in the graph (change the numbers, check the notes hold).
      Owner 2026-11-10: graph OK.
- [x] Customize Ribbon: own icons for buttons (built 2026-11-11 as planned below). Owner asked: send the
      user to iconmcp.com to pick one and the program fetches it. To
      check: how the site offers an icon (copy SVG / download / a
      fetchable URL); `SvgIcon` draws only a small SVG subset (absolute
      M L H V C Z, line, circle, ellipse, rect), so other icons may
      need more of SVG; MIT licence note stays in About.
  - Checked 2026-11-11: iconmcp.com has no public SVG URL or API (JS
    site; `?icon=<name>` is a page). Its icon dialog has Copy SVG and
    Download SVG; outline icons match ours, Solid uses `fill-rule`,
    `stroke="none"`, and the site's SVGs use path `A` and `Q`.
  - Owner 2026-11-11: (1) no program fetch: the user copies the SVG
    on the site and pastes it, or picks a downloaded .svg file;
    (2) the SVG text is kept in settings.json on the ribbon item
    (`icon_svg`); (3) text-only commands (Deg, Hex, ...) can take an
    icon too, then Show offers Icon / Text / Both.
  - Plan: Edit Button gets an Icon row (20 px preview, Choose...).
    Choose Icon: Built-in, Open iconmcp.com, Paste (also offered when
    the window is reactivated with SVG on the clipboard), From
    file..., None; light and dark preview. `SvgIcon` gains path A, Q,
    S, T and relative commands, polyline/polygon, `fill-rule`,
    `stroke="none"`, `<g>` inheritance; anything else is refused with
    "can't draw: <element>". XML read with DTD off and no resolver,
    64 KB limit. Tests with outline/solid trash and an arc; Help
    12-ribbon and its picture.
  - Built 2026-11-11: `UI/IconPicker.cs` (Choose Icon), Edit Button
    Icon row, `RibbonItem.IconSvg`, `SvgIcon` rewritten (the 9 shipped
    icons render pixel-identical), `SvgIconTests`; a hand-edited
    icon that can't be drawn falls back to the command's icon. Help
    12-ribbon "Own icons" with two pictures. Owner checked 2026-11-11: OK.
- [x] Currency rates before the first fetch (owner 2026-11-10, built
      2026-11-10 as proposed): today a PC that was never online gets `Currency rates
      unavailable`. Proposed: `build/publish.ps1` fetches the ECB file
      at build time and embeds it (about 2 KB); with no `rates.xml` the
      app uses it, the note shows its date and `, offline`; a normal
      fetch replaces it once online. Build goes on without it when the
      ECB cannot be reached; dev builds embed nothing.

## 9. Owner requests 2026-11-11 (all built 2026-11-11, released in 1.3.0)
- [x] Customize Ribbon: Insert Space, a gap between buttons about half
      an icon wide (10 px at 100%).
- [x] Customize Ribbon: Insert Separator, a line between buttons that
      splits a group into parts.
  - To decide: a line inside a group only, or also something between
    groups; in a group of several rows a space or line fills one grid
    cell like a button; space width fixed or editable.
  - Sketch: special ids `Ribbon/Space` and `Ribbon/Separator` (like
    `Ribbon/Precision`), listed first in Available commands under
    "Ribbon", usable many times; added, dragged and removed like a
    button; no Edit; shown in the tree as `(space)` / `(separator)`.
  - Owner 2026-11-11: (1) a line inside a group; (2) one grid cell in
    a group of several rows is fine; (3) the space width is fixed.
  - Built 2026-11-11 as sketched (`RibbonGap` in Ribbon.cs, both 10 px
    at 100%; the separator is a ControlDark line as tall as the row).
    Owner checked 2026-11-11: OK.
- [x] Sidebar graph range (owner 2026-11-11: "looks auto-fitted all the
      time"). Cause: G3 (2026-11-07) fits the sidebar's Y to the
      functions; equations take no part. With the cubic example over the
      Graph window's wide 1:1 X range (about -28..28) Y runs to about
      +-22000, so the other lines go flat and the circle is a dot.
      Proposed: the sidebar draws the Graph window's range (X and Y as
      set), stretched to the panel; polar likewise uses R Max.
  - Owner 2026-11-11: the window's range at the window's scale; all of
    it in the panel, the other axis grown around the centre (shows at
    least what the window shows).
  - Built 2026-11-11: `PlotMath.SameShape`; the Graph window keeps its
    drawing area's width / height in `GraphSettings.PlotAspect`, saved
    as `graph.plot_aspect` (until the window was opened, the panel's
    own shape: the range as set). Polar draws a square in both, so
    the set R Max. The sidebar grid uses the set steps, coarser when
    lines would be under 4 px apart. Owner checked 2026-11-11: OK.

## 10. Making the GitHub repo public (owner asked 2026-11-11; to decide)
- [x] Licence for SoftCalc's own code: MIT (owner 2026-11-11), `LICENSE`.
- [x] Root README.md, English only (owner 2026-11-11).
- [x] Commit author e-mail shows in the public history. Done
      2026-11-11: all 179 commits and the v1.0.0 tag rewritten
      (git-filter-repo --mailmap), main and 13 tags force-pushed; trees
      unchanged; releases kept; backup mirror of the old history in
      D:\Projects\softcalc-history-backup-20261111.git. Owner
      2026-11-11: rewrite the history to the GitHub noreply address
      (tuinui98@users.noreply.github.com, as GitHub shows it); force-push, all 13
      tags re-made. Confirm the exact steps with the owner first.
- [x] Issues / pull requests from others: owner 2026-11-11, issues
      open, pull requests not accepted (README says why: clean room).
- [x] "private" wording in CLAUDE.md and STATUS.md.
- [x] After the push: owner turns on "Block command line pushes that
      expose my email" (GitHub Settings > Emails), reads the README and
      switches the repo to public. Owner 2026-11-11: all done.
- [x] Owner switched the repo to public (2026-11-11); backup of the
      old history deleted. Releases v1.0.0 and v1.2.0 kept; v1.3.0
      notes carry the SHA-256 of both exes, and publish.ps1 now prints
      them for every release.

## 11. Owner ideas 2026-11-11 (noted only; plan and discuss first)
- [x] Numeric Calc view: better size and layout, and scientific
      calculator buttons.
  - To discuss: which buttons (sin/cos/tan, inverse, log/ln, x^y, root,
    n!, pi, e, memory, parentheses, Deg/Rad), how they insert into Input
    (text like the menus do, so History stays expression based),
    resizable keypad, font scaling with Text Size.
  - Owner 2026-11-16: redesign the keypad with two modes. Basic: bigger
    keys filling the space, a key to show Scientific mode, AC, C and %.
    Scientific: with a 2nd key, modelled on the TI-89 the owner uses
    (owner works in History view otherwise). Design proposed, waiting
    for the owner's choice.
  - Built 2026-11-16 (not released; help after the owner's test):
    drawn keypad filling its row, a drag bar above it, Text Size. Basic
    5x5: AC, C (the last number), % (appends %, the engine's x/100),
    memory, 0 wide, = tall. Scientific adds five TI-89-like columns with
    2nd (next key only), STO then x/y, entry, dec/deg keys that cycle (a
    line in Input is then worked out in the new base), func and units
    open the Functions and Conversions menus. Owner 2026-11-16: % key back
    to appending % (the A*(1+B%) rewrite was tried and dropped); keypad
    no lower than 260 px; the base key keeps Input; 2nd in yellow.
    Help 2026-11-16: Views topic (Basic and Scientific keys, two
    pictures), RPN topic (= key). The engine has no nCr, cbrt or log (it has
    log10): rand, ^(1/3) and log10 are used.
- [x] Random tools (a section or window): built 2026-11-12/13, help
      updated; released in 1.4.0 (2026-11-15).
  - Owner 2026-11-12: a window of its own with tabs: Simple random,
    Password generator, and tabs the user makes for own lists (e.g.
    "what to eat": a list to pick from, options such as fried or
    omelette egg, and a list of shops to order from).
  - Owner 2026-11-12: Simple random and Password first, custom tabs
    later. Plan: design/random_plan.md.
  - Owner 2026-11-12: rand() whole/decimal by the arguments (`1.0`
    gives decimals), favourite word mixed in (b), Numbers tab as
    planned, clipboard wiped after 30 s, Numbers results not in
    History; plus round(), ceil(), floor().
  - Built 2026-11-12 (R0-R2): engine rand/rands/round/ceil/floor
    (tests/test_random.py), Tools > Random... with Numbers and Password
    tabs (Logic/RandomTools.cs, UI/RandomWindow.cs, RandomToolsTests),
    help 17-random and 03-functions Rounding. Owner to try it. Custom
    list tabs still to plan.
  - Owner 2026-11-12: coin words (Head/Tail default) and Insert Command
    done; Sort is now a button; Password symbol groups as tick boxes
    (tick appends the group after taking its symbols out, untick takes
    them out; Quotes and Slashes start unticked). Favourite word became
    a Signature written into each password (end / start / anywhere;
    strength counts the random part). Help waits until the
    Random work is finished (owner): 17-random still describes the old
    Sort tick and lacks the symbol groups.
  - Owner 2026-11-12: Advanced random tab with a shape list (13 shapes,
    drawn, with a histogram of the results), whole or decimal ranges,
    no "no repeats"; first tab renamed Simple random. Engine functions
    randbeta/randtri/randexp/randpeaks done (R3 in random_plan.md);
    the tab done too; owner tried it (tabs renamed Simple / Advanced /
    Password). Seed done (Source row, the window's own engine,
    protocol `draws`); New seed and the Entropy tab done (R5: sources
    side by side, Use as Seed, Mix into System). At release: README
    to list the Random window and that the beacons go on the network
    only when asked.
  - Owner 2026-11-13: help updated (17-random rewritten: seeds with
    checked examples, shaped functions, Source row, Simple, Advanced,
    Password with signature, Entropy; 03-functions Random row); all
    help pictures regenerated, new random-advanced and random-entropy.
- [x] Random window: card decks and draw tabs (owner 2026-11-12, design
      2026-11-14; design/random_plan.md R6-R7). Built 2026-11-14: the
      "..." tab (New draw, New deck, own and ready-made decks in English
      and Thai, CSV, pictures), draw tabs (steps pooling decks and
      extras, unticked cards, weights, No repeat pile with Shuffle,
      List / Slot machine / Dartboard with effects, Results, History,
      Stats, Clear draw, System or Seed), cards.json; help topic updated.
      Released in 1.4.0 (2026-11-15).
  - [x] Ready-made districts (928, English and Thai): built 2026-11-15
        from the owner's source, the Office of the Royal Society's list
        (data.go.th orst_0102, DGA Open Government License, credited in
        THIRD-PARTY-NOTICES); tools/make_districts.py corrects its slips
        (4 Chaloem Phra Kiat missing, 2 old names, Nong Chok/Nong Khaem
        swapped). Decks: Districts: all, and one per province. Not
        released yet.
  - [x] Conditions (owner 2026-11-14, built 2026-11-14): extra cards
        with "|weight" and ">>condition", Then row for deck cards, Save
        as deck, a card drawing from another deck (random_plan.md R7).
  - [x] Help and pictures for the 2026-11-14 fix rounds (done
        2026-11-15 when the owner called the topic done): Theme and
        Effects in Edit tab, List effect, Results/History/Stats buttons,
        Clear history, right-click menus, Dartboard spin, conditions
        (>>, |, Then row, Save as deck, Stats rows "1 → deck"), Add box
        weights, no spoilers, dartboard timing, slot rows, Spin wheel,
        drag bar, dartboard rings, card colours, [1,100] runs, Shuffle
        mixes the board.
- [x] New-user defaults (owner 2026-11-15, released in 1.4.0): the
      owner's ribbon (Angle Deg/Rad, Decimals, Tools with Random, View,
      History, Window; its icons built in), degrees, Advanced view at
      693x728, Samples with a rand line, graph y=sin(x) and y=x/360 over
      -360..360, a Spin draw tab (zodiac wheel). Existing settings keep
      theirs; an uncustomized ribbon follows the new default.
- [x] Crypto: balances and address checks; topic done 2026-11-16 (owner).
  - Possible: BIP39 mnemonic words (12/24) from a secure random source
    with the checksum word; check a typed mnemonic's checksum; maybe
    dice/coin entropy entered by hand.
  - Saving: encrypt the seed with a password (e.g. AES-GCM with a
    slow key derivation such as scrypt/Argon2) for import/export, and
    possibly an encrypted file to keep in e-mail.
  - To discuss before any build: risks of a seed ever touching a
    general-purpose PC, the clipboard and e-mail; the BIP39 word list
    licence; no network use; whether this belongs in a calculator.
  - Owner 2026-11-12 asked whether a real wallet can be made. Answered:
    making one (mnemonic, seed, keys, receive addresses) is possible
    offline with tested libraries (NBitcoin for Bitcoin, Nethereum for
    Ethereum, both MIT) checked against the BIP test vectors; sending
    needs transactions signed and broadcast (a node or service, or a
    PSBT handed to another wallet). Suggested: SoftCalc makes and checks
    the mnemonic and shows addresses; spending stays in an established
    wallet that imports the same words.
  - Owner 2026-11-15: scope narrowed to **checking balances and checking
    that an address is valid** (no keys, no seeds, no signing in
    SoftCalc). Owner 2026-11-15: BTC, ETH, USDT on ERC-20 and TRC-20;
    CoinGecko prices; public APIs with endpoints that can point at an
    own node. Plan: design/crypto_plan.md (C0 offline address checks,
    C1 balances on demand, C2 monitor); owner's answers in it.
  - [x] C0 built 2026-11-15: Tools > Crypto... (Address, Fees), coin
        units in lines. Not released.
  - [x] C1 built 2026-11-15: Balance tab (BTC, xpub/zpub, ETH +
        USDT-ERC20, TRX + USDT-TRC20), CoinGecko prices also in lines
        (`[btc->thb]`), default Ethereum RPC ethereum-rpc.publicnode.com.
        Not released.
  - [x] C1 tested by the owner 2026-11-16 (BTC, ETH, Tron, x/y/zpub and
        Taproot xpub through blockstream.info). Fixed: public services
        asked 1 s apart with waits when busy (mempool.space blocked the
        IP after ~20 quick calls), one-case ETH warned in Balance too,
        Services dialog resizable.
  - [x] C2a built 2026-11-16: Watch tab, tray notifications, poisoning
        and dust warnings (design/crypto_plan.md). Not released.
  - Later, with the hardware-wallet project (not a TODO here): C2b watch
        xpubs / descriptors through an own node. Owner 2026-11-16:
        today's addresses are exchange deposit addresses (Bitkub,
        Binance; money only passes through), so C2a watches single
        addresses; xpub/descriptor watching (C2b) waits for the
        hardware-wallet project, which needs an own node.
  - [x] Help 2026-11-16: help/18-cryptocurrency.md (coin units, prices,
        the Address / Balance / Watch / Fees tabs, own nodes, privacy),
        three pictures; menu renamed Tools > Cryptocurrency... Owner
        2026-11-16: the crypto topic is done; full service (C2b, own node,
        Tron through an own node, Lightning invoices) comes with the
        hardware-wallet project.
    The hardware-wallet discussion went to
    D:\Projects\esp32-hardware-wallet\NOTES.md (a separate project).

## Next release (owner 2026-11-19, after 1.6.0)
- [x] Desktop Graph > File > Save as bitmap...: suggest the name with the
      local time, as the web/APK PNG and Export do:
      `SoftCalc-graph-YYYY-MM-DD-HHmm.png` (now `graph.png`,
      UI/GraphWindow.cs SaveBitmap; HistoryStore.ExportName has the stamp).
- [x] Desktop Numeric view: a smallest window size, so the keypad is
      never too small to draw all its keys, and the height always shows
      at least one History entry.
- [x] Desktop Numeric view hides the ribbon now; owner: like the other
      views, hide it only when View > Show Ribbon is off.
- [x] Owner 2026-11-20, built: every view's smallest window: the menu bar
      and the widest ribbon group across; the menu, the whole ribbon when
      shown, Samples and Input and one History entry down (Numeric: the
      keypad at its lowest and its labels' width). Advanced: the sidebar
      keeps Graph's toolbar, list and a plot as tall as the Variables box
      at its smallest, and Variables one row; narrowing it narrows History
      first, then both together once they are as wide (MainForm.Sizes.cs).

## Next release (owner 2026-11-20, after 1.7.0)
- [x] Export / Import also carry the user's own card decks: a third file
      `SoftCalc-decks-<local time>.json` beside the History and .pcf, on
      the desktop (File > Export / Import) and the web (⋮ > Export /
      Import); Import adds, never replaces (as the .pcf). Proposed: decks
      only, without draw tabs and pictures; unticked cards, No repeat
      piles and tab options stay per device. To confirm with the owner
      before building.
  - Owner 2026-11-23: one zip file `SoftCalc-decks-<local time>.zip`
    (`decks.json` + `pictures/<hash>.png`, a shared picture stored once)
    instead of the .json; pictures go along. Desktop: File > Export Decks /
    Import Decks and also the Random window's "..." tab; web: ⋮ Export /
    Import and the Cards tab. Only own decks (ready-made ones are in both
    apps); a card's `off` goes along. Import: a deck with the same name
    and the same cards is skipped; same name, other cards: added as
    `name (2)`; past the deck limit skipped and counted. The web keeps
    the pictures it cannot show yet, so an export from the web still
    carries them. Zip read with limits (size, file count, no paths out of
    the folder). Draw tabs not exported.
  - Built 2026-11-23 (DeckTransfer.cs; web decks.ts and its own small zip
    reader/writer zip.ts, no library): File > Export Decks / Import Decks,
    the "..." tab's Import decks / Export all decks; web ⋮ Export > My card
    decks / All, ⋮ Import takes the zip, Cards tab Import decks / Export
    all decks. A small PNG comes in as it was, so its name stays the same
    both ways. To check by the owner on the desktop and the phone.
- [x] Desktop ribbon rows (owner 2026-11-22): a group can be locked to
      start row 2 (Customize Ribbon). Every group after it follows it on
      row 2. The groups before it fill row 1; when the window is narrow,
      what does not fit runs on to row 2, and the locked group carries on
      straight after it on that row, without starting a new one. The first
      group cannot be locked. Maybe also rows 3 and 4 (rare): rows are
      put in order by themselves (a lock to row 3 with none to row 2
      acts as row 2; locks never go backwards). A row that is too narrow
      runs on to the next as now (owner 2026-11-22). Built 2026-11-23,
      owner OK: Edit Group > "Start a new row" tick box; the Customize
      tree shows "row n" (RibbonLayout.Rows).

- [x] Input draws from a deck (owner 2026-11-24): one engine function
      `card("Deck name", [count], [no repeat])`. The app sends the engine
      the decks (my own and the ready-made ones in the language chosen;
      card names and weights) at start and after each change; the engine
      stays without file I/O. Draws by weight with the engine's generator,
      so `rands(seed)` repeats them. Leaves out only the cards saved to
      start unticked (the jokers), not the Cards tab's ticks or piles;
      no repeat holds within the one call. A card named like a number
      gives a number (usable in sums), else text in History; several
      cards: a list. A quoted name is new to the parser (only here).
      No card values for the playing cards (not needed). Desktop, web
      and APK alike.
  - Built 2026-11-24 (engine cards.py, protocol `decks`): several number
    cards come out as `{3, 5, 1}`, the form a matrix row will take
    (owner: numbers drawn should go on into matrices; the engine has no
    matrices yet, so it is text for now); curly quotes from a phone work.
    Desktop sends cards.json's decks before a line when the file changed;
    the web when the decks change. Owner 2026-11-24: the deck name typed
    picks the language (ready-made decks go in English with Thai aliases);
    Insert Command on the draw tab, the ... tab and the web Cards tab.
    Owner OK; help updated (03, 14, 17, 12-ribbon).

## Next release (owner 2026-11-24, after 1.8.0)
- [x] (1.9.0: engine 1.9.0, test_version.py, publish.ps1 BLOCK 0) The web app and APK 1.8.0 say "Engine 1.7.0 ready in ...": the
      engine's own version (`engine/softcalc_engine/__init__.py`
      `__version__` and `engine/pyproject.toml`) was not raised with
      `<Version>` in SoftCalc.csproj. Fix next release: raise both to the
      release's version, and make the release steps (publish.ps1, a test)
      fail when the engine's version and SoftCalc's differ.
- [x] (1.9.0: desktop, Android and web icons; IconMaker --web) The program icon's number: 1.23 becomes 1.98 (owner 2026-11-24);
      tools/IconMaker draws ui/SoftCalc/softcalc.ico, and the web/APK icons
      come from it too (check which).

## Next release (owner 2026-11-24, after 1.9.0)
- [x] (released in 1.10.0; in the hint line under Input, owner) Desktop: the time each line took, as the web shows it (status
      "Took 0.23 s" after every line, "Working... 1.4 s" counting after a
      second). The desktop has no status line yet: where it goes is to
      settle (the hint line under Input, or the window's title).

## Matrices (owner 2026-11-24; plan in design/matrix_plan.md)
- [x] (released in 1.9.0) Matrix functions in the engine. Owner 2026-11-24: written with
      `[ ]` (`[1, 2, 3]`, `[[1, 2], [3, 4]]`), but first check for
      certain that it cannot clash with conversions and formats (plan
      step X0); one-line display, a table later; a list fits as a row or
      a column; at most 10000 cells, inv/det/solve at most 50x50;
      variables, $n and the .pcf hold matrices; no RPN.
  - [x] Round 1 built and merged 2026-11-24 (X0-X3): lists and matrices,
        25 functions, Functions > Matrix, hints; checked against SymPy
        (1388 cases), which found and fixed det 0 with decimal cells.
        Help 16-errors has the list/matrix errors and the accuracy notes.
  - [x] Help topic 19 "Lists and matrices" (2026-11-24, owner: matrix
        topic done), shared by desktop and web; Random and Functions point
        to it; pictures matrix.*.png, menu-functions and menu-conversions
        (Matrix group, Cryptocurrency) remade.
  - [x] Round 2 A-C (2026-11-24): unit tags on a list; median, stdev,
        stdevp, variance, variancep, norm, rank, eig; the "digits may be
        off" note.
  - [x] Round 2 D (2026-11-24): a matrix result as a table in History,
        desktop and web; Copy as Table.
  - [x] fill, reshape, seq stepping like a deck, reverse, cumsum, count
        (owner B4, 2026-11-24).
  - [x] Timed 2026-11-24 (web/time_matrix.mjs, owner's phone 3 s and
        tablet 4 s for inv 50x50); then one LU on plain lists for det, inv,
        solve and A^-n, eig at the working digits: inv 50x50 at 64 digits
        1.26 s -> 0.23 s desktop, 1.48 s -> 0.35 s web on the PC. The web
        status line shows "Working... 1.4 s" after a second, then "Took 2.1 s".

  - [x] (built 2026-11-26: catalog "subgroups", ribbon ids kept) Functions > Matrix in groups (owner 2026-11-25): the 38 sit in
        one flat submenu today (server.py CATALOG "Matrix"). On top the
        ten used most: det inv solve transpose eig identity fill seq sum
        mean; a separator; then four submenus:
        Build (identity zeros ones diag fill seq reshape randm),
        Size and pick (rows cols len at row col),
        Linear algebra (transpose det inv trace rank solve eig dot cross norm),
        Arrange (sort reverse cumsum); the statistics went to Functions >
        Statistics (owner 2026-11-26).
        The ten stay in their groups too, so each group is whole.
        CATALOG must nest (items and submenus in one group); desktop menu
        and web; ribbon buttons made from the old Matrix menu keep working;
        menu-functions help picture after the owner finishes the topic.

## Statistics (owner 2026-11-26)
- [x] (built 2026-11-26) Functions > Statistics, a group of its own after
      Matrix: sum prod min max count mean median stdev stdevp variance
      variancep. Matrix > Statistics taken out (owner 2026-11-26); sum and
      mean stay in Matrix's top ten; old ribbon buttons find them here.
- [x] (rounds 1 to 3 done 2026-11-26: stats.py, checked against SymPy, help 20 and 03; Special Functions group) Functions still to add, then submenus (Descriptive, Counting,
      Distributions, Two variables). Names proposed, check each against
      units and names first (range, mode, ...); mpmath has gamma,
      binomial, erf/erfinv, ncdf and the incomplete gamma/beta, so all at
      the working precision.
      Round 1: comb(n, k) perm(n, k), mode, percentile, quartile, normcdf
      norminv, randnorm(mean, sd) (the shaped draws have no normal yet).
      Round 2: normpdf, binompdf binomcdf, poisspdf poisscdf, covar covarp,
      correl, slope intercept rsq forecast; gamma, erf erfc; range iqr
      geomean harmean zscore; randbinom randpois.
      Round 3 (owner 2026-11-26): t, chi2, F (pdf, cdf with a range, inv),
      skew skewp kurt kurtp, wmean, geometpdf geometcdf, expcdf.
      Left out (owner 2026-11-26, nothing missing): sumsq (sum(list^2)),
      statistics per column (mean(col(A, 2))), cov(A) and corr(A); hypothesis
      tests (tcdf / tinv give their p-values and critical values).

## Conversions (owner 2026-11-24)
- [x] One Conversions > Cryptocurrency submenu (Bitcoin, Ethereum, Tron,
      Tether); a coin unit also goes to the other coins and the common
      currencies; old ribbon ids still work. Merged 2026-11-24.

## Later (owner 2026-11-23, a separate piece of work)
- [x] (released in 1.10.0; help 17 and 14 updated 2026-11-24) Deck covers, desktop built 2026-11-24 (branch deck-covers; mock-up
      https://claude.ai/artifact/EaFVN9n5friaqiXuDvgLnB): the ... tab shows
      decks as covers or a list; Cover... and the editor's Cover row set a
      deck's own picture, else the first card's picture, its colours or
      its first letter (DeckCovers); Edit deck shows cards as pictures,
      View large / double-click / Space opens CardViewer (arrows, Esc,
      Use as cover); pictures are kept at 512 px (was 128); the cover goes
      in the decks zip. Left: the web (it drops a deck's cover on its own
      export until then), Help 17 and its pictures, showing a drawn
      card's picture (all done in 1.10.0: a drawn card's picture shows in
      Results; noted 2026-12-03 so it is not listed as open again).
      Ready-made Playing cards has pictures (owner 2026-11-24): heratexx's
      four-colour deck (CC0) and jokers drawn to match, data/cards/playing/,
      tools/render_cards.py, embedded as ready:playing/*.png; Copy to my
      decks stores them as the user's own. Web: to do with its covers.
      Countries have their flags (owner 2026-11-24): flag-icons 7.6.0 (MIT),
      the 196 used in data/cards/flags/, ISO code as countries.txt's 4th
      column, 512 x 384, embedded as ready:flags/<code>.png.
      Web built 2026-11-24 (branch web-deck-covers): the Cards tab's deck
      button opens the decks as covers; a deck's cards show as pictures
      (on white), a tap shows one full screen (swipe, Use as cover, Leave
      out); ready-made pictures come from the build (covers.ts); Copy to my
      decks keeps them; the cover goes through the decks zip. A letter
      cover takes the part after ": " (Districts: Bangkok is B), both apps.
- [x] (first note) Deck covers: a new deck chooser that shows each deck's cover; the
      default cover is one of the deck's card pictures. Maybe pictures for
      the ready-made decks too, at least the playing cards. Free-licence
      candidates found 2026-11-23 (licences to check again before use):
      GreyWyvern set (CC0, SVG, opengameart.org/content/greywyvern-playing-card-set),
      Kenney Playing Cards Pack (CC0, PNG pixel art, kenney.nl/assets/playing-cards-pack),
      Classic 4-color poker deck (CC0, SVG), Jumbo index cards (CC0).
      Avoid Byron Knoll's set (public-domain claim not backed up).

## Hints (owner 2026-11-24)
- [x] (built 2026-11-26: hints.py RANDS_EMPTY_HINT) rands hint: today one hint for `rands(` (hints.py "rands"), and
      "rands(): unpredictable again" sits at its end, cut off on a narrow
      window. Give `rands()` (empty brackets) a hint of its own that says
      it takes a new seed from the system, e.g. "rands() - a new seed
      from the system: the draws after it are unpredictable again"; keep
      `rands(` for the seeded form. Desktop and web.

## Help from the Input box (owner 2026-11-24)
- [x] (built 2026-11-26: `?word`, HelpFind.cs / helpfind.ts, heading ids) Type help + a keyword in Input to open Help at that heading, desktop
      and web. Today Help opens a whole topic only (20 files); headings
      `#`-`####` render with no id, and search only filters topics and
      scrolls to the first mark. Needs: an id per heading (## and ###),
      a keyword index (heading words, function names such as det, fill,
      card), the command's form (`?det` / `help det`; neither is taken in
      the engine) and what a keyword with several matches does. Owner
      2026-11-24: both desktop and web; the command's form is settled
      when the work starts.
  - [x] (built 2026-11-26: More: lines in help 02, 03, 17, 19; WebHosts) Links out for the harder functions (owner 2026-11-24): links,
        not fetched text (offline, the typed word stays private,
        licences). A "More:" line under a function in Help, from one
        function -> URL table: NIST DLMF for special functions (stable
        section URLs, e.g. dlmf.nist.gov/5.2 for gamma), the NIST/SEMATECH
        e-Handbook for statistics, OEIS for sequences, MathWorld as the
        fallback, mpmath docs for what the engine computes (branch cuts).
        Check each site's terms again before use.

## Two signs in History (owner 2026-11-26)
- [x] (built 2026-11-26: engine bracket_signs in display_line; help 02) A line with two operators in a row (`2+-3`, `--2`, maybe `2*-3`)
      shows, after it is calculated, how the engine read it: faint on the
      right of History, with brackets: `2+(-3)`, `-(-2)`, `2*(-3)`. The
      display line (engine display_line, as `5-(-3)` for a negative
      variable) adds the brackets around the signed value.
      Owner 2026-11-26: every case of two operators in a row (`2*-3`,
      `2^-2`, `5 mod -3` too). Order: the signed value gets its brackets
      first, then names and draws take their values in the same line
      (`x*-y` -> `2*(-(3))`-style, to settle the exact look); a line whose
      right-hand text is a result rather than the sum (mode ties `[3, 1]`)
      shows that result, not the bracketed sum.

## Implicit multiply in History (owner 2026-11-26)
- [x] (built 2026-11-26: engine bracket_implicit; help 02) The faint line on the right turns a number-name product (`3x`) into
      `3*3`, which loses its binding: implicit multiply binds tighter than
      `/`, `^` and `mod`, so the shown line reads as another sum. Bracket
      the product when its value goes in. Found (x=3):
      `2/3x` = 0.222 shows `2/3*3` (want `2/(3*3)`);
      `2^3x` = 512 shows `2^3*3` (want `2^(3*3)`);
      `1/2x^2` = 1/18 shows `1/2*3^2` (want `1/(2*3^2)`);
      `2 mod 3x` = 2 shows `2 mod 3*3` (want `2 mod (3*3)`).
      Already right: `2/3*x`, `2x`, `3x!`, `2x%`, `6/2(x)` (keeps the
      implicit `2(3)`), `x^2` with x<0 (`(-2)^2`). No brackets when
      nothing binds against the product (`2x+1` -> `2*3+1`).
      Owner 2026-11-26: always bracket a product holding a name, except
      when it is the whole line (`2x`, `-2x`) or brackets, commas or a
      sign's brackets already hold it (`sin(2x)`, `2*(-3x)`); so
      `2x+1` shows `(2*3)+1`.

## Reference values for inverses (owner 2026-11-26)
- [x] (built 2026-11-27: make_stats_reference BLOCK 10, 62 cases; closed forms
      plus bisection on SymPy's cdf, since the engine itself uses mpmath) `tinv`, `chi2inv`, `finv` are checked only by round trip
      (`tcdf(tinv(p, df), df)` = p), with one direct `tinv` case. Add
      10-20 direct reference values each, found with mpmath at 60 digits
      (findroot on the cdf), not SymPy (its nsolve hung for 57 min);
      into data/stats_reference.json, so check_calc stats shows them.

## vdot (owner 2026-11-26)
- [x] (built 2026-11-27: matrix.vdot, 40 SymPy cases) `vdot(a, b)`: conjugates the first list, sum of conj(a_k)*b_k
      (numpy.vdot), for complex vectors; `dot` stays bilinear. Matrix >
      Linear algebra, hint, help 19, SymPy reference cases.

## QR codes (owner 2026-11-26; low priority, owner 2026-11-26)
- [x] A QR code from the Input text or a History line (the answer or
      the whole line), desktop and web. Offline; a library rather than
      our own encoder (candidates: QRCoder MIT for C#, qrcode-generator
      MIT for the web; check versions and licences, notices, exact npm
      pin). To settle then: shown text or full digits, a matrix's form,
      too long (version 40: 7089 digits, 2953 bytes, Thai ~980 letters),
      error level, dark on white with a 4-module quiet zone in both
      themes, Copy image / Save PNG / Share. Tests decode it back
      (ZXing.Net in the test project, jsQR in vitest). Scanning a QR
      into Input is separate work (camera permission).
      Proposed 2026-11-26, not settled: History menu QR Code... and Input
      menu QR Code of Input... (web: the History line's menu, More for
      Input); Result / Expression and Result / Table (a matrix) as the
      Copy menu, Result first, text as shown; level M, dropping to L when
      too long, else "Too long for a QR code (N of 2953 bytes)"; UTF-8
      set explicitly, checked with Thai.
- Owner 2026-12-03 (desktop first, web after): libraries allowed
  (QRCoder 1.9.0, qrcode-generator 2.0.4; ZXing.Net 0.16.11 and jsQR
  1.4.0 for tests only). Desktop since 2026-12-08: ZXing.Net 0.16.11 makes and reads codes in the app; QRCoder removed (owner: one library, mask choice later).
  - [x] (built 2026-12-03, desktop) Engine `:qr text`: `$n` in the text is result n as shown, `#n`
        line n's expression as typed (`:qr #3 = $3`); `:qr` alone takes
        the clipboard's text (the UI reads it). The engine gives the
        final text and whether it fits; the UI draws.
  - [x] (built 2026-12-03, desktop) A QR code window: the code and its text; History / Result
        buttons put a History line in, ◀ ▶ go through the list; Save as
        image (PNG). More of its UI later.
  - [x] (built 2026-12-03, desktop) Send via QR code... in the History,
        Input, Variables and Graph functions menus (one shared item builder; the menus
        stay their own).
  - [x] (built 2026-12-08, desktop) Whole sets: `:qr vars`, `fns`,
        `defs`, `graph`, `all` as .pcf text (owner: names OK); read back,
        Add to definitions adds (a name in both takes the code's, as a
        phone's Import), Graph equations added and drawn.
  - [x] (built 2026-12-08, desktop) Other programs' forms
        (export_forms.py): Wolfram Language, a Wolfram|Alpha link,
        MATLAB / Octave, Python (NumPy), LaTeX (owner: as proposed, ก-จ).
        A function, variable, expression or Graph equation, with the
        definitions it uses first (the link puts values in); the angle
        setting followed; "Can't write fv() in MATLAB" for what has no
        counterpart. `:qr matlab f`; Copy as ▸ and QR code as ▸ in the
        Input, Variables and Graph list menus; Form ▾ in the QR window.
  - [x] (built 2026-12-16, desktop; owner: 1-4 of the proposal) More forms:
        Excel / Sheets cells (A1, B1, ...) and LAMBDA, GeoGebra Input
        text, Desmos LaTeX, a Google search link. Desmos and GeoGebra take
        no formula in a link (searched): their text is pasted.
  - [x] (built 2026-12-16; owner: 5, 6, 7, 11) Unicode text, Word
        UnicodeMath, JavaScript. The Math Solver link was dropped: the site
        was retired 2025-07-07 (owner's test: its link failed). The LAMBDA
        form calls itself on A1, B1 (Sheets refused an uncalled LAMBDA);
        Google gets f(x) = ...; LaTeX lines in aligned; GeoGebra lines in
        Execute({...}) (owner's tests).
  - [x] The web and the APK: the same. Plan (owner 2026-12-16): zxing-wasm
        (MIT, 3.1.9, one library to make and read, its .wasm in the app);
        the text forms ported to TypeScript and checked with the desktop
        against data/qr-cases.json (ui/SoftCalc.Tests/QrCasesTests.cs writes
        it); rounds W1-W6 in order; the APK's native work (W6) decided later.
    - [x] (built 2026-12-16) W1: ⋮ > QR code, History line > QR code
          (Result / Line / Line = result), `:qr text`, `:qr` alone (the
          clipboard); the code drawn as typed (M, else L; every mask
          scored as the desktop); Camera (back camera, a frame every
          0.25 s; the APK asks for the camera), Picture, Clipboard; what
          a code holds with Open link / Call / Message / E-mail / Map,
          the Wi-Fi password (Show, Copy, cleared in 30 s), Add to
          definitions; several codes listed; Save (PNG and SVG), Copy
          text, To Input. zxing-wasm cannot write UTF-8 without an ECI
          mark: Thai codes carry one (the desktop's none); it may mix
          modes, so a code can be a version smaller than the desktop's.
    - [x] (built 2026-12-17) W2: Link, Wi-Fi (and `:qr wifi` alone),
          PromptPay, Make (phone, SMS, e-mail, contact, event) as sheets
          from the bottom; Convert to; History's Copy as... and QR code
          as... (owner 2026-12-17). The texts checked against the
          desktop's (data/qr-cases.json payloads).
    - [x] (built 2026-12-17, desktop and web) Edit a code (owner): a
          text made, read or typed of a known kind (link, Wi-Fi, PromptPay,
          phone, SMS, e-mail, contact, event; Place on the desktop) gets
          Edit, its form filled in (QrFields.cs / fields.ts, shared cases
          in data/qr-cases.json edits). What the form cannot hold is named;
          for a contact or an event, Keep them at the end of the note
          (ticked), else left out. UTC times in local time.
    - [x] (built 2026-12-17) W2b: Place under Make, with Here (the
          browser's or the APK's place; location permissions in the APK)
          and Map ▾ (the 5 sites, new tab); Found: lat, lon under the
          field. A short map link cannot be followed by a browser: Open
          link opens it in a new tab to copy the full link (owner); the
          APK's own look-up stays in W6. Cases in data/qr-cases.json.
    - [x] (built 2026-12-20) W3: a Code fold under the text box (owner):
          QR / 1D / 2D; Level, Version, Mask with the penalty table and
          weights; barcode kinds (barcode.ts as Barcode.cs), height,
          Turned; Data Matrix Square or Auto (no forced rectangle in
          zxing-wasm, owner OK). Kept between visits but version and
          mask. Cases in data/qr-cases.json barcodes.
    - [x] (built 2026-12-20) W3 camera: tap to focus, pinch zoom, light
          button, a square read box (70% of the width), 1920x1080, a
          white margin round a code on a dark page, Time scans with a
          scan log (copy, save .tsv) and the scan pages (test kit). The
          APK's camera is native (CameraX + zxing-cpp, every ABI): the
          WebView gives no zoom (owner 2026-12-20).
    - [x] (built 2026-12-21) A code read from a picture or the camera
          shown as read (zxing's symbol), with its version, level, mask
          (extra) in the Code fold and whether SoftCalc makes the same
          (every module, or how many differ); a tap on the text box makes
          SoftCalc's own, settings back to Auto (owner 2026-12-20). QR,
          Data Matrix, Aztec; PDF417 and 1D give no modules (drawn by
          SoftCalc). The APK sends the found square as a grey JPEG, read
          again by zxing-wasm (zxing-cpp's Android wrapper has no module
          matrix; owner 2026-12-21: OK if every module matches).
    - [x] (built 2026-12-21, tested by the owner) Desktop: the same read-back
          of a code's settings (QrReadBack.cs: the QR detectors run again,
          each symbol decoded to match its text, level and mask from the
          format bits; a mirrored code put right). Drawn as read until the
          text or a code setting changes; the info line says how many
          modules SoftCalc's own differs in at the read settings.
    - [x] (done 2026-12-21) Release: THIRD-PARTY-NOTICES for the APK's
          CameraX, zxing-cpp, Kotlin and what they bring (Guava, Dagger,
          coroutines, annotations; checker-qual MIT), and the web's
          zxing-wasm and Phosphor icons (tools/make_web_notices.py).
    - [x] W4: Style, icons, Saved (owner 2026-12-21: three rounds;
          a colour by tapping a part then a swatch; Saved exported and
          imported as the desktop's qr-codes.json; a code read from
          elsewhere can be styled too).
      - [x] (built 2026-12-21) W4a Style (art.ts, the desktop's
            QrArt.cs): colour sets and six colours (tap a part on the
            code or in the list, then a swatch or any colour), dot and
            corner shapes, frame, space, a caption typed or from the
            code, a logo (a picture, made at most 512 px, Auto level H);
            the styled code read back with a warning; Save picture
            styled. A code as read is styled as it is.
      - [x] (built 2026-12-21) W4b Texts above and below (two lines
            each, typed or from the code), font (Auto, Sans, Serif,
            Mono, Rounded), bold, italic, size (Auto or %), the kind's
            icon below; Decorations: the desktop's 100 Phosphor icons
            (fill and line, loaded when needed) and pictures (256 px),
            dragged on the code and pinched to size, kept off the code;
            a picked one's colour, Smaller, Bigger, Remove.
      - [x] (built 2026-12-21) W4c Saved: a Saved sheet (Save as new,
            Update the one opened, Open, Rename, Copy, Delete asked,
            search past 5); kept in IndexedDB with the style and its
            pictures; a Wi-Fi password or PromptPay ID asked first; the
            name from what the code holds (never a password). Export and
            Import one JSON file ("Format": "softcalc-qr-codes",
            qr-codes.json's fields, pictures as data URLs); the desktop's
            Saved tab got Export... and Import... for the same file.
    - [x] (built 2026-12-21, tested by the owner) W5: Print... as the
          desktop's (copies, code size in cm, gap, margins, A4/A5/Letter,
          portrait/landscape, centred, cut lines or crop marks, each copy
          another mask), a page preview; pages as SVG in mm with @page,
          so a code prints at its size. Browser: window.print() (its
          dialog saves a PDF). APK: Android's print dialog
          (DisplayPlugin.java, a printer or Save as PDF). Save pages as
          PNG (300 dpi). Full screen: the code on white as large as the
          screen allows; a browser's Fullscreen API and wake lock, the
          APK without bars, kept on, at full brightness (owner
          2026-12-21: A4 A5 Letter enough; brightness yes).
    - [x] (built 2026-12-21, tested by the owner) Share and web search in
          the QR view: Share ▾ (the text, the picture, or both) through
          Android's share sheet in the APK (HandsetPlugin.share) and
          navigator.share in a browser; Search the web for a plain text,
          Look up the product (EAN/UPC) or the book (ISBN 978/979) on
          Google, only when the owner presses it.
    - [x] Print several Saved codes on one sheet (labels of different
          codes), web and desktop (built 2026-12-21: Print several... in
          Saved; copies of each, each its own style, one code size, the
          cell the largest picture, a smaller one centred).
    - [x] (built 2026-12-21, web and APK) After Print several:
          Back closes one layer at a time (Print several > Saved > QR >
          the calculator; ⋮ lists step back one list; Timers' pages);
          the QR sheets sit above the keyboard and keep their parts'
          height (the copies list had gone to nothing on a phone and
          under a tablet's number pad); − and + by each copies box;
          Saved shows a tapped code (its picture and text, pinned on
          top) until Open; Update by Saved on the main row only while
          the open code differs from the kept one, gone after Update or
          Clear (Clear ends editing the kept code); Save works on an
          http page (crypto.randomUUID is https only).
    - [x] W6 (APK, native): Google Maps share into the app and Look up
          of short map links (2026-12-21, below); Share a picture in
          Share ▾.
          [x] (built 2026-12-21, tested by the owner) Join a read Wi-Fi network
          (owner 2026-12-17: Wi-Fi reads, the browser cannot join it):
          the APK's Join network opens Android's "Save this network?"
          dialog (ACTION_WIFI_ADD_NETWORKS, Android 11+; WPA, SAE, open),
          the Wi-Fi settings for WEP or older Android. PromptPay read: no open button (no standard link
          into bank apps); a share of the picture to the bank app is W6.
          [x] (built 2026-12-21) Home screen shortcut straight into the
          QR view's camera: the app icon's long-press "Scan QR"
          (res/xml/shortcuts.xml), pinnable; no start screen, the engine
          4 s later or when QR closes; a running app opens the camera again.
          Measured with adb (SoftCalcTime log lines): first camera frame
          cold 1.6-1.8 s (iQOO), 1.8-1.9 s (tablet); warm 0.9-1.2 s.
          [x] (built 2026-12-21, owner to add and test) the Scan QR tile in
          Quick Settings (ScanTileService; unlock first on a locked
          screen). The scan log has bytes and version columns (big.html
          makes random sizes). Owner tested the tile 2026-12-21: OK.
          [x] (built 2026-12-21, owner to add and test) a SoftCalc tile
          that opens the calculator as the launcher icon does
          (CalcTileService; both tiles share LaunchTileService).
          [x] (built 2026-12-21) Early camera: a cold start on the link
          opens the camera in ScannerPlugin.load, hidden, while the web
          view loads; the page's start places it. First frame cold
          1.31-1.36 s (iQOO), 1.34-1.42 s (tablet), from 1.6-1.9 s.
          Large codes (random 50-2892 bytes, a new one each second, both
          APKs read all): phone decode 21 ms (v1-10) to 35 ms (v36-40),
          tablet 30 to 47 ms; a v36-40 code read about 80 ms later.
  - [x] (built 2026-12-08, desktop) Wi-Fi: Wi-Fi... in the QR window, a
        dialog (name, password with Show, WPA/WEP/None, hidden) gives
        WIFI:T:..;S:..;P:..;H:true;; with \ before \ ; , : ". Nothing
        kept, not in History. `:qr wifi` (built 2026-12-15): alone the
        form; `:qr wifi name password [wep] [hidden]` the code, kept in
        History as typed.
  - [x] (built 2026-12-15, desktop) Round 7, more kinds (owner: Link,
        Wi-Fi, PromptPay, Open file, Clipboard in view; the rest under
        Make ▾, window wider): tel:, SMSTO:, mailto:, vCard 3.0, VEVENT,
        geo:. One form each; a wrong field named. Owner's phones: Phone
        opens the dialler; SMSTO did not open SMS, VEVENT only copied.
        So (2026-12-15) a Form list to try and cut later: SMS as SMSTO,
        sms:?body= (Android), sms:&body= (iPhone); an event as VEVENT,
        a whole iCalendar (CRLF, UID, DTSTAMP, UTC), a Google Calendar
        link, an Outlook.com link. Place takes map links (Google, OSM,
        Bing, Apple, Longdo) and the clipboard's; Look up follows a
        maps.app.goo.gl link's redirects; Open map ▾ with the sites kept
        (settings qr.MapSites).
  - [x] (decided 2026-12-15) Keep every SMS and event form; none cut.
        2026-12-15: Android sms:?body= opens SMS (now first); Google
        Calendar link adds the event (now first); SMSTO and VEVENT only
        copy; iPhone sms:&body= garbles the number on Android (needs
        an iPhone); Outlook not tried (not signed in).
  - [x] (built 2026-12-21, APK, tested by the owner) Place from a Google Maps
        share: SoftCalc in Android's share sheet (SEND text/plain); a
        map link or coordinates open the Place form, a short link is
        looked up at once (HandsetPlugin.resolveLink follows its
        redirects, a consent page skipped), any other text becomes a QR
        code. Checked with adb on the tablet: a full map link (cold) and
        a plain text (warm). Here built in W2b (2026-12-17).
  - [-] Web: a share target for the installed PWA: dropped (owner
        2026-12-21: not on the web; the APK has its own).
  - [x] (built 2026-12-21) APK: a scan started from the Scan QR tile or
        the Scan QR shortcut (owner: both) opens with Scan log folded, Time scans unticked, and
        the Code and Style folds folded, whatever was kept (owner
        2026-12-21).
  - [x] (built 2026-12-08, desktop) Round 1 of the window ideas below:
        the text box can be typed in (the code follows after 200 ms), a
        bytes bar (mark at 300, orange past it, red past 2953), Copy
        image (PNG at 10 px a module), Save as image writes PNG or SVG.
  - Ideas for the QR window (proposed 2026-12-08; owner: all OK, keep
    as notes, cut and detail when built). ★ = recommended.
    - Making, payload kinds: Wi-Fi★ (above); PromptPay★ (EMVCo, CRC16,
      the amount from a result; a code to be paid, never to pay; test
      with a real bank app); URL, tel:, SMS, e-mail; vCard/MECARD;
      event; geo:.
    - Making, window tools: editable text with a live code and a byte
      bar (300 / 2953)★; Copy image★; Save SVG★; pick level L/M/Q/H;
      full screen (F11); Print; a list of codes made / favourites.
      Colours, a logo, round dots: see Style below (owner wants them).
    - Reading (a reader library in the app): from the clipboard
      (Win+Shift+S)★; from a picture file or a drop★; a screen region;
      several codes in one picture; 1D barcodes. Not recommended: a
      webcam.
    - After reading: show the text and its kind (URL with an Open
      button, never opened by itself; Wi-Fi; PromptPay)★; To Input, a
      definition line to definitions★.
    - Proposed order: 1. editable text + byte bar, Copy image, SVG,
      Wi-Fi; 2. read from clipboard and file, kinds, To Input;
      3. PromptPay, whole sets; then the rest as used.
  - [x] (built 2026-12-08, desktop) Round 2: Read ▾ from the clipboard
        or a picture file, a drop, Ctrl+V of a picture in the text box
        (Logic/QrReader.cs: ZXing QRCodeMultiReader, TRY_HARDER, then
        inverted; several codes top to bottom, a list picks one). Kind
        by ZXing's parsers (link, Wi-Fi, e-mail, phone, SMS, contact,
        event, place) and EMVCo 000201 for payments; Open link (http/s
        only, on click), Copy password, To Input (one line). Several
        lines to definitions: with the whole-set commands.
  - [x] (built 2026-12-08, desktop) Round 3, PromptPay: PromptPay... in
        the QR window (Logic/PromptPay.cs, PromptPayDialog.cs): phone
        (0066 form), national/tax ID or e-wallet; amount from the
        result shown (blank: the payer types it; 01 11 or 12); CRC-16
        CCITT-FALSE. Read: payee, amount, a wrong checksum said. ID kept
        for the run only. Not yet tried with a real bank app.
  - [x] (built 2026-12-14, desktop, round 4; the readable column left out: every
        mask reads, ZXing tests each; a version choice later, with Print) Mask and penalty (owner 2026-12-08; with the print work). Why: the
        same text as codes that do not look the same.
        - Mask: Auto or 0-7. Audit: the 8 masks with dark %, penalty N1
          (runs of 5+), N2 (2x2 blocks), N3 (finder-like 1:1:3:1:1), N4
          (dark away from 50%), the total; mark Auto's pick and the one
          chosen, "worse than auto by N", and readable (ZXing reads it
          back). ZXing.Net: QrMaskPattern, MaskUtil.applyMaskPenaltyRule1..4.
        - The user can change the penalty weights (rule blocks), and Auto
          then picks by them.
        - Level L/M/Q/H choice in the same round.
  - [x] (built 2026-12-15, desktop, round 6) Print (owner 2026-12-08): codes printed in one go; a choice to
        make each code of the same text look different (other masks).
        Built: Print... in Output; copies, width in cm, each copy another
        mask (shown first, then by penalty), a centred grid with 5 mm
        gaps, Preview, the style used (Logic/QrPrint.cs, QrPrintDialog.cs).
        Owner 2026-12-15: the size is the code's own square (a ruler read
        3 cm for "4 cm", the frame counted), the whole picture in a note;
        margins, gap, portrait/landscape, centred or top left; cut
        guides: dashed lines through the gaps or crop marks.
  - [x] (built 2026-12-16, desktop) Full screen and Screen region
        (owner 2026-12-16; F11 is not free on his keyboard, so
        Ctrl+F / Ctrl+Shift+F and Ctrl+R / Ctrl+Shift+R; Ctrl+F goes
        back to a search if one is built): the code as large as the
        screen; a drag over a still picture of the screens reads that
        part, a click reads every screen; a two-line banner names SoftCalc,
        what it does, how, with Read every screen and Cancel buttons
        (UI/QrWindow.Tools.cs). Owner: two lines in a wide strip, no
        border, not large.
  - [x] (built 2026-12-16, desktop) Barcodes round A, reading (owner
        2026-12-16): every kind ZXing.Net reads but MSI and Plessey
        (false finds); the info line names the kind; EAN/UPC say the GS1
        office from the prefix (Logic/Gs1Prefix.cs; owner: yes). Window
        renamed QR & Barcode (the menu item's Tag keeps the ribbon id
        "QR Code"); `:barcode` and `:bc` = `:qr`. Test pictures were made
        with ZXing's writers (no GS1 DataBar or MaxiCode writer). A
        barcode shrunk on screen (the owner's sample page at 420 of 900
        pixels, about 1.4 px a bar) is too thin to read; pictures up to
        a million pixels are read again at twice the size, which helps a
        shrunk Data Matrix, not thin bars.
  - [x] (built 2026-12-16, desktop) Barcodes round B, making (owner
        2026-12-16): Type a radio, QR / 1D barcode / 2D; for 1D and 2D
        Level becomes Kind (EAN-13, EAN-8, UPC-A, UPC-E, Code 128,
        Code 39, Code 93, ITF, Codabar; Data Matrix, PDF417, Aztec, the
        owner kept the 2D ones), version, mask and penalties hidden. The
        text checked with the reason (check digit added or checked, Code
        39/93 letters, ITF even, Codabar letters, Thai 2D only). Height:
        1D bars % of the width, PDF417 row modules, Data Matrix square or
        rectangle. Style: square bars, no corners or logo; Turn 90° (the
        bars, not the texts). Read codes drawn again as their kind.
        Logic/Barcode.cs; QrCode a rectangle with its own quiet zone.
  - [x] (built 2026-12-15, desktop, round 5) Style, for print (owner 2026-12-08; was "not recommended", the
        owner wants it): rounded blocks (corners cut), circle dots, a
        logo on top (level H), a text and a decorated frame around the
        code. Each styled code read back by ZXing before it is used,
        with a warning when it does not read. Built: a Code/Style tab
        pair; colour sets and six colours (dots, corners, background,
        frame, outside, text), click to pick or drag onto the code;
        square/rounded/circle dots and corners; logo (file or drop,
        Auto level H); frame none/line/rounded/thick; caption typed or
        from the code; screen, Copy, PNG and SVG (Logic/QrArt.cs).
  - [x] (built 2026-12-15, desktop, round 8) Saved codes: a Saved tab;
        qr-codes.json and qr-images\ (pictures copied in by content hash,
        pruned); Save as new, Update, Open, Rename, Duplicate, Delete
        (asked; permanent); search; a Wi-Fi password or PromptPay ID
        kept as typed after asking (Persistence/QrStore.cs).
  - [x] (built 2026-12-15, desktop, round 8) Frame decorations and texts:
        text above and below (two lines), font, bold, italic, size (Auto
        or %), Space round the frame, the kind's icon by the text below;
        an Icons tab with 100 Phosphor icons (MIT, fill and regular, the
        owner picked them from a side-by-side of Tabler, Lucide and
        Phosphor), or a picture file; drag, wheel, right-click; never on
        the code (2 quiet-zone modules kept clear).
  - Not doing: a PNG/GIF picture in a QR code (no standard way a
    scanner shows one; a data: URI fits only a tiny picture). Reading a
    QR code (picture, camera, clipboard) is a later step, maybe.

## Tests
- [x] (fixed 2026-12-22: test classes now run one after another,
      ui/SoftCalc.Tests/TestOrder.cs; the app's statics such as WindowMemory's
      places and SvgIcon's cached bitmaps belong to its one UI thread, and
      parallel classes swapped them: WindowMemoryTests and a Ribbon test
      failed so in 2026-12-22's runs. 9 serial runs passed, 48-59 s; the
      engine timeout did not come back in 22 runs)
      Find why engine session tests fail now and then (owner 2026-12-15):
      CardsTests.SeedGivesTheSameCardsAgain, RandomSeedTests
      (SeedFollowsThePrecision, SeededTabsRepeatTheirDraws),
      EngineSessionTests.ImportReportsSkippedLinesAndRaisesChanged; four
      times by 2026-12-15, each in the first full run right after the dev
      build was closed (20-42 s, a timeout), passed alone and in the next
      run. 2026-12-15 evening: two full runs in a row failed (other
      tests: EvalReturnsDisplayAndResult, DeleteResultRenumbers...,
      SeedGivesWhatTypingInInputGives) with "Engine did not answer
      'settings' within 10 s"; the third passed but took 1 m 40 s (about
      20 s is usual); no stray engine left, CPU 4% after. So the dev
      engine (engine/.venv python) sometimes starts slower than 10 s.
      Suspects: Python start under an antivirus scan, many engines
      started at once by parallel test classes, the engine's own imports
      (mpmath) on a cold cache.

## Chrome extension (owner 2026-11-26, no hurry)
- [ ] SoftCalc's engine in a simple Chrome extension: Input and a short
      History (2-3 lines, or as the user sizes it), like Cloudy Calculator
      (the owner used it: a box under the toolbar icon). Offline works:
      the web build already bundles Pyodide 314.0.7 from npm (~20 MB,
      216 files, engine in a Worker); only ECB rates and CoinGecko prices
      need the net (cache otherwise). Shape to choose: the toolbar popup
      (that box; closes when focus leaves, at most 800 x 600, not sized by
      the user; keep the engine warm in an offscreen document or Pyodide
      reloads at every open), a pop-out window (floating, resizable), or
      the side panel (stays open, width only). Needs: MV3 manifest, CSP
      'wasm-unsafe-eval', host permissions for ECB/CoinGecko, no remote
      code (Pyodide must not loadPackage from a CDN), storage in the
      extension (chrome.storage or its IndexedDB), no sw.js, a compact
      layout, `npm run extension`. Maybe a context menu "calculate the
      selected text". Check Chrome's current docs before building.
      Owner 2026-11-26: the toolbar popup with the engine kept warm in an
      offscreen document, plus a Pop out button (a small resizable
      window). Input-box only: keep what typing does (arithmetic, every
      function, variables and f(x) =, ans and $n, units, currency and
      coins, dates, finance functions, bases, rand/randm/shapes, matrices
      as one line, hints under Input); leave out what needs its own UI
      (Graph, Compound window, Random window and Cards tab, deck editor
      and pictures, Names sheet, the matrix table, file import/export).
      A small settings menu (precision, angle, number format; owner OK).
      Numpad (owner 2026-11-26): hidden at first, a button shows it and
      the choice is kept; digits, . ( ) + - * / = ⌫ C only, no scientific
      keys (Keypad.svelte with a "numpad" layout). card() stays, with the
      ready-made decks as text only (no pictures, no own decks).
      Chrome Web Store (checked 2026-11-26, not Play's account: its own
      registration, $5 once, Thailand is on its country list,
      checked 2026-11-26): Manifest V3, no remote code (Pyodide and the engine in
      the package, no loadPackage from a CDN; ECB and CoinGecko are data,
      allowed), a single-purpose description, a privacy policy (the same
      page as Play's), the least permissions each with its reason, a
      review on every update; no 12-tester closed test as on Play.
      Size (owner 2026-11-26: 20 MB is too big, maybe a build of its own):
      the web build is 21 MB: Pyodide 14.7 MB (asm.wasm 9.2, stdlib pyc
      zip 4.3, asm.mjs 1.2), card pictures 3.8 MB, engine.zip 0.9 MB.
      Ways down: no pictures (text decks only) -3.8 MB; a stdlib zip with
      only the modules the engine imports; measure the zipped package
      (wasm packs well); a lighter engine (not Python) is a rewrite.

## Settings typed in Input (owner 2026-11-26)
- [x] (built 2026-11-26, engine commands.py; help 05, 02, 03, 10) Commands typed in Input that change settings (precision, angle,
      base, number format, ...), desktop, web and the extension. The form
      (a keyword or a symbol) is chosen when the work starts; check it
      cannot clash with names, functions, tags or `?keyword` (Help).
      Owner 2026-11-26: `:`, short and full names, the engine's 7 first:
      :deg :rad :grad, :dec :hex :bin :oct, :prec, :digits (all), :pad,
      :rpn (:infix), :word; several on a line, all or none; a bare `:`
      gives the line that sets them all again. UI-only ones (theme,
      hints, view, keypad) maybe later.

## Enter on the sci pad (owner 2026-11-27, web and APK)
- [x] (built 2026-11-28: App.svelte .sci-enter, as wide as the log column; help web 01) When the sci pad shows alone (the narrow layout, swiped to sci), a
      small `=` spot in the top right corner, above the `log` key and
      across from the `< Num` side, runs the line (Enter), so a line
      ends without swiping back to the num pad. Not a full key: a tap
      target only, kept light so it does not crowd the pad. Not shown
      when sci and num pads stand side by side (that one has `=`).

## Brackets around a selection (owner 2026-11-27, sci pad / num pad)
- [x] (built 2026-11-28: WrapRules.cs / wrap.ts; owner 2026-11-28: function keys,
      func menu, powers, 10^x and (-) too; no second pair on a lone number,
      name or bracketed part; caret after; help 13, web 01) On the sci pad and num pad, `(` `)` `[` `]` with a selection in
      Input put the pair around it: select `2+3`, tap `(` (or `)`):
      `(2+3)`; `[` or `]`: `[2+3]`. The caret goes after the closing
      bracket. With no selection the key types its one character as
      today. Web and APK; desktop too (owner 2026-11-27), only when the
      bracket button on the keypad is clicked: the typed keyboard keys
      stay as they are. (Desktop: a click moves focus to the button;
      the TextBox keeps SelectionStart/Length, check it still does.)

## Themed launcher icon (owner 2026-11-27, APK)
- [-] (dropped 2026-11-28: built on branch themed-icon, not merged; the
      owner's iQOO and Lenovo launchers showed no change, owner: not
      needed) Android 13+ themed icon: add a `<monochrome>` layer to
      `web/android/app/src/main/res/mipmap-anydpi-v26/ic_launcher.xml`
      (and `ic_launcher_round.xml` if added), a one-colour silhouette of
      the icon, so a launcher with "Themed icons" on tints it with the
      wallpaper and dark mode. Older Android and launchers without it
      keep today's icon. Draw the silhouette first (from the SVG
      `tools/IconMaker` uses, as a vector drawable) and test it on the
      phone; the owner decides after seeing it. Not pursued: a
      `mipmap-night` set (launchers cache icons) and switching icons by
      the app's own Theme setting (`activity-alias`: kills the app,
      shortcuts may go).

## Stopwatch, timer and alarm (owner 2026-11-27, plan 2026-11-28; built 2026-11-28)
- [x] Built on branch timers: engine timers.py and `record`; desktop
      TimerState, MainForm.Timers, TimersWindow, CountdownPage; web
      timers.ts, TimersView; help 08 (Stopwatch, timer and alarm), 15,
      web 01. Owner's changes while testing: a name in use sets its time
      again, `"` shows the names, `*` lists what is going, `:sw last`,
      no lap while paused, a countdown page per timer or alarm (mock
      OK'd) whose three numbers can show the start, the end or the clock.
- [x] Later (owner 2026-11-28): let the owner choose the stopwatch key
      instead of F8 (one base key; Shift/Ctrl as now); a desktop global
      hotkey (off by default); APK notifications in the background.
      Owner 2026-11-29: F8 stays the only key; no global hotkey. APK
      notifications built (alerts.ts, @capacitor/local-notifications
      8.3.1): countdowns go to Android when the app goes away, back on
      return; Alarms & reminders offered, Cancel kept until restart.
- [x] Built 2026-11-30 (branch exact-alarms; owner's phone and tablet 2026-12-01: app away + screen off, exact and plain 1-3 s late; app closed + screen off, exact 1-3 s, plain 5-10 s): APK alarms exact with the screen
      off. Now Android's notification can come ~10 s late on the owner's
      iQOO with the screen off (on time with it on; the Lenovo tablet on
      time). Native code with AlarmManager.setAlarmClock (as alarm clock
      apps) would ring on the second but shows the alarm icon in the
      status bar while one is set; a small Capacitor plugin of our own.
      Decided (owner 2026-11-30): optional, per timer or alarm. Default
      as now; the word `exact` after the line turns it on (`:timer 5m
      exact`, `:timer 5m "tea" exact`), and a check box beside Start on
      the Timer and Alarm tabs that keeps its last choice (per tab). An
      exact one shows ⏰ in the lists and on its countdown page. Asking
      for exact while Alarms & reminders is off always offers the
      setting, even after a Cancel this run. Work: a small Capacitor plugin in the app module
      (AlarmManager.setAlarmClock, a receiver that posts on the Timers
      and alarms channel, rescheduling after a reboot from a saved
      list), alerts.ts sends exact ones there; the engine's action
      carries `exact`; desktop and browser take the word and ignore it.
      Also noted: the iQOO held notifications until the app was opened
      until the owner allowed the app's notification categories (also
      during Do not disturb), though DND was not on.
- [x] Fixed 2026-11-30 (6497f22): Bug (owner 2026-11-29): countdown page, after Change time... with a
      new value, the info lines **Set** and **Ends** keep the old values;
      a big number showing Ends follows correctly. Web/APK only (owner:
      the desktop is right); closing the page and opening it again draws
      them right. Those lines read the countdown, which is changed in
      place, and unlike the big numbers they do not read the ticking
      clock, so they do not redraw (as the captions before b020e1f):
      read `version` there too, and bump it after Change time.
- [x] Built 2026-11-30 (branch input-number-formats; help written 2026-12-01 in help 05, Number formats; thai/lakh/pct later): **number formats typed
      in Input** (`:fmt`), so `20k`, `4.7u`, `2.5 billion`, `3 GiB`-style
      numbers read as numbers only while a format is on (`2k` is 2*k
      otherwise). One pack, on together: **words** (thousand, million,
      billion, trillion), **si** (k M G T P, m u n p f), **bin** (Ki Mi
      Gi Ti); extras later (thai, lakh, pct) always bring the pack.
      Off after a time without use (from the last line that used one),
      said in History; the hint line shows it is on (click: off). A
      one-line form before the line: `[fmt] 20k/2500` (owner: in front,
      not behind like the unit tags). History shows the line as typed
      with a faint mark, and keeps the expanded line to work out again.
      A suffix only right after a number (no space; words may take one);
      `1E3` stays an exponent (no exa), `101b` stays binary.
      Decided (owner 2026-11-30): `m` milli, `M` or `meg` mega (as SPICE);
      `:fmt` turns the pack on (on already: says so and the time left),
      `:fmt off`, `:fmt 30m` the time, `:fmt thai` adds one; off after 10
      minutes without use by default; words with or without a space
      (`2.5 billion`, `2.5billion`), full words only (no bn/mn/tn, which
      stay free for names).
- [-] History not scrolled to its last line after Android's "Allow
      notifications" prompt (seen only on the emulator): dropped (owner
      2026-12-22).
- [x] Done 2026-12-29: a handwritten QR code (lyra.horse) that LINE's
      camera reads and the APK's did not. zxing-cpp took loops of the
      writing for finder patterns; QrGrid.java looks for the finders and
      places the grid itself (version 1 only) when zxing reads nothing:
      39 of 41 frames kept from the iQOO, then 6 of 6 tries on it, about
      24 ms more on a frame without a code. The web
      (grid.ts: camera, Picture, Clipboard) and the desktop (QrGrid.cs:
      whatever QrReader reads) have twins: change all three. The check that
      a styled code scans does not use it. Also: Picture or Clipboard while the camera
      runs now stops it.
- [ ] QR camera on the web and in the APK (owner 2026-12-29, branch
      qr-switch-camera): a button to change the camera (two: the other
      one; more: a list), the one used last opens next time, a mirror
      button remembered for each camera (owner 2026-12-30). The front
      cameras of the owner's iQOO and tablet have a fixed focus (AF modes
      0, no AF regions), so the page no longer says "tap to focus" there.
      Not on the desktop: SoftCalc.exe has no camera (to be decided).
- [x] Done 2026-12-22: tests T1-T5 showed plain ones held back on the iQOO's
      default background setting, exact ones on time; every APK countdown
      is exact now, with a Live Update countdown (apk-exact-always,
      apk-live-updates). Was: to test again (owner 2026-12-14; not from the Capacitor 9 move, he
      thinks): on his iQOO phone the first timer after a restart, plain and
      exact alike, set and then the app swiped away and the screen off, did
      not ring or notify until the app was opened; later ones rang. Both
      paths fail together (local-notifications and ExactAlarmsPlugin), so
      likely the system (OriginOS counting a swipe as a force stop). Tests,
      each after a restart: (a) the same on the Lenovo tablet (also shows
      whether 1.15.1 does it; if so, logcat from the tablet, read-only, with
      his OK); (b) on the iQOO, Home and screen off without the swipe;
      (c) on the iQOO with background power "allowed" and auto-start on.
- [x] Built 2026-12-01 (with ✎ and ✕ on each list row, ✎ editing in the Start fields): Timers window opens on the tab that matters (owner 2026-12-01):
      from the menu or the readout at the right of Input, the tab of the
      timer or alarm running (only timers: Timer tab); timers and alarms
      both running: the tab of the one nearest to done; nothing running,
      or only the stopwatch: Stopwatch.
- [x] Fixed 2026-12-01 (the test assumed no millisecond passed between pause and the lap after go: then both totals were 0 and the tie put the lap first; a millisecond later the pause came first, as it should; the test now drives the clock by hand): Flaky web test (noticed 2026-11-30): calc.test.ts "keys > :sw last,
      no lap while paused, and Change time" failed once in four runs
      (got `Paused at 0:00:00.0` before `Lap 1`); a timing race, not
      seen again.
- [x] Built 2026-11-30 (branch exit-restart-commands; the desktop's hint line also says Engine x ready / restarted in n s): Commands typed in Input (owner 2026-11-30): one that **closes the
      program** (exit) and one that **restarts the engine**. Decided
      (owner 2026-11-30): `:exit` and `:quit` both, `:restart`; exit asks
      nothing and closes as the close button does (saves as usual);
      Android: exit closes the app, a browser: nothing or a reload;
      restart on the web/APK: a new Pyodide worker. Restart brings back
      the settings and definitions, and `answer` and `$n` from History
      (restore_results, as at a start); `:fmt` ends. Also: the restart
      after a crash does not rebuild `$n` from History now
      (EngineSession.RestartAsync): do the same there.
- [x] The web/APK build has no third-party notices list (Pyodide,
      mpmath, Svelte, Capacitor and its plugins); the desktop has
      THIRD-PARTY-NOTICES.txt (noticed 2026-11-29).
- [x] Countdown page, the main number (owner 2026-11-28; built 2026-11-29 on branch countdown-decimals, default Small): the decimals
      after the seconds (`.4` of `0:04:12.4`) in a smaller font, and a
      choice per page kind (timer / alarm, kept like the slots): decimals
      **show** (same size), **small**, or **hide**. Desktop CountdownPage
      (FitText draws two runs), web TimersView. Owner 2026-11-28: all
      three numbers, not only the main one; hide cuts, not rounds
      (`4:12.9` shows `4:12` while counting down, so T+0 lands on the
      second).
The plan as written before building:
Three kinds: a stopwatch, a countdown timer, an alarm at a clock time.
Everything works typed in Input in every view (History mode included);
a separate window shows the running numbers, the laps and buttons.
- Split: the engine reads the commands (`commands.py`, beside the `:`
  settings) and answers with an action for the UI (as it answers
  `settings`); the UI keeps the clock (monotonic: `Stopwatch` /
  `performance.now`) and the start times (wall clock, in the settings,
  to survive a restart). Why not the engine's clock: the protocol only
  answers, a long calculation would freeze it, a restart would lose it.
- A protocol op `record` {label, value, note}: the engine evaluates the
  value, keeps it as `answer` and `$n`, History shows the label
  (`Lap 2` = `0:00:41.20`, faint `total 0:01:23.45`).
- Commands (owner 2026-11-28: stopwatch/sw, timer, alarm):
  - `:sw` / `:stopwatch`: start; again: stop, History `Stopwatch` =
    `0:01:23.45` (becomes `answer`). `:sw pause`, `:sw go` (owner:
    pause as a command too), `:sw reset` (no record), `:lap` (`:sw lap`).
  - `:timer 5m` / `90s` / `1h30m` / `0:05:00` (units spelled out: `5:00`
    is five hours as a duration), an optional name (`:timer 5m tea`);
    `:timer`: what is left; `:timer off [name]`. Start: a message line
    in History (owner); done: `Timer 5m tea done`.
  - `:alarm 14:30` (the next 14:30), `:alarm 2026-11-29 7:00`, optional
    name; `:alarm`: the list; `:alarm off [name]`. Done: `Alarm 14:30
    done`.
- Several timers and alarms at once (a list); one stopwatch.
- Readout: faint at the right of the hint line (`⏱ 0:01:23.4`, `⌛ 4:12`,
  the nearest one and `+2` for more); click or tap it: open the window.
- Window (desktop: an owned window like Graph; web: a full sheet like
  Random), tabs Stopwatch / Timer / Alarm: big numbers, Start, Pause,
  Lap, Stop, Reset; the laps; the timers and alarms with their time
  left, Cancel each; a field to add one. Opened from Tools, the
  Ribbon, the readout.
- Keys (owner: F9-F12 are taken by his macros): F8 start / stop,
  Shift+F8 lap, Ctrl+F8 reset (or pause). F6 moves between panes in
  many programs and focuses the address bar in a browser, F7 turns on
  caret browsing in Chrome/Edge; F8 has no common meaning.
- Done: History line; sound an option (once / repeat until dismissed,
  owner 2026-11-28), desktop also flashes the taskbar button, web
  vibrates. Missed while closed: shown on the next start, late.
- Later (owner 2026-11-28): APK notifications in the background
  (`@capacitor/local-notifications`, notification permission).
- Help: a new section in help 08 (or its own topic), keys in help 15,
  hints for the commands.

## Compound interest: rate and length units (owner 2026-11-28; built 2026-11-28 on branch compound-units)
- Built: engine `schedule` takes `rate_unit` / `length_unit`, answers
  `periods_per_unit` / `length_unit`; desktop and web fields with a unit
  choice, the chart's x in the length's unit, the splitter redraws live;
  help 09, protocol.md. The table keeps its Period column. Picture
  `help/img/compound.*.png` still shows the old labels (redo when the
  owner is done with the topic).
- [x] The rate field takes a unit: interest rate % **daily / weekly /
      monthly / yearly** (now `Annual rate %` only).
- [x] The length field (now `Years`) takes a unit: **days / weeks /
      months / years**.
- Compounding and contribution stay as they are (owner: already OK).
- [x] The chart follows the choice: the X axis in the length's unit
      (`days`, `weeks`, `months`, `years`, now always `years`), ticks
      that fit it; the table and CSV the same.
- Where: desktop CompoundWindow + CompoundChart, web CompoundView, the
  engine's compound op (or the UI converts before it), help, prefs.
- Decided (owner 2026-11-28): a daily / weekly / monthly rate turns
  into a yearly one compounded, `(1 + r)^n - 1`, not `r × n`; a year is
  365 days (a month is year / 12, a week 7 days); a length that is not
  a whole number of compounding periods is cut to the whole periods
  (10 days with monthly compounding: 0 periods); the chart's X axis
  takes the length's unit.
- Then (owner 2026-11-28, built on the same branch): weekly for
  Compounding and Contribution every (quarterly kept); the table's own
  decimal places (Fewer / More / All, default 2; the totals keep the
  View's); a **Goal** mode beside Normal: Target, Principal, Interest
  rate, Length, Contribution, four give the fifth, the one set longest
  ago (typing in a field or changing its unit sets it; the order is kept
  in the settings); the rate's unit is the compounding there; a worked-out
  length may end in a part period (`7.27` years, `7 y 3 m 8 d`, the last
  row `8 (0.2725)`), a given one too. Help 09 written 2026-11-29, after the
  owner's testing.
- [x] Built 2026-11-29 (owner checked 18k rows in OnlyOffice): **Copy for Excel**: tab text
      pasted at A1 gives the inputs (in the Result box's order), helper
      cells and the whole table as formulas, so Excel recalculates when
      an input changes. A worked-out field other than Target goes in as
      SoftCalc's number with a check cell (end balance - target). Rows
      fixed; no number formats (General); LibreOffice needs "Evaluate
      formulas"; a locale with a decimal comma breaks it. Engine op
      `schedule_sheet` from the last schedule; a button on both apps.
- [x] Built 2026-11-29: load the rest of the table in
      the background, 200 rows at a time, after the first answer.
- [x] Desktop: dragging the splitter between the chart and the table
      redraws the chart as it moves (owner 2026-11-28), not only on
      release (SplitContainer shows a ghost line; set SplitterDistance in
      SplitterMoving). Resizing the window already redraws live.

## Widgets (owner 2026-11-27; dropped by the owner 2026-11-30)
A widget cannot run the engine (Pyodide in a WebView; desktop engine in
its own process), so it can show a value or open the app, not calculate.
- Android, ways found:
  - A. App shortcuts (long press on the icon: Input, Graph, Random,
    Convert): one XML file and routes in the app. Cheap. Proposed first.
  - B. Widget showing the last `answer` or a pinned value (variable,
    rate); a tap opens Input. The app writes it to SharedPreferences
    (`@capacitor/preferences`), a Kotlin widget reads it. Medium.
  - C. A keypad widget that calculates: a Kotlin parser in doubles
    (~16 digits, answers unlike the engine), each key a PendingIntent.
    Expensive; not proposed.
- Windows, ways found:
  - Windows 11 Widgets board: needs a signed MSIX, a COM widget
    provider and Adaptive Cards; none on Windows 10. Expensive; not
    proposed.
  - Mini mode (a small always-on-top window, Input and answer only) and
    a global hotkey that brings SoftCalc up at Input: cheap, proposed.
  - Jump List (taskbar right click: Graph, Random, Convert): cheap.
  - PowerToys Command Palette extension (type a sum, the engine
    answers): medium, needs PowerToys installed.

## Before the APK goes on Google Play (owner 2026-11-22)
- [ ] Foldables: Play blocks new apps and updates that miss its baseline
      large-screen / foldable quality from April 2027 and wants foldable
      screenshots; target API 37 from August 2027 (no opt-out of the
      orientation and resizability changes). SoftCalc targets 37 since Capacitor 9 (2026-12-12),
      locks no orientation or aspect ratio, and handles screen changes
      without a restart. To check on an emulator (Pixel Fold and the
      resizable device) and a real foldable if there is one: the near-square
      inner screen (the side-by-side layouts go by landscape, maybe by width
      instead), a flip phone's small outer screen (keypad and page heads),
      folding while dragging the Graph or with an editor open; then the
      foldable screenshots.

## Lap notes (owner 2026-12-02; built 2026-12-02 on branch stopwatch-start-end)
- [x] Built as proposed (owner 2026-12-02: all as proposed): `:lap water`
      or `:lap "water"`, `"note"` after `:sw`, `:sw start`, `stop`,
      `pause` (not after go, reset, last; going on after a pause keeps
      none); 100 characters, the hint says when the rest is cut; a note
      field beside the buttons (Enter takes a lap); ✎ on every row (the
      note in the field, selected, Lap reads Set, Cancel / Esc); History
      `total 0:00:41.20 · water`, earlier lines stay as they were; Copy
      all with tabs (desktop right-click, web a button).
- [x] Also (owner 2026-12-02): the start and end times (`Stopwatch, 3
      laps, 14:02:10 – 14:03:33`, `Started 14:02:10` under the clock,
      `:sw last`), an At column (each row's clock time, dates when the
      run crosses midnight), and a Stop row after the last lap (the time
      since it and the total; not counted as a lap).
- Proposal as first written:
      `:lap "note"` as `:timer 5m "name"` does (now `:lap` takes nothing
      after it), and a note box beside Lap in the Timers window / countdown
      page; ✎ on a lap row to add or change its note afterwards. The note
      shows in the lap list and in the History line (`Lap 2 = 0:00:41.20`
      plus the note), is kept with the laps (and in `:sw last`), and goes
      with Copy. Open: notes also on Pause / Stop lines; a length limit.
