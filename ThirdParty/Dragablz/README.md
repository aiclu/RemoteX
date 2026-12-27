# Dragablz in RemoteX

RemoteX builds this WPF tab control from source for .NET 10. It comes from
[1Remote/Dragablz at b2b5f4b](https://github.com/1Remote/Dragablz/tree/b2b5f4b346809b324abc23d8ae73c3c7e7c90997),
a fork of [ButchersBoy/Dragablz](https://github.com/ButchersBoy/Dragablz).
See the [MIT license](LICENSE) for attribution and redistribution terms.

## Integration

[Ui.csproj](../../Ui/Ui.csproj) references [Dragablz.csproj](Dragablz/Dragablz.csproj)
directly. Keep the assembly name, WPF XML namespaces and theme dictionaries
stable when updating the fork. RemoteX uses them in the session window and
the Fluent preview tool.

[TabWindowView.xaml](../../Ui/View/Host/TabWindowView.xaml) sets
`InterTabController.ReentryGrace` to 40 DIPs. When dragging a tab between
windows, [TabablzControl](Dragablz/TabablzControl.cs) ignores hidden tab
strips and converts this margin to screen pixels at the destination's DPI.
Preserve these changes when merging upstream code.

## Verification

Run both suites from the RemoteX repository root on Windows.

```powershell
dotnet test ThirdParty/Dragablz/Dragablz.Test/Dragablz.Test.csproj -c Debug
dotnet test Tests/Tests.csproj -c Debug
```

The NUnit suite covers collection and layout helpers. RemoteX's MSTest
suite covers the session header and window ownership during tab transfers.
For interactive checks, drag a tab out, dock it into another visible window
across monitors with different scaling, then close the last tab.
