@echo off
rem Copyright (c) 2026 LEHA. Licensed under the MIT License.
set DIRNAME=%~dp0
if exist "%DIRNAME%gradle\wrapper\gradle-wrapper.jar" (
    java -Xmx64m -Xms64m -classpath "%DIRNAME%gradle\wrapper\gradle-wrapper.jar" org.gradle.wrapper.GradleWrapperMain %*
    exit /b %ERRORLEVEL%
)
where gradle >nul 2>nul
if %ERRORLEVEL%==0 (
    gradle %*
    exit /b %ERRORLEVEL%
)
echo Gradle wrapper JAR not present and 'gradle' is not on PATH. Run 'gradle wrapper' or use GitHub Actions.
exit /b 1
