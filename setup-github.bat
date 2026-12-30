@echo off
setlocal EnableExtensions

echo ============================================================
echo   KuroKaze - GitHub Setup Helper
echo ============================================================
echo.

where git >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Git is not installed or not in PATH.
    echo Download it from: https://git-scm.com/download/win
    pause
    exit /b 1
)

cd /d "%~dp0"

if not exist ".git" (
    echo [1/4] Initializing Git repository (branch: main)...
    git init -b main
    if errorlevel 1 (
        echo Failed to initialize repository.
        pause
        exit /b 1
    )
) else (
    echo [1/4] Git repository already initialized.
)

:: Ensure git user identity is set
for /f "delims=" %%A in ('git config user.name 2^>nul') do set "GITNAME=%%A"
for /f "delims=" %%A in ('git config user.email 2^>nul') do set "GITEMAIL=%%A"

if "%GITNAME%"=="" (
    set /p "GITNAME=Enter your Git user.name: "
    git config user.name "%GITNAME%"
)
if "%GITEMAIL%"=="" (
    set /p "GITEMAIL=Enter your Git user.email: "
    git config user.email "%GITEMAIL%"
)

echo.
echo [2/4] Staging project files (proprietary DLLs/EXEs are excluded by .gitignore)...
git add .
echo.
git status -s
echo.

set /p "DO_COMMIT=Create commit now? [Y/N]: "
if /I "%DO_COMMIT%"=="Y" (
    set "COMMITMSG=Initial commit: KuroKaze thermal HUD, local service, and offline installer"
    git commit -m "%COMMITMSG%"
)

echo.
echo [3/4] Optional GitHub remote setup
echo Create an empty repository on https://github.com/new (do NOT add README/LICENSE).
set /p "REPO_URL=Paste GitHub repo URL (or press Enter to skip): "

if not "%REPO_URL%"=="" (
    git remote remove origin >nul 2>&1
    git remote add origin "%REPO_URL%"
    echo.
    echo [4/4] Pushing branch main to origin...
    git push -u origin main
    if errorlevel 1 (
        echo.
        echo Push failed. Check your repository URL and GitHub sign-in (Personal Access Token or Git Credential Manager).
    ) else (
        echo.
        echo Success! Your project is now live on GitHub.
    )
) else (
    echo Skipped push. Later, run:
    echo   git remote add origin https://github.com/YOUR_USER/YOUR_REPO.git
    echo   git push -u origin main
)

echo.
pause
