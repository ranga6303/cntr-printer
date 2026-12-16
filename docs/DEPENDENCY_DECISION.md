# Dependency decisions

## Selected

Use the .NET Windows desktop SDK for WPF and xUnit with the Visual Studio
adapter and Microsoft.NET.Test.Sdk for VSTest. Directory.Packages.props
owns all package versions.

## Pending

Evaluate PDF rendering options for licensing, win-x64 native assets,
deployment size and printer compatibility before adding a dependency.
