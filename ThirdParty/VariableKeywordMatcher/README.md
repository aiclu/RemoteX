# VariableKeywordMatcher

RemoteX uses a trimmed copy of [VShawn/VariableKeywordMatcher at e3676a8f](https://github.com/VShawn/VariableKeywordMatcher/tree/e3676a8fa7f1038ad8c3e3d2d7e05b54671e6e82)
under the [MIT license](LICENSE). The original import used Git subtree.
Review upstream changes against this snapshot before copying them into the
current source and test directories.

## Integration

[Ui.csproj](../../Ui/Ui.csproj) references [the combined library](src/RemoteX.VariableKeywordMatcher.csproj).
[KeywordMatchService](../../Ui/Service/KeywordMatchService.cs) uses
`VariableKeywordMatcherIn1.Builder` for direct, initials, discrete, Chinese
pinyin and pinyin initials matching. Keep the assembly name
`VariableKeywordMatcher`, namespaces and provider names stable. RemoteX saves
provider names in user settings.

The library includes code from [kmp-algorithm](https://github.com/rvhuang/kmp-algorithm)
and references the [ToolGood pinyin packages](https://github.com/toolgood/ToolGood.Words.Pinyin).

## Tests

Run both suites from the RemoteX repository root on Windows.

```powershell
dotnet test ThirdParty/VariableKeywordMatcher/tests/VariableKeywordMatcherTests.csproj -c Debug
dotnet test Tests/Tests.csproj -c Debug
```

The [upstream suite](tests/VariableKeywordMatcherTests.csproj) aliases
`Builder` to the same combined builder used by RemoteX. The Japanese tests
exercise plugin discovery using [a test-only Romaji provider](tests/Romaji/VariableKeywordMatcher.Provider.JapaneseRomaji.csproj).
Only that suite needs [Kawazu](https://github.com/Cutano/Kawazu),
[NMeCab](https://github.com/komutan/NMeCab) and its dictionary.

The [RemoteX integration tests](../../Tests/Service/KeywordMatchServiceTests.cs)
check the five built-in provider names and the highlighted characters in
search results using the application dependencies.
