# Color Dump

A small Visual Studio extension that writes the editor colours of the running theme to a CSV file. It is
how the Visual Basic colours of the converter's editors (the `vb: ` rows of the colour dictionaries) were
taken from Visual Studio itself, since they are not stored in any file you can read.

It is not part of `CSharpToVB.sln` on purpose: it targets .NET Framework 4.7.2 and needs the
"Visual Studio extension development" workload, which the converter does not.

## Build

```powershell
powershell -File Tools\ColorDump\build.ps1
```

The result is `Tools\ColorDump\bin\ColorDump.vsix`. Double-click it to install (Visual Studio must be closed),
remove it later under Extensions > Manage Extensions.

## Use

1. Start Visual Studio. The extension writes `%TEMP%\colors_<R>_<G>_<B>.csv` when it loads and again each time
   the theme changes. The numbers are the colour of the tool window background, so each theme gets its own
   file (Dark is 40,40,40 and Light 249,249,249 in Visual Studio 18).
2. Switch the theme (Tools > Options > Environment > Visual Experience > Color theme). If the file does not
   change, restart Visual Studio under the other theme.
3. Update the dictionaries:

```powershell
python Tools\ColorDump\UpdateVbColors.py dark  $env:TEMP\colors_40_40_40.csv
python Tools\ColorDump\UpdateVbColors.py light $env:TEMP\colors_249_249_249.csv
```

This rewrites the `vb: ` rows in `CSharpToVB\Assets\*ModeColorDictionary.csv` and
`CSharpToVB\ClassificationSupport\Csv_*ModeColorDictionary.vb`. The `explicit` column of the dump is 0 when the
theme sets no colour of its own for a classification and the editor's default text colour is used.
If the background colour of a theme changes in a new Visual Studio, the file name changes with it.

## Notes

- The extension reads `IClassificationFormatMapService` for the `text` category, so it sees what the editor
  really draws, including the theme's defaults.
- The packaging is done with `VsixUtil.exe` directly, see `build.ps1` for why.
