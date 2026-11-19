@echo off
setlocal
cd /d "%~dp0"
call mvn package
if errorlevel 1 (
    pause
    exit /b 1
)
if defined JAVA_HOME (
    "%JAVA_HOME%\bin\java.exe" -jar target\lab5-kotlin-1.0-jar-with-dependencies.jar
) else (
    java -jar target\lab5-kotlin-1.0-jar-with-dependencies.jar
)
if errorlevel 1 pause
