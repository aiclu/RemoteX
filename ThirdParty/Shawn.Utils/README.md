# Shawn.Utils

RemoteX originally tracked [VShawn/Shawn.Utils at 74797542](https://github.com/VShawn/Shawn.Utils/tree/7479754245a1c6549b2740594c16c47a9f6692fa)
as a Git submodule. Commit `9b3e270b` brought the source into this repository.
Use [RemoteX.sln](../../RemoteX.sln) for all three projects.

| Project | Role |
| --- | --- |
| [Shawn.Utils](Shawn.Utils/Shawn.Utils.csproj) | Shared .NET helpers for logging, HTTP, version comparison and property notifications |
| [Shawn.Utils.Wpf](Shawn.Utils.Wpf/Shawn.Utils.Wpf.csproj) | WPF controls, color picker, image helpers, window utilities and commands |
| [Shawn.Utils.WpfResources](Shawn.Utils.WpfResources/Shawn.Utils.WpfResources.csproj) | Converters, attached properties, base windows and theme dictionaries |

## Local changes to preserve

Keep the assembly names and WPF resource paths stable. [App.xaml](../../Ui/App.xaml)
and the [preview tool](../../tools/FluentPreview/Program.cs) load dictionaries
using pack URIs. The editor uses the `ColorPickerWPF` namespace and its
embedded `colorpicker1.png`.

- Only the focused search box writes the shared caret position. Visual tree
  traversal also handles text content such as highlighted runs.
- Cancelling a close resets the window's closing flag. Window chrome attaches
  its hook only when a presentation source is available.
- Shared styles distinguish default and accent buttons and use a 6 DIP
  corner radius. HTTP requests carry the RemoteX user agent.
- [RemoteX](../../Ui/Utils/SetSelfStartingHelper.cs) owns startup registration.
  The WPF library retains its empty legacy type for compatibility.
- The WPF library loads XAML language dictionaries generated from the
  [translation CSVs](../../Ui/Resources/Languages/readme.md). RemoteX handles
  its own JSON serialization. The editor uses the built-in WPF image helpers
  and [icon picker](../../Ui/View/Editor/IconPopupDialogView.xaml).
- File transfer icons for remote items use Windows Shell file attributes.
  The lookup needs no temporary files. Keep taskbar flashing for RDP and
  the horizontal slide and fade animations used by the launcher.

## Verification

Follow the [Debug build instructions](../../DEVELOP.md#manual) from the repository
root and run `dotnet test Tests/Tests.csproj -c Debug`. The
[integration tests](../../Tests/ViewModel/ShawnUtilsIntegrationTests.cs) load the
compiled theme and color picker and exercise window initialization without a handle.
The main suite also covers search caret synchronization, highlighted text,
cancelled window closing and version comparison.
