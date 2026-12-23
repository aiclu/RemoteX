# RemoteX language resources

## 编辑翻译

只需维护 `glossary/*.csv`。新增文案时先在 `en-us.csv` 中定义英文键和值，再填写其他语言。语言缺少某个键或译文为空时，构建会使用英文值，不会改写 CSV。

- 文件使用 UTF-8，分号分隔。包含分号、双引号或换行的字段用双引号包围，内部双引号写两次。保留 `{0}` 等格式占位符。
- 新增语言时复制英文表，以小写语言代码命名，例如 `cs-cz.csv`。依次修改前四行的 `key`、`language_code-ISO`、`language_code-google` 和 `language_name`。第一项应与文件名一致，比较时忽略大小写。
- 重复键、无效 CSV、元数据不完整或缺少英文回退值会导致构建失败。

在仓库根目录运行 `dotnet build Ui/Ui.csproj -c Debug`。MSBuild 在 WPF 编译前自动生成字典与 `LanguagesList.g.cs`，中间文件位于 `Ui/obj/Debug/<目标框架>/Languages/`。指定运行时标识时，路径还包含对应子目录。无需提交生成文件。原有 `conver_glossary_to_xaml.bat` 仅调用生成目标。

生成步骤无需 Python 和网络。可选的 `glossary_maker.py` 会将缺失译文的英文文案发送给 Google 翻译，并更新 CSV 和本地缓存。如需使用，在当前目录手动安装 `requirements.txt` 中的依赖并运行脚本，提交前检查译文。

## Editing translations

Edit only `glossary/*.csv`. Add new keys to `en-us.csv` first. Missing or empty translations fall back to English during the build. Use UTF-8 and a semicolon delimiter. Quote fields containing semicolons, quotes or line breaks and double any embedded quotes. Preserve placeholders such as `{0}`.

To add a language, copy the English file to a lowercase name such as `cs-cz.csv`. Update the first four rows in order (`key`, `language_code-ISO`, `language_code-google`, `language_name`). The key must match the file stem, ignoring case.

Run `dotnet build Ui/Ui.csproj -c Debug` from the repository root. MSBuild generates the dictionaries and language list under `Ui/obj` before WPF compilation. The generator runs offline and leaves the CSV files unchanged. The optional Python helper sends missing English strings to Google Translate and writes translations to CSV and a local cache. Review the results before committing.
