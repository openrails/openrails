@ECHO OFF
REM Script must be run from Locales directory.
REM Same result as Update-DLL.bat, but much faster with the .NET 6 GNU.Gettext.Msgfmt:
REM it compiles all Locales\<module>\<locale>.po files in a single run (--update-dir),
REM in parallel, instead of starting the tool once per .po file.

PUSHD ..\3rdPartyLibs
.\GNU.Gettext.Msgfmt.exe --update-dir=..\Locales -d ..\..\Program -L ..\..\Program
POPD
IF "%~1"=="" PAUSE
