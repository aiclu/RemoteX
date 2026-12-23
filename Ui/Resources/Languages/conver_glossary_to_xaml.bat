@echo off
dotnet build "%~dp0..\..\Ui.csproj" -c Debug -t:GenerateLanguageResources
