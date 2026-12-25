# Otaku Millionaire Hot Seat

The control program for the Otaku Millionaire Hot Seat quiz show: six contestants, fifteen questions,
a clock on every question. Written in **C#** with **Windows Forms** for **.NET Framework 4.8.1**,
following the 2026 rules, and modelled on the original program (its screens, its order of events, its pictures
and its sounds).

The host runs the show in one window. The players and the audience watch a second window, the
**Player Screen**, which normally goes on a projector or TV.

## Download and install

The installer of each release is on the
[releases page](https://github.com/Golden-Belt-Otaku/Otaku-Millionaire-Hot-Seat-15-Questions-C-sharp/releases/latest):
download `Otaku.Millionaire.Hot.Seat.Setup.exe` and run it. It installs for the current user only and
asks for no administrator rights. Each release is built from this repository by GitHub Actions; see
the [code signing policy](#code-signing-policy).

To remove the program, choose **Uninstall Otaku Millionaire Hot Seat** in its Start menu folder, or
uninstall it under **Settings > Apps > Installed apps**. The files the program wrote itself stay in
`%LOCALAPPDATA%\Otaku Millionaire Hot Seat`; delete that folder to remove them too.

## What you need

- Windows 10 or 11 with .NET Framework 4.8.1 (part of Windows 11 from version 22H2).
- To build: Visual Studio with the **.NET desktop development** workload and the
  **.NET Framework 4.8.1 targeting pack**. No NuGet packages are used.

## Build and run

Open `Otaku Millionaire Hot Seat.slnx` in Visual Studio, choose **Release** and build. The `.slnx`
solution file needs a recent Visual Studio 2022 (version 17.13 or later); with an older version open
`Otaku Millionaire Hot Seat\Otaku Millionaire Hot Seat.csproj` instead, or use the command below.
From a Developer PowerShell in this folder:

```powershell
msbuild "Otaku Millionaire Hot Seat\Otaku Millionaire Hot Seat.csproj" /p:Configuration=Release
```

The program is written to
`Otaku Millionaire Hot Seat\bin\CSharp\Release\Otaku Millionaire Hot Seat.exe`.
All pictures and all 82 sounds are built into that one file, which is why it is about 940 MB.
Hand it out together with `Otaku Millionaire Hot Seat.exe.config` from the same folder.

While working on the program, a build without the sounds takes a few seconds and gives a silent
program of under 1 MB:

```powershell
msbuild "Otaku Millionaire Hot Seat\Otaku Millionaire Hot Seat.csproj" /p:Configuration=Debug /p:EmbedAudio=false
```

### Building the setup program

`OMHS Setup File.iss` is an Inno Setup script that packs the program into an installer:

1. Build the **Release** program first, with the command above.
2. Compile `OMHS Setup File.iss` with Inno Setup. The script takes the program and its `.exe.config`
   from `Otaku Millionaire Hot Seat\bin\CSharp\Release`.
3. The installer is written to the `Release` folder next to the script, as
   `Otaku Millionaire Hot Seat Setup.exe`. (Git ignores that folder.)

The installers on the releases page are not built by hand: `.github\workflows\release.yml` builds
the program, runs the tests, checks the sounds and compiles this script on GitHub for every pull
request and every push to `main`. When a version tag is pushed it publishes the installer as a
release. To make a release, set the new version in `Properties\AssemblyInfo.cs` and in
`OMHS Setup File.iss`, merge that into `main`, and push a tag with the same number:

```powershell
git tag v33.1.0
```

```powershell
git push origin v33.1.0
```

The release is refused when the tag and the two version numbers differ.

Any `Otaku Millionaire Hot Seat Setup.exe` that was built before the script was changed to do this
contains the old program, not this one. Do not hand such a file out: build a new one.

### Building the MSIX package

The program can also be packed as an MSIX package, the kind of installer Windows itself installs
and removes. The package is not on the releases page yet: Windows installs a package only when it
is signed with a certificate the computer trusts, and signing is still being set up (see the
[code signing policy](#code-signing-policy)).

1. Build the **Release** program first, with the command above.
2. Run the pack script. It needs the Windows SDK, which Visual Studio installs:

   ```powershell
   powershell -ExecutionPolicy Bypass -File Package\Build-Msix.ps1
   ```

3. The package is written to the `Release` folder, as `Otaku Millionaire Hot Seat.msix` (about
   820 MB). Its version is the one in `Properties\AssemblyInfo.cs`.

That package is not signed. To sign it, give the script the certificate (by its thumbprint, from
your own certificate store) and the publisher, which must be the subject of that certificate
letter for letter:

```powershell
powershell -ExecutionPolicy Bypass -File Package\Build-Msix.ps1 -Publisher "CN=Golden Belt Otaku" -CertificateThumbprint "<thumbprint>"
```

`Package\AppxManifest.xml` describes the package; the publisher in it is a placeholder until the
signing certificate is known. `Package\Images` holds its pictures, made from the logo by
`Package\Make-Images.ps1`. On GitHub the same script builds the package for every pull request and
every push to `main`; there it is installed, the installed program checks its sounds, and the
unsigned package is kept with the build for seven days.

A copy that was installed from the package is the same program, with these differences:

- **Its own files.** Windows keeps what the program writes to
  `%LOCALAPPDATA%\Otaku Millionaire Hot Seat` (the show in progress, `Results.txt`,
  `Problems.log`) in the package's private folder instead:
  `%LOCALAPPDATA%\Packages\GoldenBeltOtaku.OtakuMillionaireHotSeat_...\LocalCache\Local\Otaku Millionaire Hot Seat`.
  **Uninstalling the package deletes that folder, `Results.txt` included**: copy the results
  elsewhere first if you want to keep them.
- **Replacement sounds** go into `%LOCALAPPDATA%\Otaku Millionaire Hot Seat\Sounds`, because
  nothing can be put next to an installed package (see [Sounds](#sounds)).
- **Question files on the command line.** There is no program file to drop the files onto. Drag
  them onto the window, or name them after `omhs`, the package's command-line name:
  `omhs "C:\Quiz\Questions"`.
- It can be installed beside a copy from the setup program. Only one of the two runs at a time,
  and each keeps its own files.

## Running a show

**Keep the host's window out of sight of the players and the audience.** As soon as an answer is
locked in, it shows whether that answer is right - before the answer is revealed. So do not let
Windows duplicate (mirror) the displays, do not point a camera at the host's display and do not
share the host's window in a video call: the room is shown the Player Screen and nothing else.

1. **Import the fifteen question files** on the Welcome page (see below).
2. Type the six players' names in line order. Player 1 starts in the Hot Seat. The game always has
   six players: a seat whose name is left empty is not left out but is played as "Player 1" to
   "Player 6", by its place in the line.
3. Click **Start The Show**. With a second display connected, the Player Screen opens there, full
   screen (the host's window opens on the main display when the program starts). If the projector
   or TV is the display Windows calls the main display, the host's window opens in front of the
   room: drag it to your own display **before** you click Start The Show. With two or more displays
   the last line of the bar on the Welcome page says so: "When the show starts, the Player Screen
   opens full screen on display 2. This window is on display 1: if the room can see it here, drag
   it to the other display before you click Start The Show." With one display
   the Player Screen opens as a normal window behind the host's window; the **Player Screen** menu shows or hides it,
   switches full screen (F11) and moves it to the next display. Outside a show, F11 or a double
   click on the Player Screen itself switches full screen and Esc leaves it. Its close box only
   hides it, so it cannot be lost during a show; it never takes the keyboard away from the host's
   window. During a show the last line of the bar at the bottom says where the Player Screen is:
   - With two or more displays: "Player Screen is on display 2." The full-screen Player Screen then
     keeps its display until **New Game** or the end of the program. The host's window, dropped on
     that display, goes behind it and is put back on its own display. A click on the Player Screen
     does nothing, and neither a double click nor Esc takes it out of full screen; F11 and
     **Player Screen > Full Screen** still do. Help and About can still be moved onto that display;
     the bar then warns, in yellow, that the window is covering the Player Screen. To swap the
     displays in a show, choose **Player Screen > Move To Next Display** first and then drag the
     host's window.
   - With one display (a laptop that duplicates its picture to a projector counts as one), in
     yellow, for the whole show: "One display only: the Player Screen is open behind this window.
     Everything on this window, the right and wrong marks included, is what the room sees if this
     display is shown to it." A show cannot be run properly that way: connect a second display and
     set Windows to **Extend**.
4. The large button always carries out the next step and its caption says what that step is. The bar
   at the bottom explains the step and shows who is in the Hot Seat, who is waiting and who is out.
5. During a question, click the choice the player gives as their final answer, or the picture of the
   lifeline they ask for. As soon as an answer is locked in, the host's page says whether it is
   right and, if it is wrong, marks the correct choice (except for a wrong first Double Dip answer:
   the player still has a second one); **Reveal Answer** shows it to the players. The host's screen
   does not show the correct answer before an answer is locked in. An answer or a lifeline the
   player called before the clock ran out can still be clicked after it has - until the time-out is
   revealed or the Pass is used, and on question 10 a lifeline only until the break. After such an
   Ask a Friend, Double Dip or Ask the Audience the clock restarts at 15 seconds. A click on
   **Trust the Computer** asks "Use Trust the Computer?" first (No is under Enter), because the
   answer the computer locks in cannot be changed. The clock runs on while the question is open.
6. Instead of clicking the large button you can press **Enter** or the **space bar**: the keyboard
   stays on that button for the whole show. A double click, or a key that is held down, counts once.
   The last page is the exception: **End Game** closes the program, so it takes a click (or the Tab
   key and then Enter) - one Enter too many cannot take the winnings off the screen.

**Help > How To Run The Show** in the program has the same steps in more detail.

### Taking a step back

**File > Undo Last Step...** takes the show back to just before the last of these: a lifeline was
used, an answer was revealed (also the first answer of a Double Dip, and a time-out), or the Second
Chance was taken. It asks first and names the step ("The show goes back to just before the answer to
Question 7 was revealed."); No is under Enter.

- Both screens, the players, the money tree, the lifelines and the record of the show are as they
  were at that moment - also when the show has moved on since: an undo on question 7, before
  anything was done there, goes back to just before the reveal of question 6.
- It takes back one step, once. The step before it cannot be taken back, and an undo cannot be
  undone. Other steps (showing a question, entering audience votes, moving on) are not steps to go
  back to. The entry is grey before the show, on the Winnings page and when there is nothing to
  take back.
- Every sound stops and none is played again; the bar begins with "Step undone."
- The clock comes back stopped at the time it showed. If it was counting down, the large button
  reads **Restart Clock**: the clock restarts at the 15-second mark at or above that time (17.5
  restarts at 30). A clock that stands exactly on a mark had just been started or restarted and gets
  that same time again: 15.0 restarts at 15, not at 30. The answer or the lifeline the player asked for can be clicked without restarting it.
- Trust the Computer, undone and used again on the same question, locks in the same choice as
  before: an undo cannot be used to make the computer choose again.

### If the show is interrupted

After every step the program writes the show down in
`%LOCALAPPDATA%\Otaku Millionaire Hot Seat\Show in progress.txt`, so that a crash or a power cut
does not end it. That file holds the fifteen questions **with their answers**, the six names and how
the game stands, in plain text: keep it as private as the question files. It is removed when the
Winnings page is reached, and when a show is ended with **File > New Game...** or by closing the
program (after the question "A show is in progress" is answered Yes).

When the program is started again (with or without question files handed to it), it asks "A show was
interrupted at Question 7 (date and time). Resume it?" - or "before Question 6" when the show stood
on the opening or a money tree page. Yes is under Enter.

- **Yes** brings both screens up at the last step that was written down, and the bar begins with
  "Show resumed." The clock is stopped: if it was counting down, **Restart Clock** restarts it at
  the 15-second mark at or above the time it shows, as after Undo Last Step. Music that was playing is not started again.
  Nothing can be undone until the next lifeline or reveal.
- **No** keeps the file, with its answers. **File > Resume Interrupted Show...** offers the show
  again for as long as no show is running; starting a new show replaces the file.
- Starting a new show removes the saved one for good. When the question "Resume it?" was not
  answered since the program was started (for example because question files were handed to a copy
  of the program that was already open), **Start The Show** asks first: "A show that was
  interrupted at Question 7 (date and time) is still saved. Starting a new show discards it ...
  Start the new show?" No is under Enter and leaves everything as it is.
- A file that is damaged, cut short or was changed by hand is not resumed. The program says so once
  and sets it aside as `Show in progress (unreadable).txt` in the same folder. That copy still
  holds the questions **with their answers**. It is removed whenever `Show in progress.txt` is
  removed (a new show is started, the Winnings page is reached, a show is ended by New Game or by
  closing the program); until then, delete it yourself if the computer is shared.

### The results file

When the Winnings page is reached, the result of the show is added to the end of
`%LOCALAPPDATA%\Otaku Millionaire Hot Seat\Results.txt`: when the show ended, the six names, one
line for each question that was played (who used which lifeline, who passed to whom, who answered
correctly, answered wrong or ran out of time), whether the Second Chance was offered and taken, the
result as the Winnings page words it, the prize and the winner. It holds no question and no answer.
Earlier results stay in the file. A show that is ended before the Winnings page is not recorded.

## Importing the fifteen question files

Each question is one plain text file. Any of these brings the files in:

- **Import Question Files...** on the Welcome page: select all fifteen files at once.
- **Browse...** in a row: choose the file for that one question.
- Drag the files, or the folder that holds them, onto the window.
- Drop the files or their folder onto the program's icon, or name them on the command line. If the
  program is already open, the files go to the open copy (unless a show is running there or its
  result is still on screen).

**Which file becomes which question.** Put the number of the question in every name, in the same way
in all of them: `Question 01.txt` ... `Question 15.txt`, `Anime Quiz 01.txt` ... `Anime Quiz 15.txt`
or `01 - Naruto.txt`, `02 - Bleach.txt` and so on. Write the number in digits, 01 to 15 (or 1 to 15):
Roman numerals (`Question IV`), number words (`Question Four`) and kanji numerals (`第四問`) are not
read as numbers, and such a file is treated as a file without a number. A number after the word "Question" or "Q" comes
first: `Question 3 v2.txt`, `Q[3].txt` and `Question 03 - Persona 5.txt` are all question 3. Among the
files without that word, the number at the start of the name counts if at least half of them begin
with a number of their own (`4 - Final Fantasy 7.txt` next to `5 - Bleach.txt` is question 4);
otherwise it is the last or the first number, whichever gives the most files a question of their own.
If fewer than half of them have a number at all, their numbers do not count. The rarer cases:

- Years and other numbers from 100 on, full dates such as `2026-05-01`, and endings such as `v2` or
  `- Copy (2)` are passed over when the name has another number: `05 - Anime Questions 2026.txt`,
  `Quiz 05 v2.txt` and `Quiz 05 - Copy (2).txt` are question 5, `2026-05-01 Quiz 03.txt` is question 3.
  A bare `(2)` can count: `Quiz 05 (2).txt` chosen alone goes to question 2.
- A number in a title can be taken for a question number: next to `Question 04.txt`, `Persona 5.txt`
  goes to question 5. Next to `Question 05.txt` it counts as a file without a number.
- Files without a usable number (`Question 16.txt` has none either) take the questions that are still
  free, in the order of their names. If no question is free, they are left out.
- Of two files for one question, one that can be used goes before one that cannot, and then the
  shorter name: `Question 05.txt` is used and `Question 05 v2.txt` is left out. But `Question 5 (1).txt`,
  `Question 5 (2).txt` and `Question 5 (3).txt`, chosen by themselves, become questions 1, 2 and 3.
- Names that count from 0 (`Question 00.txt` ... `Question 14.txt`) are taken one higher. So are files
  that are added later, for as long as the list holds one of those files, unless one is numbered 15.

The line under the list speaks of the files that were not simply put in their place: which file was
left out and why, which file of the list was replaced, where a file without a number went, that the
files were taken in the order of their names, or that a number in a name was not taken for the
question number. It does not mention every such file, so look at the list itself: it shows which file
each question has. One thing is always said, at the end of that line, unless another sentence of the
line already explains the file: which files were given their
question only by a number that the name neither begins with nor has after "Question" or "Q" - for
example "Persona 5.txt was taken for Question 5 because of the number in its name.", or, for several
files, "Bleach 08.txt, Naruto 07.txt were each taken for the question whose number is in its name."
(A set named `Anime Quiz 01.txt` ... `Anime Quiz 15.txt` gets this sentence too; it is then only a
reminder to look at the list.) Importing a few files only replaces the questions they are named for, and a file
that is already in the list is read again where it stands (in every row that holds it), whatever its
name says - unless another of the chosen files is named for the question where it stands. Choosing
fifteen or more replaces the whole list; a question none of them is for is then left empty. Rows can
be moved up and down, replaced and removed.

**Start The Show** can be clicked once every question has a usable file. At that moment the files are
read once more, so a file that was corrected after the import is played as it is now; if a file has
become unusable, the show does not start and the row says why.

Before the show starts the program asks once (**Yes** / **No**, No is under Enter) when there is
something the host should know:

- "The file of Question 7 could not be read again. The copy imported earlier will be used." - the
  file has been deleted or cannot be opened at that moment, so the question is played as it was
  imported.
- "Questions 5 and 6 are the same question." - two rows hold the same file, or two files with the
  same question text and the same four choices (capitals, extra blanks, line breaks and the order of
  the choices make no difference). The list already shows this before the click: two different
  files with the same question are both marked **Ready - check**, and the remarks name them.

The question ends with "Start the show anyway?". Yes starts the show; No leaves the page as it is.

The page shows only each file's name, its topic and whether it can be used - never the question or
its answer - so the list can be on screen while people are in the room.

### Question file format

Nine lines of plain text, as Notepad saves them (any of its encodings):

| Line | Content |
|------|---------|
| 1 | The topic (shown on the topics list and above the question) |
| 2-4 | The question, on up to three lines. Leave the lines you do not need empty. |
| 5-8 | The four choices A, B, C and D. The program adds the letters. When all four already begin with their own letter, written as `A: ...`, `B. ...`, `C) ...` or `D - ...`, they are shown as they are written. |
| 9 | The correct answer: the text of the correct choice as it stands on its line, or just its letter (A, B, C or D) |

Anything after line 9 is ignored, so the files of the original program (which had four more lines)
can be used as they are. Each of the lines 1 to 8 can have 1,000 characters at most - far more than
either screen can show - and line 9 can have 1,040, so that `Answer: ` or a letter fits in front of
the longest choice. Example:

```text
Anime Basics
What is the Japanese word for comics
that are read from right to left?

Manga
Anime
Cosplay
Karaoke
Manga
```

Line 9 is read the way people write it: `B`, `b.`, `(B)`, `Choice B`, `Answer: B`, `Kyoto`,
`Answer: Kyoto`, `"Kyoto"`, `B: Kyoto`; a full-width letter, as a Japanese keyboard types it, is
read like the plain one. A sign that belongs to the answer stays with it: with the choices 5 and -5,
`Answer -5` means -5. After a word such as `Answer`, a dash directly before a number is always read
as part of the number, so with the choices 5, 10, 15 and 20 write `Answer: 5` or `Answer - 5`;
`Answer -5` is refused there. The same holds after a letter: `A -5` (letter, blank, dash directly
before the number) is the text "A -5" with a minus sign, not choice A with the text 5. For that,
write `A - 5`, `A: 5` or `A-5`.

Line 9 is also refused when it does not say which choice is meant:

- a text that is none of the choices, or a letter with the text of another choice (`A: Kyoto` when
  Kyoto is choice B);
- a single letter that is also the full text of another choice (`B` when line 5, choice A, reads `B`,
  `A: B` or `(A) B`);
- a single letter that can mean two choices, because the choices carry letters in another order than
  their places: with `B: Naruto`, `A: Bleach`, `C: Akira`, `D: Monster` - or `Naruto (B)`,
  `Bleach (A)` and so on - is `B` the second choice, or the one lettered B? Put the lines in order,
  or copy the whole line of the correct choice to line 9.

Click the row of the file to read what is wrong with line 9; the answer is not given away.

A file that cannot be used is listed with the reason (too few lines, a blank choice, an answer that
is not one of the four choices, a line that is too long, a Word document instead of a text file, and
so on). Long texts are made smaller to fit both screens, and Japanese or Chinese text is broken
between its characters. A text that is too long even at the smallest size is cut short, ending in
three dots: on the Player Screen, or only on the host's own pages, which give the topic and each line
of the question a single row where the Player Screen may use several. How much the host's pages hold
depends a little on the size of the window, so a text near their limit is named as well. The file is
then marked **Ready - check** and its row says which text and which screen, so that it can be
shortened before the show. Keep questions to three short lines for the audience's sake.

Japanese, accented letters and symbols can be used freely. Emoji are shown in one colour, like the
rest of the text. A file with a character that this computer has no font for is marked
**Ready - check**: the Player Screen would show an empty box in its place.

`Sample Questions` holds fifteen ready-made files for trying the program out.

## The game, as the program plays it

- Fifteen questions. Level 1: questions 1-5, 15 seconds each. Level 2: questions 6-10, 30 seconds.
  Level 3: questions 11-14, 45 seconds. Level 4: question 15, 45 seconds.
- Money tree: ¥100, 200, 300, 500, **1,000**, 1,500, 2,500, 4,000, 6,000, 10,000, 20,000, 50,000,
  100,000, 250,000, **1,000,000**.
- A wrong answer, or running out of time when the player cannot pass, puts the player out, takes the
  highest amount off the money tree, and brings the next player in for the next question.
- Lifelines: **Pass** (each player, questions 1-10; the next player in line must answer the question
  and gets its full time; a player whose clock runs out must use the Pass if they can - it cannot be
  used by a player who was handed the question, after another lifeline on the same question, or
  when only one player is left), **Ask a Friend**, **Trust the Computer** and **Double Dip** (once
  per game, from question 6; Trust the Computer not on question 15), **Ask the Audience** (once per
  game, from question 11; the host types in the show of hands - whole numbers up to 9999, also in
  full-width digits; other keys and a fifth digit are not taken, pasted text that is not such a
  number is refused with a message, no votes at all take a second click on OK, and
  **Correct Votes...** lets a typing mistake be put right until the clock is restarted).
- Before question 15, if at least two players are still in the game, the player in the Hot Seat is
  offered the **Second Chance**: play for ¥1,000,000 (¥2,000,000 if the million is still on the tree)
  with no lifelines, instead of the normal amount with the lifelines that are left.
- Once ¥1,000 has been won, the game never ends with less than ¥1,000.
- Three breaks: after question 5, on question 10 before its answer is revealed, and after question 14.

### Where the written rules leave a choice

The 2026 rules text is unclear or contradicts itself in a few places. The program reads them like
this (the original program was the tie-breaker wherever it settles the point):

- The text still carries pieces of a twelve-question version. "The 12th question" is read as the
  15th; "Trust the Computer cannot be used on Question 12" as "not on question 15"; and the Pass is
  good for questions 1-10, as its heading says (the sentence that it expires after question 7 is
  treated as a leftover).
- The safe amount: the rules speak of "the second question"; the program pays ¥1,000 from the moment
  the ¥1,000 level has been won, as the original program does.
- With some players out, question *q* is played for the amount *q* minus the number of players out
  (every knockout takes the highest amount off the tree).
- A player who is handed a question by a Pass has to answer it: no Pass and no Double Dip for that
  player on that question.
- After Ask a Friend, Double Dip or Trust the Computer, no other lifeline can be used on that
  question. After Ask the Audience the player must answer; Ask a Friend and Double Dip are still
  possible, Trust the Computer is not.
- Ask a Friend, Double Dip and Ask the Audience stop the clock. It restarts at the next 15-second
  mark above the time that was left, never above the question's own limit (34 seconds left become
  45, 24 become 30). After a Pass the next player gets the question's full time.
- Double Dip: the first answer is given with the clock stopped. If it is wrong, that choice is taken
  away, the clock restarts and one more answer is allowed.
- Trust the Computer locks in one of the four choices at random, as the original program does.
- The Second Chance is offered while at least two players are left. Its amount is settled when it is
  taken.
- The host can move a locked answer to another choice before it is revealed, to undo a mis-click -
  except when the computer locked it.
- The player's word stops the clock; the host's click only tells the program, a moment later. An
  answer that was given before the clock ran out can therefore still be clicked after it has, until
  the Pass is used or the time-out is revealed. The host, who heard the answer, decides whether it
  came in time. The original program works the same way: its choices stay live at 0.

## Sounds

The 82 sounds of the original program are built in. To replace one without rebuilding, put a WAV file
with the same name into a folder called `Sounds` next to the program (for a copy installed from the MSIX package: into
`%LOCALAPPDATA%\Otaku Millionaire Hot Seat\Sounds`; **Help > How To Run The Show** names the
folder). The file must be a plain
(uncompressed, PCM) WAV file. Any other file there - a compressed WAV file such as ADPCM, an MP3 that
was given the name `.wav`, an empty or cut-off file, a file that cannot be opened - is passed over
and the built-in sound plays. **Sound > Mute** silences the program; **Stop Sound** stops what is
playing.

When something is wrong with the sounds, the Welcome page says so in yellow in the last line of the
bar at the bottom, before the show: that this copy of the program has no sounds and the show will
run silently (the build with `/p:EmbedAudio=false` always says this), that some of the show's sounds
are missing, or which files in the `Sounds` folder cannot be played. It is checked again each time
the window comes to the front, so a file that was put right shows at once.

Everything else that computer plays comes out of the same loudspeakers. Before a show, keep Windows'
own sounds out of them: in **Settings > System > Sound > More sound settings**, on the **Sounds** tab,
choose the sound scheme **No Sounds**, and turn on **Do not disturb** under
**Settings > System > Notifications**. In Windows 10 the sound scheme is under
**Settings > System > Sound > Sound Control Panel**, and Do not disturb is called Focus assist, under
**Settings > System > Focus assist**.

The program itself avoids the Windows warning tone where it can: a click on the host's window or the
Player Screen while the vote entry or a question is open in front of it brings that window to the
front, silently, and a key that has no use where it is typed (a 25th character of a name, a fifth
digit of a vote, Alt with a letter no menu has) is dropped without a sound. Its messages are
ordinary Windows message boxes, and text pasted into a full name box is left to Windows; with the
sound scheme **No Sounds** those are silent too.

To check the built-in sounds without opening the game:

```powershell
& ".\Otaku Millionaire Hot Seat\bin\CSharp\Release\Otaku Millionaire Hot Seat.exe" --soundcheck "$env:TEMP\omhs-sounds.txt" | Out-Null; $LASTEXITCODE
```

The report is written to the file that is named, and the number that is printed is the program's
exit code: 0 when every sound is there, 1 when sounds are missing or a file in the `Sounds` folder
cannot be used, and 2 when no report could be written. The report lists the files in the `Sounds`
folder that are not used, each with the reason (for example "it is not a WAV file, or it is empty or
cut off"). (`| Out-Null` makes PowerShell wait until the program has ended; without it there is no exit
code to show.)

## If something goes wrong

The program keeps running if a screen update fails, tells the host once, and writes the details to
`%LOCALAPPDATA%\Otaku Millionaire Hot Seat\Problems.log`. A fault in measuring or drawing a single
text is only written to that file, once for each kind of fault and without a message, and the text is
shown as well as it can be. The same goes for a sound that is missing or cannot be played, and for a
show or a result that could not be written down. Each different problem is written to the file once
in a run of the program, with the time it first happened, however often it comes back. When the file
grows past 512 KB it is renamed `Problems.old.log` (in place of an older file of that name) and a new
`Problems.log` is started. Only one copy of the program runs at a time; starting it again brings the
host's window of the running copy to the front and hands it any question files the new start was
given (they are not taken while a show is running there or its result is still on screen: choose
**File > New Game...** there first).

## Tests

`Otaku Millionaire Hot Seat.Tests` is a small console program that checks the rules, the order of the
show, the reading and sorting of question files and the handling of sound files (271 tests; none
opens a window or plays a sound):

```powershell
msbuild "Otaku Millionaire Hot Seat.Tests\Otaku Millionaire Hot Seat.Tests.csproj"
```

```powershell
& ".\Otaku Millionaire Hot Seat.Tests\bin\Debug\Otaku Millionaire Hot Seat.Tests.exe"
```

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by
[SignPath Foundation](https://signpath.org/).

Signing is being set up: the releases published so far are not signed yet. Once it is in place,
only installers that GitHub Actions built from this repository are signed, and each signing request
is approved by hand.

Team roles:

- Committers and reviewers: [Jacob Flax](https://github.com/flaxj)
- Approvers: [Jacob Flax](https://github.com/flaxj)

Privacy: this program will not transfer any information to other networked systems unless
specifically requested by the user or the person installing or operating it.

## What is where

| Folder or file | Content |
|----------------|---------|
| `Otaku Millionaire Hot Seat\Game` | The rules: players, money tree, clock, lifelines, question files |
| `Otaku Millionaire Hot Seat\Show` | The order of the show: what the main button does next, what both screens show, which sound plays |
| `Otaku Millionaire Hot Seat\Audio` | Sound names and playback |
| `Otaku Millionaire Hot Seat\UI` | The host's window and its pages, and the Player Screen |
| `Otaku Millionaire Hot Seat\Resources` | Pictures and sounds (those of the original program) |
| `Otaku Millionaire Hot Seat.Tests` | The tests |
| `Sample Questions` | Fifteen example question files |
| `OMHS Setup File.iss` | The Inno Setup script for the installer |
| `Package` | The MSIX package: its description, its pictures and the script that packs it |
| `.github\workflows\release.yml` | The build on GitHub that makes the releases |
