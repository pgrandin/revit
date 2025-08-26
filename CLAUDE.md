# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

This is a Revit add-in project written in C# that automates the creation of architectural models in Autodesk Revit 2023. The add-in creates building structures programmatically, including walls, floors, doors, windows, and other architectural elements.

## Build Commands

To build the project:
```bash
# Debug build (deploys to current user's AppData)
msbuild MyRevit.sln /p:Configuration=Debug

# Release build (deploys to ProgramData for all users)
msbuild MyRevit.sln /p:Configuration=Release
```

The project uses MSBuild and targets .NET Framework 4.8. Post-build events automatically copy the compiled DLL and addin manifest to the appropriate Revit addins folder.

## Architecture

### Core Components

1. **MyRevit.cs** - Main entry point containing the `Build` command that orchestrates the entire building creation process. Key responsibilities:
   - Sets up elevation markers and views
   - Loads external families (windows, profiles)
   - Creates levels (Basement, Garage, Level 1, Roof)
   - Configures wall structures with compound layers
   - Initializes paint materials

2. **Level Hierarchy** - Uses inheritance pattern:
   - `Level.cs` - Base class (`MyLevel`) with common functionality for all levels
   - `Level1.cs`, `Level2.cs` - Derived classes for specific floor implementations
   - `Basement.cs`, `Garage.cs`, `Roof.cs` - Specialized level implementations

3. **Data-Driven Wall Creation** - `data.json` contains coordinate definitions for walls:
   - Organized by level and wall type (exterior/interior)
   - Coordinates define wall paths using 2D points
   - Supports null values for continuous wall paths

4. **Paint System** - `Paint.cs` manages material creation and application:
   - Creates Revit materials with specific colors
   - Associates paints with wall surfaces
   - Uses Sherwin-Williams paint codes (e.g., SW7050)

### Revit API Integration

- **Transactions**: All Revit model modifications are wrapped in transactions
- **Filtered Element Collectors**: Used extensively to query existing elements
- **View Management**: Creates and manages floor plans, ceiling plans, and elevation views
- **Family Loading**: Loads external RFA files from user's Documents folder

### Key Patterns

- Commands are registered via `MyRevit.addin` manifest
- Two commands available: `Build` and `Sections`
- Uses `IExternalCommand` interface for Revit integration
- Transaction pattern for all document modifications
- Level-based organization with inheritance for code reuse

## Dependencies

- Autodesk Revit API 2023 (RevitAPI.dll, RevitAPIUI.dll)
- Newtonsoft.Json 12.0.3 for JSON parsing
- .NET Framework 4.8

## File Paths

The project expects family files in:
```
%USERPROFILE%\Documents\revit\Families\
```

Required families:
- `Sliding_Window_6261.rfa`
- `siding-profile.rfa`