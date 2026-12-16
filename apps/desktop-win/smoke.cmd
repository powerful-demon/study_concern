@echo off
rem Headless smoke test: five nav pages + learn list + level reader + lab + W5 judge selftest, then exit.
rem Expect "SMOKE PASS" in run.log. Set HONGJI_NOPAUSE=1 to skip the final pause (scripts).
setlocal
cd /d "%~dp0"
set "PUB=%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
set "EXE=%PUB%\HongJiInn.Desktop.exe"
set "LOGDIR=%LOCALAPPDATA%\HongJiInn\logs"

if not exist "%EXE%" (
  echo [x] not built yet. Run build.cmd first.
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

set "HONGJI_SMOKE=1"
if exist "%LOGDIR%\run.log" del /q "%LOGDIR%\run.log"
if exist "%LOGDIR%\startup.log" del /q "%LOGDIR%\startup.log"
if exist "%PUB%\out\run.log" del /q "%PUB%\out\run.log"
if exist "%PUB%\out\startup.log" del /q "%PUB%\out\startup.log"

echo Running smoke test...
start "" /wait "%EXE%"

rem The app writes to LOCALAPPDATA, but falls back to <publish>\out when that is not writable.
rem Pick whichever log actually contains SMOKE PASS; otherwise show one for diagnosis.
set "PASS=0"
set "RUNLOG="
if exist "%LOGDIR%\run.log" findstr /c:"SMOKE PASS" "%LOGDIR%\run.log" >nul 2>&1 && set "RUNLOG=%LOGDIR%\run.log"
if not defined RUNLOG if exist "%PUB%\out\run.log" findstr /c:"SMOKE PASS" "%PUB%\out\run.log" >nul 2>&1 && set "RUNLOG=%PUB%\out\run.log"
if defined RUNLOG set "PASS=1"
if not defined RUNLOG if exist "%LOGDIR%\run.log" set "RUNLOG=%LOGDIR%\run.log"
if not defined RUNLOG if exist "%PUB%\out\run.log" set "RUNLOG=%PUB%\out\run.log"

echo.
if defined RUNLOG (
  type "%RUNLOG%"
) else (
  echo [x] no run.log
)
echo.

if "%PASS%"=="0" (
  echo [x] smoke test did not pass
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

rem W5: judge checks must have written their log lines (SMOKE PASS already implies zero failed checks).
findstr /c:"smoke judge-env" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] judge environment log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke judge-selftest" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] judge selftest log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke judge-result passed" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] judge result page log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke judge-result failed" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] failed judge result page log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

rem W9/W13/W14: 60 problems (C 30 + Python 15 + JavaScript 15; original 48 + adapted 12), 5 cases and 4 hints each.
findstr /c:"problems-page count=60 original=48 adapted=12" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] 60-problem library log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"hints4=True origin=True" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] problem hints / adapted source check missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem W9: judge self-test must cover all 30 C reference solutions and all 30 wrong solutions with 0 misjudged.
findstr /c:"judge-selftest total=30 ref=30 wrong=30 misjudged=0" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] 30-problem judge self-test log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem W13: Python judge self-test (15 ref + 15 wrong, 0 misjudged) and 15 runnable level examples.
findstr /c:"python-selftest total=15 ref=15 wrong=15 misjudged=0" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] python judge self-test log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"python-levels total=15 passed=15" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] python level examples log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem W14: JavaScript judge self-test (15 ref + 15 wrong, 0 misjudged) and 15 runnable level examples.
findstr /c:"js-selftest total=15 ref=15 wrong=15 misjudged=0" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] javascript judge self-test log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"node-levels total=15 passed=15" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] javascript level examples log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.11: language variants (C / Python / JavaScript) are stored in problem_variant and judged for real.
findstr /c:"variant-selftest total=3 ref=3 wrong=3 misjudged=0" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] language variant self-test log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

rem v0.8: 60 long-course chapters (C/Python/JavaScript x 20), each demo really runs.
findstr /c:"course-levels total=60 passed=60 failed=0 c=20 py=20 js=20" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] long-course demo self-test log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.12: in-app knowledge base synced to fstudy (16 manuals + app handbook = 17 books / 324 chapters).
findstr /c:"smoke kb books=17 chapters=324" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] knowledge base book/chapter count log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"collapsed=True" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] knowledge base section collapse log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.9/v0.12: 13 fstudy directions as reading levels (256), 16 chapters / 316 levels total.
findstr /c:"smoke reading-level id=v9.html.01" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] reading-level log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.12: new reading directions (C++ / Python spider / algorithm / C algorithm) have lead, keywords and quizzes.
findstr /c:"smoke reading-level-new id=v9.cpp.01" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] new reading-level log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke reading-new-quiz quiz=3" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] new reading quiz / keyword log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.11: reading levels have a lead, keywords and 3 self-check questions (distinct from the KB reader).
findstr /c:"smoke reading-quiz quiz=3" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] reading quiz / keyword log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.11: chapter guide page (keywords + primer + route + pitfalls).
findstr /c:"smoke chapter-guide chapter=c" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] chapter guide log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke chapter-guide-new chapter=v9.algo-c levels=20" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] new chapter guide log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.11: same problem can switch compiler; lab can switch language and load starter.
findstr /c:"smoke problem-multilang-ok" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] problem multi-language log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke lab-lang-switch-ok from=python to=c" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] lab language switch log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
rem v0.11.3: C run in the lab must succeed via local gcc when Docker daemon is not running.
findstr /c:"smoke lab-c-run-ok" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] lab C run log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"learn-page 16" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] 16-chapter learn page log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"course-page blocks=" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] long-course reader render log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"images=2/2 failed=0" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] long-course comic/diagram load log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

rem W10: problem list grouped by topic, 4-level hints unlock, recent-wrong entry clickable.
findstr /c:"grouped=True" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] problem topic grouping log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke problem-hints hints=4 revealed=4" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] 4-level hint unlock log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"origin=ok" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] adapted problem origin link log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"wrong-list nonempty=1 clickable=" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] recent-wrong entry log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

rem W12: settings page must export Markdown and keep the local stats switch readable.
findstr /c:"profile-smoke export=ok" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] markdown export log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"stats-toggle=True" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] stats toggle log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

echo [ok] SMOKE PASS
if not defined HONGJI_NOPAUSE pause
exit /b 0
