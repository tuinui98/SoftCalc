# QR codes and barcodes

<!-- desktop -->
On the desktop the QR & Barcode window is in Data and files (QR codes).
<!-- /desktop -->

<!-- web -->
⋮ > **QR code** opens the QR view: it makes a code from a text, reads
codes from the camera, a picture or the clipboard, and keeps the codes
you save. Back closes what is on top first (a sheet, then the view).

```calc
:qr 2.5 kg rice, 180 baht
:qr #3 = $3
:qr
```

- `:qr text` opens the view with the text as a code. `$n` in it is
  result `n`, `#n` its line, as on the desktop. `:qr` alone takes the
  clipboard: a text becomes a code, a picture is read. `:qr wifi` alone
  opens the Wi-Fi form.
- A History line's menu has **QR code** (its **Result**, the **Line**,
  or **Line = result**) and **QR code as** (the line for another
  program).

## Making a code

- Type in the text box: the code follows as you type. **Clear** empties
  it. **Link**, **Wi-Fi**, **PromptPay** and **Make ▾** (phone, text
  message, e-mail, contact, event, place) open a form that writes the
  text; a code of a known kind gets **Edit** to change it in its form.
- **Place** takes a map link or coordinates; **Here** uses where the
  phone is, and **Map ▾** opens the place on a map site.
- **Convert to ▾** rewrites the text for another program, as `:qr matlab`
  and the others do on the desktop.
- The **Code** fold: **QR**, **1D barcode** or **2D** (Data Matrix,
  Aztec, PDF417); for a QR code **Level**, **Version** and **Mask** with
  the penalty table (tap a row for that mask); for barcodes the
  **Kind**, the height, and **Turned** for a quarter turn.
- The **Style** fold: colours (tap a part of the code, then a colour),
  dot and corner shapes, a frame, a logo, texts above and below, a font,
  and decorations (icons or your pictures) dragged round the code and
  pinched to size. The styled code is read back, and a warning says when
  it does not read.
- **Save picture** writes it as a PNG, with its style; **Copy text**
  copies the text, **To Input** puts it in Input, and **Share ▾** sends
  the text, the picture or both to another app.
- **Full screen** shows the code on white as large as the screen
  allows, for someone to scan; the Android app keeps the screen on at
  full brightness. A tap closes it.

## Reading codes

- **Camera** reads with the back camera inside the square: tap to
  focus, pinch to zoom, and the light button by the picture turns the
  torch on where the phone has one. The two arrows next to it change
  the camera; with more than two, they list them. The next start is
  with the camera used last. The two triangles turn the mirror on or
  off, for each camera apart: a camera facing you starts with it on,
  and codes read either way. The focus of many front cameras is fixed:
  move the code nearer or farther. **Stop camera** ends it. **Picture** reads a picture file, **Clipboard** a
  copied picture. A browser opens the camera only on an https page.
  A small (21 x 21) code drawn by hand with thin strokes reads too, and
  is shown as plain squares.
- The view says what a code holds and offers what fits: **Open link**,
  call, message, e-mail, map, the Wi-Fi password (Show, **Copy
  password**, cleared after 30 seconds), **Add to definitions** for
  SoftCalc's own. Nothing opens by itself.
- In the Android app **Join network** offers a read Wi-Fi network to
  Android (Android 11 and later; older ones open the Wi-Fi settings).
- A plain text gets **Search the web**; a product barcode (EAN, UPC)
  **Look up the product**, a book's ISBN **Look up the book**.
- A code read is drawn as it was made, and the Code fold shows its
  version, level and mask and whether SoftCalc makes the same code. A
  tap on the text box draws SoftCalc's own.
- Several codes in one picture are listed: tap one to show it.

## Saved codes

- **Saved** keeps codes in this browser or app, each with its style:
  **Save as new** keeps the code shown. Tap a code in the list to see
  its picture and text on top; tap others to compare, then **Open** to
  edit it. While an opened code differs from what is kept, **Update**
  shows beside Saved (and in the list); Clear stops editing it.
- **Rename**, **Copy** and **Delete** (asked first). Past five codes a
  box searches names and texts. A Wi-Fi password or a PromptPay ID is
  kept as typed: SoftCalc asks first.
- **Export** writes them all to one file and **Import** reads one, the
  same file as the desktop's Saved tab.

## Printing

- **Print...** prints copies of the code with its style: **Copies**,
  the **Code size** in centimetres (the code's own square), the **Gap**,
  the **Margins**, A4, A5 or Letter, **Portrait** or **Landscape**,
  **Centre on the page**, **Cutting** (cut lines or crop marks), and
  **Each copy looks different** (another mask each). A preview shows
  the pages.
- **Print several...** in Saved puts different saved codes on one
  sheet, each with its own style: − and + set the copies of each (0
  leaves it out); the cell is the size of the largest picture.
- **Print or PDF...** opens the browser's or Android's print dialog,
  where Save as PDF makes a file; **Save pages as PNG** writes 300 dpi
  pictures. The names carry the date and time.

## In the Android app

- Long-press the SoftCalc icon for **Scan QR**, straight to the camera;
  it can be dragged to the home screen.
- Quick Settings tiles: **Scan QR** opens the camera, **SoftCalc** the
  calculator (unlock first on a locked screen).
- Share a place from Google Maps, or any text, to SoftCalc: a map link
  opens the Place form (a short link is looked up), any other text
  becomes a code.
<!-- /web -->
