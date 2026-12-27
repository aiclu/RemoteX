@echo off
call "%~dp0..\scripts\cargo-msvc.cmd" test --manifest-path "%~dp0Cargo.toml"
exit /b %errorlevel%
