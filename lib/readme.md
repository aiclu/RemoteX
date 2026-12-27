## Remote Desktop interop assemblies

[Ui.csproj](../Ui/Ui.csproj) references the checked-in `MSTSCLib.dll` and
`AxMSTSCLib.dll` directly. A normal build uses these files as they are.

For a deliberate interop update, [BuildAxMSTSCLib.ps1](BuildAxMSTSCLib.ps1)
uses `aximp.exe`, `ildasm.exe` and `ilasm.exe` to generate candidate assemblies
from the installed Windows Remote Desktop control and patch the `SendKeys`
array parameters. Run it from a clean working directory. It recreates the
`AxMSTSCLibOutput/x86` and `AxMSTSCLibOutput/x64` subdirectories there.
Review the generated pair and test RDP input before replacing either DLL.
