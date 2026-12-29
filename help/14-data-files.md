# Data and files

## Where SoftCalc keeps its data

- Next to the exe (`SoftCalc.exe` or `SoftCalc-standalone.exe`), in a
  folder `SoftCalc-data`, when that folder can be written. Copy the exe
  and this folder together to take everything to another computer.
- Otherwise (for example under Program Files) in
  `%APPDATA%\SoftCalc`.

File > About SoftCalc... shows the folder in use, with **Open Folder**.

| file | holds |
|---|---|
| `settings.json` | window, view, ribbon, graph and calculation settings |
| `history.jsonl` | History, the newest 1000 entries |
| `definitions.pcf` | your variables and functions |
| `rates.xml` | the last currency rates |
| `prices.json` | the last coin prices |
| `crypto.json` | addresses watched in the Cryptocurrency window, and what happened |
| `cards.json`, `cards\` | card decks and draw tabs, and the cards' pictures |
| `engine\` | the calculation engine, unpacked on first start |

## What is kept

- History, `answer` and `$n` come back when SoftCalc starts again.
- Definitions are saved after each change.
- Two SoftCalc windows can run at once; when they close, their History
  is merged. Settings and definitions: the last window to close wins.

## Files you write

- **File > Save History...** writes History as text, to read.
- **File > Export History...** writes History as a `.jsonl` file, the
  form SoftCalc keeps it in; **Import History...** reads one or more
  back.
- **File > Save Functions & Variables...** writes a `.pcf` file;
  **Load Functions & Variables...** reads one.
- **File > Export Decks...** writes all your card decks, with their
  pictures, as one `.zip` file; **Import Decks...** reads one or more.
- Graph window: **File > Save as bitmap...** writes a PNG.
- Compound Interest window: **Export CSV...**.

Export and Save suggest a name with the date and time, such as
`SoftCalc-history-2026-11-19-1530.jsonl` or
`SoftCalc-definitions-2026-11-19-1530.pcf`, so files from different
days stay apart.

### Import History

- Lines merge with the History you have: a line already there is not
  added twice, and all lines go in time order (the newest 1000 stay).
- `$n` then counts the merged results, as after a restart.
- History before your last Clear History comes back too if the file
  holds it.
- A notice line says how many lines were new.

### Load Functions & Variables

- Your current variables and functions are replaced by the file's.
- Lines it cannot read are skipped, and listed afterwards with their
  line numbers.
- Below a line `[Graph]` a `.pcf` holds Graph equations, one a line.
  Save writes all of yours there; Load adds the ones you do not have
  yet and draws them. The definitions load first, so an equation may
  use a variable from the same file.

### Import Decks

- The decks are added to yours; none are replaced.
- A deck with the same name and the same cards is skipped, so a file
  imported twice adds nothing. A deck with the same name and other cards
  comes in as `name (2)`.
- Past 500 decks the rest are left out. A message says how many decks
  were added, renamed and skipped.
- The zip holds `decks.json` and a `pictures` folder, each picture once,
  the decks' own covers too. Ready-made decks and draw tabs are not in it.

### Between computers and phones

The web app and the Android app write and read the same files
(⋮ > Export and ⋮ > Import), so History, definitions, Graph equations
and card decks move between SoftCalc on a computer, a phone and a
tablet. A phone shows the cards' pictures and keeps them, so they come
back with the decks.
On the phone, Import adds definitions to the ones there instead of
replacing them.

<!-- desktop -->
## QR codes

A QR code carries a text to a phone: its camera reads it.

```
:qr 2.5 kg rice, 180 baht
:qr #3 = $3
:qr
```

- `:qr text` shows the text as a QR code. `$n` in it is result `n` as
  History shows it, `#n` the line that gave it, as typed: after
  `2*(5+1)` gives 12, `:qr #1 = $1` sends `2*(5+1) = 12`. Quotes around
  the whole text keep spaces at its ends.
- `:qr` alone takes the clipboard: a text is sent as a code; a picture
  is read as a QR code (the window says when none is found in it);
  with neither, the window just opens. Tools > **QR & Barcode...**, or
  that button on the ribbon (Customize Ribbon), opens the window too.
  `:barcode` and `:bc` do what `:qr` does.
- Whole sets, to give another SoftCalc your definitions: `:qr vars`
  (your variables), `:qr fns` (your functions), `:qr defs` (both),
  `:qr graph` (the Graph's equations) and `:qr all` (all of them). The
  text is as in a `.pcf` file: a line a definition, the equations below
  a `[Graph]` line. `:qr "vars"` sends the word itself.
- `:qr wifi` alone opens the window's Wi-Fi form (below).
  `:qr wifi name password` makes the code straight away (WPA); add
  `wep` or `hidden` after the password for those, and leave the
  password out (or type `""`) for an open network:
  `:qr wifi "My Home" "pass word" hidden`. Put a word with spaces in
  quotes. History keeps the line as typed, password and all; use
  `:qr wifi` alone to keep the password out of it.
- Other programs: `:qr wolfram f`, `:qr wa f`, `:qr matlab f`,
  `:qr python f` and `:qr latex f` send function `f` (or a variable, an
  expression, or an equation in x and y) written for Wolfram Language
  (Mathematica), a Wolfram|Alpha link that works it out or draws it,
  MATLAB or Octave, Python with NumPy, or LaTeX. The variables and
  functions it uses come first, as their own lines; the link puts their
  values in and is written in plain maths, `sin(x)`. In degrees,
  `sin(x)` is written as `Sin[x*Degree]`, `sind(x)`, `sin(x*pi/180)` in
  the link, and so on. A function another program does not have, such
  as `fv`, is refused: `Can't write fv() in MATLAB`. Wolfram and NumPy
  round a half to even, SoftCalc away from zero.
  Lists and matrices go too, with `inv`, `det`, `transpose`, `trace`,
  `rank` and `eig`: `inv([[1,2],[3,4]])` is
  `Inverse[{{1, 2}, {3, 4}}]`, `inv([1, 2; 3, 4])` and so on, and a
  matrix times a matrix is `m.m`, `m * m` or `m @ m`. Inside a
  function of yours a matrix passed in is not known as one, so there
  `*` is written cell by cell.

  | form | `f(x)=x^2+sin(x)` |
  |---|---|
  | Wolfram Language | `f[x_] := x^2 + Sin[x]` |
  | MATLAB | `f = @(x) x.^2 + sin(x);` |
  | Python | `def f(x): return x**2 + np.sin(x)` |
  | LaTeX | `f\left(x\right) = x^{2} + \sin\left(x\right)` |

  An equation is drawn: `y = 2^-x` as `Plot[2^(-x), {x, -10, 10}]` or
  `fplot(@(x) 2.^(-x))`, `x^2+y^2=4` with `ContourPlot` or `fimplicit`.
- More forms: `:qr excel f`, `:qr lambda f`, `:qr geogebra f`,
  `:qr desmos f`, `:qr google f`, `:qr unicode f`, `:qr word f` and
  `:qr js f`.

  | form | `f(x)=x^2+sin(x)` |
  |---|---|
  | Excel / Sheets, cells | `=A1^2 + SIN(A1)` (x in A1, y or a second parameter in B1, ...) |
  | Excel / Sheets, LAMBDA | `=LAMBDA(x, x^2 + SIN(x))(A1)`: works in a cell; drop `(A1)` to name it (Name Manager, Sheets' Named functions) |
  | GeoGebra | `f(x) = x^2 + sin(x)`, pasted in the Input bar (several lines go in one `Execute({...})`) |
  | Desmos | `f\left(x\right) = x^{2} + \sin\left(x\right)`, pasted in an expression |
  | Google link | `google.com/search?q=f(x)=x^2+sin(x rad)`: Google answers about it |
  | Unicode text | `f(x) = x² + sin(x)`, for a chat or a note |
  | Word | `f(x) = x^2 + sin(x)` typed or pasted in an equation (Alt+=): Word builds it |
  | JavaScript | `const f = (x) => x ** 2 + Math.sin(x);` |

  Excel keeps no names, so both Excel forms put the values and bodies
  in; `-x^2` is written `-(x^2)` (Excel reads `-2^2` as 4); `{...}`
  takes numbers only; no complex numbers, and an equation must be
  `y = ...`. A decimal comma in Windows' settings breaks the pasted
  formula. Desmos takes one-letter names (`rate` is `r_{ate}`), no
  matrices, and no gamma (`(x-1)!` instead). GeoGebra writes degrees
  as `sin(x°)`. GeoGebra and Desmos take no formula in a link: copy and
  paste the text. JavaScript has no lists, matrices, gamma (`!`) or
  complex numbers; its `%` is made a mod as SoftCalc's. LaTeX of
  several lines (the definitions it uses first) is an `aligned` block.
  Desmos shows a complex number once Complex mode is on (the wrench,
  Complex). Google's calculator keeps its own Rad/Deg button, so the
  link writes the unit in each sin, cos and tan (`sin(2 rad)`,
  `sin(30 degrees)`) and refuses arcsin and the like (use the
  Wolfram|Alpha link); `gamma(x)` goes as `(x - 1)!`. Octave's `round`
  takes one value, so `round(x, 2)` is written `round(x.*10.^2)./10.^2`
  (JavaScript the same way), and an equation is drawn with `ezplot`.
- Right-click **Copy as** and **QR code as** in Input, Variables and
  the Graph window's list write the same forms, to paste or as a code;
  **Convert to ▾** in the QR Code window rewrites its text.
- A code holding definitions shows **Add to definitions** when read:
  they are added to yours (a name in both takes the code's, the others
  stay), and its Graph equations are added and drawn. A notice line in
  History says how many there are now.
- Right-click **Send via QR code...** in History (the line's result),
  Input (the selection, or the whole line), Variables (`name=value`)
  and the Graph window's list (the function or equation as typed).
- The **QR Code** window has an **Input** group and an **Output**
  group at the top, the code below them, and the text box at the
  bottom; the **Code** column beside the code sets how it is made (below). Esc
  closes it. **History** in Input lists the History lines, newest first:
  pick one, and the list beside it sends the line only (the expression
  as typed), `expression = result` or the result only. **Clear** beside
  the text box empties it. Type in the text box below the code to change it: the
  code follows. The thin bar under it shows the text's
  bytes, with a mark at 300 (see below); it turns orange past the mark
  and red past 2953. **Copy image** puts the code on the clipboard, to
  paste in a chat or a document. **Save as image...** writes a PNG, or
  an SVG that prints sharp at any size.
- **Link...** makes a code that opens a web page; `https://` is put
  before an address without it.
- **Wi-Fi...** makes a code a phone joins a network from: type the
  network's name and password and pick its security (WPA, WPA2 and WPA3
  are one choice; None for an open network); tick Hidden for a network
  that does not broadcast its name. The password is not kept anywhere,
  and the code does not go to History; it is in the text box, so anyone
  who sees the window sees it.
- **PromptPay...** makes a code to receive money by PromptPay: a bank
  app scans it and pays you. Type your PromptPay ID (a phone number, a
  national or tax ID, or an e-wallet ID). The amount starts as the
  result shown, or the newest one, when it is a number; leave it blank
  and the payer types it. The ID is kept until SoftCalc closes, never
  saved. Check the name the bank app shows before the first real use.
- **Open file...** reads the QR codes in a picture file (a photo of a
  small, 21 x 21, code drawn by hand with thin strokes too, shown as
  plain squares). **Clipboard ▾**
  > **Paste** takes the clipboard: its text as a code, or the codes in
  its picture (clip the code on screen with Win+Shift+S first);
  **Clipboard history...** opens Windows' clipboard history (Win+V;
  Windows asks to turn it on the first time) to pick an older one. A
  picture or a picture file dropped on the window is read too, and
  Ctrl+V in the text box reads a picture on the clipboard. The
  text goes in the text box and its code is drawn as it was read (a
  mirrored code put right): the Code column shows its level, mask and
  version, and the line under the code says whether SoftCalc makes the
  same code or how many modules differ. Changing the text or a code
  setting draws SoftCalc's own. With several codes in the picture, a
  list at the top picks one.
- Barcodes are read too: EAN-13, EAN-8, UPC-A, UPC-E, Code 128,
  Code 39, Code 93, ITF, Codabar, GS1 DataBar, Data Matrix, PDF417,
  Aztec and MaxiCode. The line under the code names the kind. A
  product number (EAN or UPC) says who gave it out from its first three
  digits, such as GS1 Thailand for 885: where the brand registered, not
  where the goods were made; 978 and 979 are books (ISBN), 977
  magazines (ISSN), 2 a store's own numbers. A Codabar's start and stop
  letters are dropped. The text read is drawn again as the same kind
  (GS1 DataBar and MaxiCode as a QR code).
- **Making barcodes:** in the Code column, **Type** picks **QR**,
  **1D barcode** or **2D**. For 1D and 2D, **Kind** takes the place of
  Level: EAN-13, EAN-8, UPC-A, UPC-E, Code 128, Code 39, Code 93, ITF
  and Codabar; Data Matrix, PDF417 and Aztec. Version, mask and the
  penalty table are hidden then.
  - The text is checked for the kind, with the reason when it does not
    fit. EAN and UPC take digits: type them without the check digit
    and it is added (the line under the code says which), or with it
    and it is checked. Code 39 and Code 93 take A-Z, 0-9 and
    `- . space $ / + %` (Code 128 takes small letters too); ITF an even
    count of digits (ITF-14: 14); Codabar 0-9 and `- $ : / . +`, with
    A-D only at the ends. Thai goes in 2D codes only.
  - **Height:** a 1D code's bars as a share of its width; a PDF417's
    rows in modules. A Data Matrix is a **Square** or a **Rectangle**
    (Shape); an Aztec code is always square.
  - The Style tab works on barcodes too: colours, frame, texts, icons.
    The bars stay square: Dots, Corners and the logo are for QR codes.
    **Turn a barcode 90°** draws a 1D or 2D code a quarter turn; the
    texts stay level. **From the code** under a product number puts its
    digits there, the check digit too.
  - Copy, Save image, Print (the width is the code's own, without its
    quiet zone), Full screen and Saved keep the kind. Each copy looks
    different is for QR codes only.
- **Make ▾** has the other codes a phone camera acts on, each with its
  own form: **Phone number** (the phone calls it), **Text message
  (SMS)** (a number and a message ready to send), **E-mail** (address,
  subject and body ready to send), **Contact (vCard)** (name, phone,
  e-mail, organisation, address, website, note, to save in contacts),
  **Event** (title, start and end, or whole days, place and notes, to
  add to a calendar) and **Place (map)**. A field that is wrong is
  named under the form. What a phone does with each is up to the phone
  and its camera app.
- Scanners read text messages and events differently, so their forms
  have a **Form** list: a text message as `sms:...?body=` (Android,
  the first), `sms:...&body=` (iPhone) or `SMSTO:` (older scanners);
  an event as a Google Calendar link (the first), a VEVENT, a whole
  iCalendar or an Outlook.com link (the links open the calendar's
  new-event page in the browser or its app). The form picked is kept until SoftCalc closes. Try each
  with your phone.
- **Place** takes the latitude and longitude as a map copies them
  (`13.7563, 100.5018`), `geo:`, or a link from Google Maps,
  OpenStreetMap, Bing Maps, Apple Maps or Longdo Map; a map link on
  the clipboard is put in by itself. A short link shared from the
  Google Maps app (`maps.app.goo.gl/...`) holds no place: **Look up**
  asks Google where it goes (only when pressed). Under the box, in
  green, **Found:** gives the latitude and longitude as soon as they
  are found, for any map link; red says what is wrong. **Map ▾** beside it opens a map in the browser, at
  the place typed or blank, to find a place and copy its link.
- A place code gets **Open map ▾**: it opens the place in Google Maps,
  OpenStreetMap, Bing Maps, Apple Maps or Longdo Map in the browser,
  or copies the latitude and longitude. **Sites in this menu** picks
  which sites it lists.
- The line under the code says what the text holds: a link, a Wi-Fi
  network, an e-mail, a phone number, a text message, a contact, an
  event, a place, a payment code (such as PromptPay) or text. A link
  gets **Open link**, which opens it in the browser; nothing opens by
  itself. A network with a password gets **Copy password**, a place
  **Open map ▾**.
- In Output, **To Input** puts a one-line text in Input, to work out or
  change.
- The code is dark on white in every theme. Thai and other letters go
  as UTF-8. Up to 2953 bytes fit (about 980 Thai letters); a longer
  text says `Too long for a QR code`.
- Over 300 bytes (about 100 Thai letters) the window says the code is
  large: some scanners cannot read it, such as one built into a tablet,
  while a phone camera or LINE's scanner reads them all. Google Lens may
  not read a QR code that holds plain text.
- When the window says the code is small, make it larger or save the
  image: a camera needs about 4 screen pixels a module.
- The **Code** column: **Level** is how much of the code can be lost
  (a smudge, a fold) and still read: L 7%, M 15%, Q 25%, H 30%; a higher
  level makes a larger code. Auto takes M, or L when M cannot hold the
  text. **Mask** is the pattern laid over the data so the code has no
  large blocks or runs; every mask reads, and the code keeps its size.
  The table scores the eight masks: the share of dark modules and four
  penalties, N1 (runs of 5 or more alike), N2 (2×2 blocks), N3 (runs
  that look like a corner square) and N4 (dark away from half). Auto
  takes the lowest total and is marked `auto`; click a row, or pick a
  number, for that mask, such as to make the same text look different.
  A new text goes back to Auto. **Penalty weights** set how much each
  rule counts in the total (the standard's 3, 3, 40 and 10; **Standard**
  puts them back), and Auto picks by them. **Version** sets the size,
  from 1 (21×21 modules) to 40 (177×177); a larger version leaves the
  rest as padding, and a text too long for it says the smallest that
  holds it. Auto takes the smallest. The version stays for the next
  text. The level and the weights are kept; Copy image and Save as
  image use the code as shown.
- The **Style** tab draws the code your way: a **Colour set**, or each
  of the six colours (dots, corners, background, frame, outside the
  frame, text): click one to pick it, or drag a colour onto the code and
  the part under the mouse takes it. **Dots** and **Corners** are
  square, rounded or circle. **Logo...** puts a picture in the middle (a
  picture file dropped on the code while the tab is open does too);
  Auto level takes H then. **Frame** draws a line, rounded or thick
  border; **Space** sets the room round it (for decorations). **Text
  above** and **Text below** write up to two lines each (Enter for the
  second), or **From the code** takes it from what the code holds (a
  network's name, a PromptPay payee and amount, a link's site).
  **Font** picks the texts' font, bold and italic (**Auto**: Segoe UI,
  Leelawadee UI for Thai), and its size: Auto (as large as fits) or a
  share of the code's width, made smaller only when a line would not
  fit. **Icon of the code's kind** puts a Wi-Fi, phone, mail, map pin...
  icon before the text below. The window reads the styled code
  back and says so in red when it does not read, or when its colours
  are hard for a scanner. The screen, Copy image and Save as image (PNG
  or SVG) use the style, and it is kept. **Plain style** puts it back.
- The **Icons** tab decorates the picture: 100 icons, **Filled** or
  **Line**; drag one onto the frame, or click it to add it at the next
  corner. **Picture file...** (or a picture file dropped on the frame)
  adds your own picture. A decoration never sits on the code: dropped
  there, it moves out past the nearest side (give it room with
  **Space**). On the picture, drag a decoration to move it, turn the
  wheel over it to size it, and right-click it for its colour (icons
  take the frame's colour until given one), filled or line, to bring it
  to the front, or to remove it; a colour dragged onto it colours it
  too. **Remove all** takes them off. Icons: Phosphor (MIT).
- The **Saved** tab keeps codes in SoftCalc: **Save as new...** keeps
  the code shown with its level, version, mask and whole style (its
  logo and pictures copied into the data folder, so moving the files
  does not lose them). Double-click one (or **Open**) to show it again,
  change it and **Update** it, print it or save it as a picture.
  **Rename...**, **Duplicate** and **Delete...** (asked first; it
  cannot be undone); the box above searches names and texts. A Wi-Fi
  password or a PromptPay ID is kept in the data folder as it is: the
  window asks first.
- **Print...** prints copies of the code with its style: the number of
  **Copies** and the **QR size** in centimetres, the code's own square
  as a ruler measures it; the window says the whole picture's size with
  its quiet zone, frame and text. **Each copy looks different** gives
  each copy another mask, so the same text makes codes that do not look
  the same (the mask shown first, then the others; past eight they
  repeat). The page: the **Gap** between pictures, the **Margins**,
  **Portrait** or **Landscape**, and **Centre on the page** (off: from
  the top left). **Cutting** draws guides to cut the pictures apart:
  dashed **Cut lines** through the middle of the gaps, or **Crop marks**
  at each picture's corners; the window says the size of a piece cut
  on them (on the lines a piece keeps half the gap each side).
  The window says how many fit on a page; **Preview...** shows the
  pages before **Print...** picks the printer; a PDF printer is offered
  a name with the date and time. The choices are kept.
- **Print several...** in the Saved tab puts different saved codes on
  one sheet, each with its own style: the copies of each (0 leaves it
  out) and one **Code size**; each cell is the size of the largest
  picture, a smaller one centred in it. The page choices are Print's.
- **Full screen** (Ctrl+F or Ctrl+Shift+F) shows the code, with its style, as
  large as the screen allows, for someone to scan from across a desk.
  Esc, Enter, Space or a click closes it.
- **Screen region...** (Ctrl+R or Ctrl+Shift+R) reads a code or
  barcode anywhere on the screens without clipping it first: the
  SoftCalc windows go see-through, a banner at the top says what to do,
  then drag a box around the code. A click alone, or **Read every
  screen**, reads them all (about a second on a 4K screen); **Cancel**,
  Esc or a right click stops.
<!-- /desktop -->

## Clearing

View > Clear History (ribbon: **Clear**) empties History at once; it
does not ask. `answer` keeps its value; `$n` start again.
