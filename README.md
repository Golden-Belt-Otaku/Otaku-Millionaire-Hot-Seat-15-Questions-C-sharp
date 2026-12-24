# Otaku Millionaire Hot Seat

The control program for the Otaku Millionaire Hot Seat quiz show: six contestants, fifteen questions,
a clock on every question. Written in **C#** with **Windows Forms** for **.NET Framework 4.8.1**,
following the 2026 rules, and modelled on the original Visual Basic program (its screens, its order of
events, its pictures and its sounds).

The host runs the show in one window. The players and the audience watch a second window, the
**Player Screen**, which normally goes on a projector or TV.

## What you need

- Windows 10 or 11 with .NET Framework 4.8.1 (part of Windows 11 from version 22H2).
- To build: Visual Studio with the **.NET desktop development** workload and the
  **.NET Framework 4.8.1 targeting pack**. No NuGet packages are used.

## Build and run

Open `Otaku Millionaire Hot Seat.slnx` in Visual Studio, choose **Release** and build. Or, from a
Developer PowerShell in this folder:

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

## Running a show

1. **Import the fifteen question files** on the Welcome page (see below).
2. Type the six players' names in line order if you like. Player 1 starts in the Hot Seat. Empty
   names become "Player 1" to "Player 6".
3. Click **Start The Show**. With a second display connected, the Player Screen opens there, full
   screen. With one display it opens as a normal window behind the host's window; the
   **Player Screen** menu shows or hides it, switches full screen (F11) and moves it to the next
   display. On the Player Screen itself, F11 or a double click switches full screen and Esc leaves
   it. Its close box only hides it, so it cannot be lost during a show; it never takes the keyboard
   away from the host's window.
4. The large button always carries out the next step and its caption says what that step is. The bar
   at the bottom explains the step and shows who is in the Hot Seat, who is waiting and who is out.
5. During a question, click the choice the player gives as their final answer, or the picture of the
   lifeline they ask for. As soon as an answer is locked in, the host's page says whether it is
   right and, if it is wrong, marks the correct choice (except for a wrong first Double Dip answer:
   the player still has a second one); **Reveal Answer** shows it to the players. The host's screen
   does not show the correct answer before an answer is locked in. An answer or a lifeline the
   player called before the clock ran out can still be clicked after it has - until the time-out is
   revealed or the Pass is used, and on question 10 a lifeline only until the break. After such an
   Ask a Friend, Double Dip or Ask the Audience the clock restarts at 15 seconds.
6. Instead of clicking the large button you can press **Enter** or the **space bar**: the keyboard
   stays on that button for the whole show. A double click, or a key that is held down, counts once.
   The last page is the exception: **End Game** closes the program, so it takes a click (or the Tab
   key and then Enter) - one Enter too many cannot take the winnings off the screen.

**Help > How To Run The Show** in the program has the same steps in more detail.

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
or `01 - Naruto.txt`, `02 - Bleach.txt` and so on. A number after the word "Question" or "Q" comes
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
each question has. Importing a few files only replaces the questions they are named for, and a file
that is already in the list is read again where it stands (in every row that holds it), whatever its
name says - unless another of the chosen files is named for the question where it stands. Choosing
fifteen or more replaces the whole list; a question none of them is for is then left empty. Rows can
be moved up and down, replaced and removed.

**Start The Show** can be clicked once every question has a usable file. At that moment the files are
read once more, so a file that was corrected after the import is played as it is now; if a file has
become unusable, the show does not start and the row says why. (A file that has been deleted or
cannot be opened at that moment is played as it was imported.)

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
`Answer -5` is refused there.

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
this (the original Visual Basic program was the tie-breaker wherever it settles the point):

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
with the same name into a folder called `Sounds` next to the program (a file there that is not a
real WAV file is ignored and the built-in sound plays). **Sound > Mute** silences the program;
**Stop Sound** stops what is playing.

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
exit code: 0 when every sound is there, 1 when sounds are missing, and 2 when no report could be
written. (`| Out-Null` makes PowerShell wait until the program has ended; without it there is no exit
code to show.)

## If something goes wrong

The program keeps running if a screen update fails, tells the host once, and writes the details to
`%LOCALAPPDATA%\Otaku Millionaire Hot Seat\Problems.log`. A fault in measuring or drawing a single
text is only written to that file, once for each kind of fault and without a message, and the text is
shown as well as it can be. Only one copy of the program runs at a time; starting it again brings the
host's window of the running copy to the front and hands it any question files the new start was
given (they are not taken while a show is running there or its result is still on screen: choose
**File > New Game...** there first).

## Tests

`Otaku Millionaire Hot Seat.Tests` is a small console program that checks the rules, the order of the
show, the reading and sorting of question files and the handling of sound files:

```powershell
msbuild "Otaku Millionaire Hot Seat.Tests\Otaku Millionaire Hot Seat.Tests.csproj"
```

```powershell
& ".\Otaku Millionaire Hot Seat.Tests\bin\Debug\Otaku Millionaire Hot Seat.Tests.exe"
```

## What is where

| Folder or file | Content |
|----------------|---------|
| `Otaku Millionaire Hot Seat\Game` | The rules: players, money tree, clock, lifelines, question files |
| `Otaku Millionaire Hot Seat\Show` | The order of the show: what the main button does next, what both screens show, which sound plays |
| `Otaku Millionaire Hot Seat\Audio` | Sound names and playback |
| `Otaku Millionaire Hot Seat\UI` | The host's window and its pages, and the Player Screen |
| `Otaku Millionaire Hot Seat\Resources` | Pictures and sounds (shared with the original program) |
| `Otaku Millionaire Hot Seat\*.vb`, `.vbproj`, `My Project` | The original Visual Basic program, kept as the reference. It is not part of the C# build. |
| `Otaku Millionaire Hot Seat.Tests` | The tests |
| `Sample Questions` | Fifteen example question files |
