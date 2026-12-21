# Rotation One 1.0.0

Professional Radio Scheduling voor Windows, gebouwd met WPF en .NET 8.

## Openen in Visual Studio
Open `RotationOne.sln`.

## Release-EXE maken
```bat
cd /d C:\RotationOne
dotnet publish -c Release -r win-x64 --self-contained true
```

De EXE verschijnt in:
`bin\Release\net8.0-windows\win-x64\publish\RotationOne.exe`

## Bestaande gegevens
Rotation One gebruikt voor compatibiliteit dezelfde interne gegevensstructuur als de eerdere Versuz Music Planner-versies. Bestaande `.vmp`-projecten blijven bruikbaar.
