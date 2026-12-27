@echo off
call "%~dp0..\scripts\cargo-msvc.cmd" build --manifest-path "%~dp0Cargo.toml"
exit /b %errorlevel%
