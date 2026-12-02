# Display and precision

Two separate things decide what a result looks like:

- **Precision**: how many significant digits SoftCalc calculates with.
- **Decimal places**: how many digits after the point are shown. The
  stored value keeps full precision.

## Precision

<!-- desktop -->
View > Advanced Options (Customize Ribbon can add a **Prec** button,
see *Ribbon*):

| choice | digits |
|---|---|
| Low Precision | 32 |
| Medium Precision | 64 |
| High Precision | 128 |
| Extreme Precision | 512 (slow) |
<!-- /desktop -->

<!-- web -->
Settings > Precision: 32, 64, 128 or 512 (slow) significant digits.
<!-- /web -->

A result with more digits than the precision allows is written in
scientific form: `2^200` at 32 digits is
`1.6069380442589902755419620923412e60`.

## Decimal places

<!-- desktop -->
![The ribbon: Angle, Decimals, Tools, View, History and Window groups](img/ribbon.light.png)

Ribbon **Decimals** group, or View > Decimal Places:

- **More** / **Fewer** (the `.00` buttons) step the places from 0 to 30;
  from All they start at 2;
- **All** shows every digit the precision gives (the default);
- **Pad with Zeros** writes `2.50` instead of `2.5`.

The group's caption shows the current setting, such as `0.00` or `all`.
<!-- /desktop -->

<!-- web -->
Settings > Decimals:

- **−** / **+** step the places from 0 to 30; from all they start at 2;
- **all** shows every digit the precision gives (the default); the
  count then reads `*`;
- Settings > Pad zeros writes `2.50` instead of `2.5`.
<!-- /web -->

Decimal places round half away from zero and apply to decimal output
only.

## Output base

<!-- desktop -->
View > Hexadecimal / Decimal / Octal / Binary Output (Customize Ribbon
can add Dec, Hex, Bin and Oct buttons):
<!-- /desktop -->

<!-- web -->
Settings > Output base, or the **dec ▸** key (each tap: dec, hex, oct,
bin):
<!-- /web -->

```calc
255                   => 255
```

The same `255` reads `0xFF` in hex, `0o377` in octal and `11111111b` in
binary. Fractions work too: `3.5` in hex is `0x3.8`.

The output base changes only how answers are written. What you type is
read the same in every base: `10` is ten, and a hex number needs its
prefix, `0xCF` (`CF` alone is a name). So a line means the same thing
whichever base shows its answer.

When you type a number in another base than the output, History shows
it converted on the right, faint (`0x1F+1` shows `31+1`), and so does
the hint line while you type.

## Settings typed in Input

A line that starts with `:` changes settings instead of calculating:

```calc
:deg :prec 64         => Degrees, Precision 64
sin(30)               => 0.5
:hex                  => Hexadecimal
255                   => 0xFF
:dec :digits 2 :pad   => Decimal, 2 decimal places, Pad zeros on
2.5                   => 2.50
:digits all :pad off  => All digits, Pad zeros off
:prec 100             => ERROR:Precision is 32, 64, 128 or 512
```

| setting | type |
|---|---|
| angle | `:deg` `:rad` `:grad` |
| output base | `:dec` `:hex` `:bin` `:oct` |
| precision | `:prec 32`, `64`, `128` or `512` |
| decimal places | `:digits 0` to `512`, or `:digits all` |
| pad with zeros | `:pad on` / `:pad off` |
| RPN mode | `:rpn on` / `:rpn off` (or `:infix`) |
| word size of `twos` and `signed` | `:word 8`, `16`, `32` or `64` |

- Full names work too: `:degrees`, `:hexadecimal`, `:precision 64`,
  `:decimals 2`, `:wordsize 16`, and `=` in place of the space
  (`:prec=64`). Letter case does not matter.
- Several on one line apply together; if one is wrong, none of them
  changes and the error says what it takes.
- A setting typed is kept like one picked from the menus, and the
  menus and buttons show it at once.
- The line is not a result: it leaves `answer` and `$1` as they were.
- `:` alone lists every setting as the line that sets them all again,
  such as `:prec 32 :rad :dec :rpn off :digits all :pad off :word 32`;
  copy it to put the same settings back later.
- While you type, the hint line lists the commands, then what a command
  takes (`:prec` shows `32 64 128 512`).

### Number formats

`:fmt` turns on number formats for a while, so numbers written with a
suffix or a word read as numbers:

```calc
:fmt                  => Number formats on: words, si, bin (off after 10 min without use)
20k/2500              => 8
4.7u*2                => 0.0000094
3Gi                   => 3221225472
2.5 billion+1         => 2500000001
1.5m*1k               => 1.5
:fmt off              => Number formats off
2k                    => ERROR:Unknown name 'k'
[fmt] 1.5M/3          => 500000
```

| kind | written | value |
|---|---|---|
| words | `thousand` `million` `billion` `trillion` | 10^3, 10^6, 10^9, 10^12 |
| si, up | `k` `M` (or `meg`) `G` `T` `P` | 10^3 to 10^15 |
| si, down | `m` `u` `n` `p` `f` | 10^-3 to 10^-15 |
| bin | `Ki` `Mi` `Gi` `Ti` | 2^10, 2^20, 2^30, 2^40 |

- The three come on together. Letter case matters for the suffixes: `m`
  is milli and `M` mega (`meg` too, as in circuit tools); words take any
  case, with or without a space (`2.5 billion`, `2.5billion`), and only
  in full (`bn` stays free for a name).
- A suffix counts only right after a number, with no letter after it:
  `3kg` is still `3*kg`, `1E3` is still an exponent, `101b` still binary.
- `:fmt off` turns them off; `:fmt 30m` (or `:fmt 2h`) turns them on for
  that long without use. They go off by themselves after 10 minutes in
  which no line used one, and History says so. `:fmt` while they are on
  says how long is left.
- `[fmt]` in front of a line uses them for that line only.
- History shows the line as typed, with `fmt` faint on the right; a
  click on it brings back the line with plain numbers (`20000/2500`).
- While they are on, the hint line shows the value of the number at the
  caret (`2k = 2000`), and `fmt` at its right; a click or tap on that
  turns them off.

### Restart and exit

- `:restart` starts a new engine, as if SoftCalc were opened again: the
  settings, variables and functions come back, and so do `answer` and
  `$1`, `$2`... from History; number formats go off. History says
  `(engine restarted)` with how long it took. Use it when a calculation
  seems stuck or the engine misbehaves.
<!-- desktop -->
- `:exit` or `:quit` closes SoftCalc, as the window's close button does
  (everything is saved as usual; with a timer or alarm set it asks
  first, see Dates and time).
<!-- /desktop -->
<!-- web -->
- `:exit` or `:quit` closes the Android app. A browser tab cannot be
  closed this way: History says to close the tab.
<!-- /web -->
