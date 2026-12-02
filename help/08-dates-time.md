# Dates and time

## Dates

Write a date as `dd.mm.yyyy`, with an optional time after a space.

```calc
25.12.2026 - 1.11.2026        => 54
1.11.2026 + 30                => 01.12.2026
today + 30
now [longdatetime]
```

- `date - date` is a number of days; `date + n` and `date - n` are
  dates. A fraction of a day adds a time.
- `today` is the current date, `now` the current date and time.
- Years are Gregorian (2026, not 2569).

## Durations

Write a duration as `h:mm` or `h:mm:ss`; hours may go past 24.

```calc
1:30 + 0:45                   => 2:15:00
8:00 * 5                      => 40:00:00
36:00:00 / 1:30               => 24
```

- Durations add to durations and to dates; they multiply and divide by
  numbers. A duration divided by a duration is a number.
- `1:30 + 2` is an error: is 2 hours or days? Write `1:30 + 2:00`.
- To get hours as a number, divide: `(17:45 - 9:15) / 1:00` is 8.5.

## Formats

Tags without an arrow format a date. Conversions > Date Format inserts
them.

```calc
1.11.2026 [longdate]          => Sunday, 1 November 2026
fromepoch(0) [utc->local]
```

| tag | gives |
|---|---|
| `[longdate]` | Sunday, 1 November 2026 |
| `[longtime]` | 14:05:09 |
| `[longdatetime]` | both |
| `[epoch]` | Unix seconds |
| `[fromepoch]` | a date and time from Unix seconds |

The same names work as functions: `longdate(today)`, `epoch(now)`.

## Time zones

`[utc->local]` and `[local->utc]` shift a date-time by this computer's
current time zone offset.

## Stopwatch, timer and alarm

Typed in Input in any view, or from the Timers window. The running ones
show faint at the right of the hint line under Input (`⏱ 0:01:23.4`,
`⌛ 4:12`, `⏰ 0:02`, `+2` for more); click or tap them to open the window.

```calc
:sw
:lap
:lap "water"
:sw pause
:sw
:timer 5m "tea"
:alarm 14:30 "call"
:timer *
:timer 90                     => ERROR:A timer needs a length, not a number; write :timer 5m, 90s, 1h30m, 0:05:00 or a sum giving one (0:05*3), a name in quotes after it
```

| line | does |
|---|---|
| `:sw` or `:stopwatch` | starts the stopwatch, or stops it |
| `:sw pause`, `:sw go` | pauses it, goes on |
| `:lap` or `:sw lap` | a lap; the stopwatch runs on (not while paused) |
| `:lap water`, `:lap "water"` | a lap with a note |
| `"note"` after `:sw`, `:sw start`, `stop`, `pause` | a note with the start, the stop or the pause (`:sw pause "phone"`) |
| `:sw reset` | clears it without a record |
| `:sw last` | the last run with its laps, pauses and notes, when it ran, also after a restart |
| `:timer 5m` | a timer: `90s`, `1h30m`, `1.5m`, `0:05:00`, or a sum such as `0:05*3` or `now+0:15` |
| `:alarm 14:30` | an alarm at the next 14:30; `30.11.2026 7:00`, `today+1+7:00`, `now+0:15` |
| `"name"` after either | names it; a name in use sets that one's time again |
| `exact` last | the Android app rings it on the second (`:timer 5m "tea" exact`); elsewhere it rings as always |
| `:timer`, `:alarm` | what is left of each |
| `:timer off`, `:alarm off "call"` | cancels all, or the one named |
| `*` after any of them | lists what is going: the stopwatch, every timer and alarm |

- Stop and Lap go to History with the time as the result, `0:01:23.45`,
  and the label faint on the right (`Lap 2, total 0:01:23.45 · water`);
  it is `answer`, so `answer/12` works. A lap's line is the one that took
  it (`:sw lap`, `:lap`), so Enter on an empty Input takes another lap;
  Stop's line is the time, so Enter after it starts nothing. Stop also says when the run started
  and ended (`Stopwatch, 3 laps, 14:02:10 – 14:03:33`), then lists the
  run from `Started 14:02:10` through its laps and pauses (each with its
  clock time) to `Stop`: the time since the last lap, the total and the
  clock time it stopped.
- A note keeps 100 characters; quotes in it are dropped. Going on after
  a pause takes no note.
- `5:00` is five hours as a duration, so write `5m` or `0:05`.
  `:alarm 0:15` is a quarter past midnight; `now+0:15` is fifteen
  minutes on, the same as `:timer 15m`. A plain number is refused:
  `now+90` would be ninety days.
- Typing a name in quotes shows the names in use in the hint line.
- When one is done, History says so and the sound plays: once, again
  every 2 seconds for a minute, or not at all (the window's choice);
  any key quiets it. Ones done while SoftCalc was closed show on the
  next start, without a sound.
<!-- desktop -->
- Closing SoftCalc with a timer or alarm set asks first, as they do not
  ring while it is closed (a running stopwatch counts on, so it does not
  ask). **Don't ask again until SoftCalc closes** skips the question for
  the rest of that run; the next start asks again.
<!-- /desktop -->
<!-- web -->
- In a browser, closing the tab with a timer or alarm set asks first
  (the browser's own question). The Android app rings them anyway.
<!-- /web -->
<!-- desktop -->
- The taskbar button flashes when SoftCalc is not in front. **F8**
  starts or stops the stopwatch, **Shift+F8** takes a lap, **Ctrl+F8**
  pauses or goes on, **Ctrl+Shift+F8** resets it, in every SoftCalc
  window (Graph, Random, Help, a dialog too).
<!-- /desktop -->
<!-- web -->
- A phone also buzzes. On a keyboard, **F8** starts or stops the
  stopwatch, **Shift+F8** takes a lap, **Ctrl+F8** pauses or goes on,
  **Ctrl+Shift+F8** resets it (also a keyboard on a phone or tablet).
- In the Android app, a timer or an alarm still rings while the app is
  in the background or closed: Android shows a notification when it is
  done, and the History line shows when the app comes back. The first
  one asks leave to notify. For the notification to come on time,
  Android 12 and later need **Alarms & reminders** turned on for
  SoftCalc; the app offers to open that setting, and after **Cancel**
  does not ask again until it is next started (Settings > Apps >
  SoftCalc > Alarms & reminders turns it on later).
- An **exact** one (`exact` after the line, or the **Exact** box beside
  Start) is handed to Android as an alarm clock is: it rings within a
  second or so also with the screen off and the app closed, where a
  plain one may come some seconds late. While one is set, Android shows
  the alarm icon in the status bar, and the lists and its countdown page
  show ⏰. It needs Alarms & reminders: setting one while that is off
  offers the setting every time, and until it is on the exact one rings
  as a plain one. Exact ones are set again after the phone restarts.
- If one shows only
  when the app is opened again, the phone holds it back: allow it in
  Settings > Apps > SoftCalc > Notifications (the **Timers and alarms**
  category, also during Do not disturb), and on phones that stop apps
  in the background (vivo, iQOO, Xiaomi and others) let SoftCalc run in
  the background (battery, autostart). With the screen off a phone may
  ring some seconds late. In a browser,
  nothing sounds while the page is away; the line shows when it comes
  back.
<!-- /web -->

### The Timers window

<!-- desktop -->
Tools > Stopwatch & Timers, or a click on the readout. Three tabs:
<!-- /desktop -->
<!-- web -->
⋮ > Timers, or a tap on the readout. Three tabs:
<!-- /web -->

- **Stopwatch**: the time large, and under it when the run started (or
  when the last one ran); Start / Stop, Pause / Go on, Lap, Reset; a
  **note** field: its text goes with the next Start, Lap, Pause or Stop
  button (Enter takes a lap); the F8 keys take no note. The list holds this run, or the last one: the
  start (▶), laps, pauses (⏸) and the stop (■, the time after the last
  lap and the total, not a lap of its own), each with its clock time
  **At** and its note. ✎ on a row puts its note in the field, selected;
  Lap reads **Set**, and **Cancel** or Esc leaves it as it was
  (Shift+F8 meanwhile takes a new lap). Notes
  changed later stay as they were in History.
<!-- desktop -->
  Right-click the list: **Copy all** copies it with tabs, for a
  spreadsheet.
<!-- /desktop -->
<!-- web -->
  **Copy all** under the list copies it with tabs, for a spreadsheet.
<!-- /web -->
- **Timer** and **Alarm**: a field for the length or time and one for a
  name, Start, and the list with time left; ✕ takes one off. ✎ puts
  one in the fields above to change: its time is selected, ready to
  type over, and Start reads **Set** (the new time runs from now, and a
  new name renames it); **Cancel** or Esc leaves it as it was.
<!-- web -->
  In the Android app, **Exact** beside Start makes the next ones exact;
  each tab keeps its last choice.
<!-- /web -->
- **Sound when done**: once, repeat or off; **Quiet** stops a sound.

It opens on the tab of the timer or alarm nearest to done; with none
running, on Stopwatch. Opened again while it is open, it keeps its tab.

### A countdown page

<!-- desktop -->
Double-click a timer or an alarm (or select it and press Enter):
<!-- /desktop -->
<!-- web -->
Tap a timer or an alarm:
<!-- /web -->

- Its name, and this computer's date and time.
- Three numbers, the first large. Click one to choose what it shows,
  **Time left** (counts down, then `T+` once done), **Since start**,
  **% done**, **% left**, **Set length**, **Started**, **Ends** or
  **Clock**, and its format: `ddd hh:mm:ss.s`, `hhh:mm:ss.s`,
  `mmm:ss.s` or `ssss.s` for a length, `HH:mm:ss.s`, `HH:mm:ss` or
  `dd.MM.yyyy HH:mm:ss.s` for a time of day. The choice is kept, once
  for timers and once for alarms.
- **Decimals** in the same menu go for all three numbers: **Show**,
  **Small** (the tenths at about half the height, the first choice) or
  **Hide** (cut off, so the last second shows `T- 0:00:00` and then
  `T+ 0:00:00`; `45.9 %` shows `45 %`).
- **Set** (the length; for an alarm, the wait from when it was set),
  **Started** and **Ends**.
- **Change time…** takes a new length or time as the line would; a
  timer counts it from now or from its start.
- In the last 10 seconds the main number turns amber and ticks each
  second (**Quiet countdown** turns the ticks off); when done it counts
  on as `T+` in red until **Dismiss**.
